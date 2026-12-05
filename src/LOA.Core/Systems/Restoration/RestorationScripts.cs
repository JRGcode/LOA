using System.Globalization;
using LOA.Services.Scripting;

namespace LOA.Systems.Restoration
{
    /// <summary>
    /// Holds when the Culture restorations switch is on (batch 6). For a ShowIf, so the restoration decisions hide when it is off.
    /// &lt;Condition type="restoration_enabled"/&gt;
    /// </summary>
    [LoaCondition("restoration_enabled")]
    public sealed class RestorationEnabledCondition : ICondition, IDescribedScript
    {
        public RestorationEnabledCondition(ScriptArgs args)
        {
        }

        public ConditionResult Evaluate(ScriptContext context) =>
            ConditionResult.Of(context.Restoration?.Enabled == true, RestorationService.Explain(RestoreBlock.Off));

        public ScriptLine? Describe(ScriptContext context) => RestorationService.Line(RestoreBlock.Off, string.Empty);
    }

    /// <summary>
    /// Holds when at most this many kingdoms of the culture still stand, the player's own included (batch 6). value="0"
    /// means the culture's realm has been wiped from the map.
    /// &lt;Condition type="culture_kingdoms_at_most" culture="battania" value="0"/&gt;
    /// </summary>
    [LoaCondition("culture_kingdoms_at_most")]
    public sealed class CultureKingdomsAtMostCondition : ICondition, IDescribedScript
    {
        private readonly string _culture;
        private readonly int _value;

        public CultureKingdomsAtMostCondition(ScriptArgs args)
        {
            _culture = RestorationService.Normalize(args.Require("culture"));
            _value = args.RequireInt("value");
            if (_value < 0 && !args.HasErrors)
            {
                args.Error("value can't be below 0");
            }
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            var restoration = context.Restoration;
            if (restoration == null || !restoration.World.HasGame)
            {
                return ConditionResult.Fail("restoration is not set up in this context");
            }

            var left = restoration.KingdomsLeft(_culture);
            return ConditionResult.Of(left <= _value, $"{left} {_culture} kingdom(s) still stand, needs at most {_value}");
        }

        public ScriptLine? Describe(ScriptContext context) => _value == 0
            ? new ScriptLine("{=loa_cond_culture_kingdoms_none}Needs no {CULTURE} realm left standing", false, ("CULTURE", RestorationService.Adjective(_culture)))
            : new ScriptLine("{=loa_cond_culture_kingdoms}Needs at most {VALUE} {CULTURE} realms left standing", false,
                ("VALUE", _value.ToString(CultureInfo.InvariantCulture)), ("CULTURE", RestorationService.Adjective(_culture)));
    }

    /// <summary>
    /// Holds when at least this many of the culture's towns and castles are held by the player's clan (held="player",
    /// the default) or by realms other than the player's (held="others") (batch 6).
    /// &lt;Condition type="culture_fiefs_at_least" culture="battania" value="2" [held="player|others"]/&gt;
    /// </summary>
    [LoaCondition("culture_fiefs_at_least")]
    public sealed class CultureFiefsAtLeastCondition : ICondition, IDescribedScript
    {
        private readonly string _culture;
        private readonly int _value;
        private readonly bool _others;

