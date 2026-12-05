using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LOA.Services;
using LOA.Services.Scripting;

namespace LOA.Systems.Restoration
{
    /// <summary>Why a culture's realm can't be restored now (batch 6). None means it can.</summary>
    public enum RestoreBlock
    {
        None,

        /// <summary>The Culture restorations switch is off in Mod Options.</summary>
        Off,

        NoGame,

        UnknownCulture,

        /// <summary>The player's clan holds none of the culture's towns or castles.</summary>
        NoFiefs,

        /// <summary>No noble clan of the culture is left to take the crown.</summary>
        NoRestorer,
    }

    /// <summary>
    /// Culture restorations (batch 6). When a people's realm has been wiped from the map, a character of that culture can
    /// take up its cause: war on every realm holding its towns and castles, then the lands won handed to one of its own
    /// noble clans as the restored realm. The decisions are content (decisions/restorations.xml); this is the logic
    /// behind their conditions and effects. Plain C#: the game is behind <see cref="IRestorationWorld"/>. No saved
    /// state: the cause is a story flag set by the decision. A new service each time.
    /// </summary>
    public sealed class RestorationService
    {
        public const string SystemName = "Restoration";

        /// <summary>How much the restored ruler's relation with the player rises.</summary>
        public const int RestoreRelation = 30;

        private const string Prefix = "culture:";

        private readonly IRestorationWorld _world;
        private readonly Action<ScriptLine>? _notify;

        public RestorationService(IRestorationWorld world, bool enabled, Action<ScriptLine>? notify = null)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
            Enabled = enabled;
            _notify = notify;
        }

        public bool Enabled { get; }

        public IRestorationWorld World => _world;

        /// <summary>"culture:battania" or "battania" as "battania".</summary>
        public static string Normalize(string culture) =>
            culture.StartsWith(Prefix, StringComparison.Ordinal) ? culture.Substring(Prefix.Length) : culture;

        /// <summary>The culture's adjective for a script line, looked up in the game ("Battanian").</summary>
        public static string Adjective(string culture) => "@culture:" + Normalize(culture);

        public int KingdomsLeft(string culture) => _world.HasGame ? _world.KingdomsOfCulture(Normalize(culture)) : 0;

        public int FiefsHeld(string culture) => _world.HasGame ? _world.PlayerFiefsOfCulture(Normalize(culture)) : 0;

        public int FiefsHeldByOthers(string culture) => _world.HasGame ? _world.Holders(Normalize(culture)).Sum(h => h.Fiefs) : 0;

        public RestoreBlock CanRestore(string culture)
        {
            culture = Normalize(culture);
            if (!Enabled)
            {
                return RestoreBlock.Off;
            }

            if (!_world.HasGame)
            {
                return RestoreBlock.NoGame;
            }

            if (!_world.CultureExists(culture))
            {
                return RestoreBlock.UnknownCulture;
            }

            if (_world.PlayerFiefsOfCulture(culture) <= 0)
            {
                return RestoreBlock.NoFiefs;
            }

            return _world.Restorer(culture) == null ? RestoreBlock.NoRestorer : RestoreBlock.None;
        }

        /// <summary>Declares the player's war on every realm holding the culture's towns or castles that isn't at war with them yet.</summary>
        public EffectResult DeclareWarOnHolders(string culture)
        {
            culture = Normalize(culture);
            if (!Enabled)
            {
                return EffectResult.Skipped(Explain(RestoreBlock.Off));
            }

            if (!_world.HasGame)
            {
                return EffectResult.Skipped(Explain(RestoreBlock.NoGame));
            }

            if (!_world.CultureExists(culture))
            {
                return EffectResult.Skipped($"no culture {culture}");
            }

            var holders = _world.Holders(culture);
            if (holders.Count == 0)
            {
                return EffectResult.Skipped($"no one else holds {culture} towns or castles");
            }

            var declared = new List<string>();
            foreach (var holder in holders.Where(h => !h.AtWarWithPlayer))
            {
                if (_world.DeclareWar(holder.Id, out var reason))
                {
                    holder.AtWarWithPlayer = true;
                    declared.Add(holder.Name);
                    LoaLog.Info(SystemName, $"War declared on {holder.Name} ({holder.Id}), holding {holder.Fiefs} {culture} fief(s)");
                }
                else
                {
                    LoaLog.Warn(SystemName, $"Could not declare war on {holder.Id}: {reason}");
                }
            }

            _notify?.Invoke(new ScriptLine("{=loa_restore_war}You take up the {CULTURE} cause. {COUNT} realm(s) holding its lands are now at war with you.", false,
                ("CULTURE", Adjective(culture)), ("COUNT", holders.Count(h => h.AtWarWithPlayer).ToString(CultureInfo.InvariantCulture))));
            return EffectResult.Done(declared.Count == 0
                ? $"Already at war with every holder of {culture} lands"
                : $"War declared on {string.Join(", ", declared)}");
        }

        /// <summary>Founds the restored realm under the worthiest clan of the culture and gives it the player's towns and castles of that culture.</summary>
        public EffectResult Restore(string culture, string realmName)
        {
            culture = Normalize(culture);
            var block = CanRestore(culture);
            if (block != RestoreBlock.None)
            {
                return EffectResult.Skipped(Explain(block));
            }

            var restorer = _world.Restorer(culture)!;
            var enemies = _world.Holders(culture).Where(h => h.AtWarWithPlayer).Select(h => h.Id).ToList();
            if (!_world.Restore(culture, restorer.Id, realmName, enemies, RestoreRelation, out var kingdomName, out var fiefsGiven, out var reason))
            {
                return EffectResult.Skipped($"could not restore the {culture} realm: {reason}");
            }

            LoaLog.Info(SystemName, $"Restored {kingdomName} ({culture}) under {restorer.Name} ({restorer.Id}) with {fiefsGiven} fief(s); it takes up {enemies.Count} war(s)");
            _notify?.Invoke(new ScriptLine("{=loa_restore_done}{CLAN} takes the crown of the restored {REALM}, and {COUNT} of your towns and castles with it.", true,
                ("CLAN", restorer.Name), ("REALM", kingdomName), ("COUNT", fiefsGiven.ToString(CultureInfo.InvariantCulture))));
            return EffectResult.Done($"Restored {kingdomName} under {restorer.Name}");
        }

        public static string Explain(RestoreBlock block) => block switch
        {
            RestoreBlock.Off => "the Culture restorations switch is off",
            RestoreBlock.NoGame => "there is no campaign",
            RestoreBlock.UnknownCulture => "no such culture",
            RestoreBlock.NoFiefs => "the player's clan holds none of the culture's towns or castles",
            RestoreBlock.NoRestorer => "no noble clan of the culture is left to take the crown",
            _ => "nothing stops it",
        };

        /// <summary>The player-facing line for a block, for a decision's requirements.</summary>
        public static ScriptLine Line(RestoreBlock block, string culture) => block switch
        {
            RestoreBlock.Off => new ScriptLine("{=loa_cond_restoration_on}Needs the Culture restorations switch on in Mod Options", false),
            RestoreBlock.NoGame => new ScriptLine("{=loa_cond_restoration_game}Needs a campaign", false),
            RestoreBlock.NoFiefs => new ScriptLine("{=loa_cond_restore_fiefs}Needs a {CULTURE} town or castle of your own", false, ("CULTURE", Adjective(culture))),
            _ => new ScriptLine("{=loa_cond_restorer}Needs a {CULTURE} noble clan left to take the crown", block == RestoreBlock.None, ("CULTURE", Adjective(culture))),
        };
    }
}
