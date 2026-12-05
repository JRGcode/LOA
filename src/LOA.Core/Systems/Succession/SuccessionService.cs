using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Services.Scripting;

namespace LOA.Systems.Succession
{
    /// <summary>Why the player can't name an heir now (batch 6). None means they can.</summary>
    public enum HeirBlock
    {
        None,

        /// <summary>The Heirs switch is off in Mod Options.</summary>
        Off,

        NoGame,

        /// <summary>No grown family member or companion to name.</summary>
        NoCandidates,
    }

    /// <summary>What happened to the named heir as the player died (batch 6).</summary>
    public enum HeirJoin
    {
        Off,

        /// <summary>No heir named, or the named one can no longer inherit.</summary>
        NoHeir,

        AlreadyInParty,

        /// <summary>Brought into the player's party, so they inherit the camp as it stands.</summary>
        Joined,

        /// <summary>A prisoner: left where they are. The game still lets the player choose them.</summary>
        Captive,

        /// <summary>Leads a party of their own: left with it. Choosing them moves the player to that party.</summary>
        LeadsParty,

        Failed,
    }

    /// <summary>
    /// Heirs (batch 6). The player names an heir from the camp's Decisions tab: a grown member of the family or a
    /// companion. A companion named heir swears into the family, since the game's heir list leaves companions out. When
    /// the player dies, the named heir is brought into the player's party before the game's heir choice, so whoever the
    /// player picks there finds the camp, bands, officers and men as they were; the named heir heads that list
    /// (LoaHeirSelectionModel). The camp, bands, artifacts and adventurer state belong to the clan and the party, so
    /// they pass with it. Plain C#: the game is behind <see cref="IHeirWorld"/>. A new service each time.
    /// </summary>
    public sealed class SuccessionService
    {
        public const string SystemName = "Succession";

        private readonly IHeirWorld _world;
        private readonly SuccessionState _state;
        private readonly Action<ScriptLine>? _notify;

        public SuccessionService(IHeirWorld world, SuccessionState state, bool enabled, Action<ScriptLine>? notify = null)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _state = state ?? throw new ArgumentNullException(nameof(state));
            Enabled = enabled;
            _notify = notify;
        }

        public bool Enabled { get; }

        public SuccessionState State => _state;

        /// <summary>Who can inherit: grown and not disabled. Family first (spouse, children, siblings, parents, kin), then companions, then by name.</summary>
        public IReadOnlyList<HeirCandidate> Candidates() =>
            _world.Heroes().Where(IsEligible).OrderBy(c => (int)c.Relation).ThenBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

        public static bool IsEligible(HeirCandidate candidate) => candidate.IsGrown && !candidate.IsDisabled;

        /// <summary>The named heir while they can still inherit, or null.</summary>
        public HeirCandidate? NamedHeir
        {
            get
            {
                var id = _state.NamedHeirId;
                return id == null ? null : Candidates().FirstOrDefault(c => c.Id == id);
            }
        }

        /// <summary>True when the heir switch is on and this hero is the named heir.</summary>
        public bool IsNamedHeir(string? heroId) => Enabled && heroId != null && heroId == _state.NamedHeirId;

        public HeirBlock CanName()
        {
            if (!Enabled)
            {
                return HeirBlock.Off;
            }

            if (_world.PlayerHeroId == null)
            {
                return HeirBlock.NoGame;
            }

            return Candidates().Count == 0 ? HeirBlock.NoCandidates : HeirBlock.None;
        }

        /// <summary>Opens the picker. The choice is made later, in <see cref="Name"/>.</summary>
        public EffectResult AskToName()
        {
            var block = CanName();
            if (block != HeirBlock.None)
            {
                return EffectResult.Skipped(Explain(block));
            }

            _world.AskForHeir(Candidates(), _state.NamedHeirId, id =>
            {
                var result = Name(id);
                if (!result.Applied)
                {
                    LoaLog.Warn(SystemName, $"Could not name {id} heir: {result.Message}");
                }
            });
            return EffectResult.Done("Asked the player to name an heir");
        }