        public CultureFiefsAtLeastCondition(ScriptArgs args)
        {
            _culture = RestorationService.Normalize(args.Require("culture"));
            _value = args.RequireInt("value");
            if (_value < 0 && !args.HasErrors)
            {
                args.Error("value can't be below 0");
            }

            var held = args.Optional("held") ?? "player";
            if (held != "player" && held != "others")
            {
                args.Error($"held=\"{held}\" must be player or others");
            }

            _others = held == "others";
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            var restoration = context.Restoration;
            if (restoration == null || !restoration.World.HasGame)
            {
                return ConditionResult.Fail("restoration is not set up in this context");
            }

            var count = _others ? restoration.FiefsHeldByOthers(_culture) : restoration.FiefsHeld(_culture);
            return ConditionResult.Of(count >= _value,
                $"{(_others ? "other realms hold" : "the player's clan holds")} {count} {_culture} town(s) and castle(s), needs {_value}");
        }

        public ScriptLine? Describe(ScriptContext context)
        {
            var value = ("VALUE", _value.ToString(CultureInfo.InvariantCulture));
            var culture = ("CULTURE", RestorationService.Adjective(_culture));
            return _others
                ? new ScriptLine("{=loa_cond_culture_fiefs_others}Needs {VALUE} {CULTURE} towns or castles in foreign hands", false, value, culture)
                : new ScriptLine("{=loa_cond_culture_fiefs}Needs {VALUE} {CULTURE} towns or castles of your own", false, value, culture);
        }
    }

    /// <summary>
    /// Holds when the culture's realm could be restored now: the switch is on, the player's clan holds at least one of
    /// its towns or castles, and a noble clan of the culture is left to take the crown (batch 6).
    /// &lt;Condition type="can_restore_kingdom" culture="battania"/&gt;
    /// </summary>
    [LoaCondition("can_restore_kingdom")]
    public sealed class CanRestoreKingdomCondition : ICondition, IDescribedScript
    {
        private readonly string _culture;

        public CanRestoreKingdomCondition(ScriptArgs args)
        {
            _culture = RestorationService.Normalize(args.Require("culture"));
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            var block = context.Restoration?.CanRestore(_culture) ?? RestoreBlock.NoGame;
            return ConditionResult.Of(block == RestoreBlock.None, RestorationService.Explain(block));
        }

        public ScriptLine? Describe(ScriptContext context) =>
            RestorationService.Line(context.Restoration?.CanRestore(_culture) ?? RestoreBlock.NoGame, _culture);
    }

    /// <summary>
    /// Puts the player at war with every realm that holds towns or castles of the culture (batch 6).
    /// &lt;Effect type="declare_war_on_culture_holders" culture="battania"/&gt;
    /// </summary>
    [LoaEffect("declare_war_on_culture_holders")]
    public sealed class DeclareWarOnCultureHoldersEffect : IEffect, IDescribedScript
    {
        private readonly string _culture;

        public DeclareWarOnCultureHoldersEffect(ScriptArgs args)
        {
            _culture = RestorationService.Normalize(args.Require("culture"));
        }

        public EffectResult Apply(ScriptContext context) =>
            context.Restoration?.DeclareWarOnHolders(_culture) ?? EffectResult.Skipped("restoration is not set up in this context");

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_fx_war_culture_holders}War with every realm that holds {CULTURE} towns or castles", false,
                ("CULTURE", RestorationService.Adjective(_culture)));
    }

    /// <summary>
    /// Founds the culture's realm again under its worthiest noble clan, with the player's towns and castles of that
    /// culture. The restored realm makes peace with the player and takes up the player's wars on the holders of its
    /// lands (batch 6). realm is the restored realm's name.
    /// &lt;Effect type="restore_kingdom" culture="battania" realm="{=loa_restore_battania_realm}Battania"/&gt;
    /// </summary>
    [LoaEffect("restore_kingdom")]
    public sealed class RestoreKingdomEffect : IEffect, IDescribedScript
    {
        private readonly string _culture;
        private readonly string _realm;

        public RestoreKingdomEffect(ScriptArgs args)
        {
            _culture = RestorationService.Normalize(args.Require("culture"));
            _realm = args.RequireText("realm");
        }

        public EffectResult Apply(ScriptContext context) =>
            context.Restoration?.Restore(_culture, _realm) ?? EffectResult.Skipped("restoration is not set up in this context");

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_fx_restore_kingdom}Your {CULTURE} towns and castles go to the worthiest {CULTURE} clan, who rule them as {REALM}", true,
                ("CULTURE", RestorationService.Adjective(_culture)), ("REALM", _realm));
    }
}