        /// <summary>Names this hero heir. A companion swears into the family first.</summary>
        public EffectResult Name(string heroId)
        {
            var block = CanName();
            if (block != HeirBlock.None)
            {
                return EffectResult.Skipped(Explain(block));
            }

            var heir = Candidates().FirstOrDefault(c => c.Id == heroId);
            if (heir == null)
            {
                return EffectResult.Skipped($"{heroId} can't inherit: not a grown member of the family or a companion");
            }

            if (heir.IsCompanion)
            {
                if (!_world.MakeKin(heir.Id, out var reason))
                {
                    return EffectResult.Skipped(reason);
                }

                LoaLog.Info(SystemName, $"{heir.Name} ({heir.Id}) swore into the family");
            }

            var before = _state.NamedHeirId;
            _state.NamedHeirId = heir.Id;
            LoaLog.Info(SystemName, $"Named heir: {heir.Name} ({heir.Id}), before: {before ?? "none"}");
            _notify?.Invoke(heir.IsCompanion
                ? new ScriptLine("{=loa_heir_named_companion}{HEIR} swears an oath to your family and is named your heir. Should you fall, {HEIR} will take up the company.", true, ("HEIR", heir.Name))
                : new ScriptLine("{=loa_heir_named}{HEIR} is named your heir. Should you fall, {HEIR} will take up the company.", true, ("HEIR", heir.Name)));
            return EffectResult.Done($"Named {heir.Name} heir");
        }

        /// <summary>Forgets the named heir. True if there was one.</summary>
        public bool Clear()
        {
            var had = _state.NamedHeirId != null;
            _state.NamedHeirId = null;
            return had;
        }

        /// <summary>
        /// The player is dying. Brings the named heir into the player's party, so they inherit the camp as it stands.
        /// The game's own heir choice follows.
        /// </summary>
        public HeirJoin OnPlayerDying(out string message)
        {
            if (!Enabled)
            {
                message = "the Heirs switch is off";
                return HeirJoin.Off;
            }

            var heir = NamedHeir;
            if (heir == null)
            {
                message = _state.NamedHeirId == null ? "no heir named" : $"the named heir {_state.NamedHeirId} can no longer inherit";
                return HeirJoin.NoHeir;
            }

            if (heir.InMainParty)
            {
                message = $"{heir.Name} is already in the party";
                return HeirJoin.AlreadyInParty;
            }

            if (heir.IsPrisoner)
            {
                message = $"{heir.Name} is a prisoner and can't reach the camp";
                return HeirJoin.Captive;
            }

            if (heir.LeadsParty)
            {
                message = $"{heir.Name} leads a party of their own and stays with it";
                return HeirJoin.LeadsParty;
            }

            if (!_world.JoinMainParty(heir.Id, out var reason))
            {
                message = $"{heir.Name} could not join the party: {reason}";
                return HeirJoin.Failed;
            }

            message = $"{heir.Name} joined the party to inherit the camp";
            return HeirJoin.Joined;
        }

        /// <summary>The player is now this hero. The heir has inherited, so no heir is named any more. True if it was the named heir.</summary>
        public bool OnPlayerChanged(string? newPlayerId)
        {
            if (newPlayerId == null || _state.NamedHeirId != newPlayerId)
            {
                return false;
            }

            _state.NamedHeirId = null;
            return true;
        }

        public static string Explain(HeirBlock block) => block switch
        {
            HeirBlock.Off => "the Heirs switch is off",
            HeirBlock.NoGame => "there is no campaign",
            HeirBlock.NoCandidates => "no grown family member or companion to name",
            _ => "nothing stops it",
        };

        /// <summary>The player-facing line for a block, for a decision's requirements.</summary>
        public static ScriptLine Line(HeirBlock block) => block switch
        {
            HeirBlock.Off => new ScriptLine("{=loa_cond_heirs_on}Needs the Heirs switch on in Mod Options", false),
            HeirBlock.NoGame => new ScriptLine("{=loa_cond_heir_game}Needs a campaign", false),
            HeirBlock.None => new ScriptLine("{=loa_cond_heir_candidates}Needs a grown family member or a companion", true),
            _ => new ScriptLine("{=loa_cond_heir_candidates}Needs a grown family member or a companion", false),
        };
    }
}
