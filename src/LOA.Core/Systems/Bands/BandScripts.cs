using LOA.Services.Scripting;

namespace LOA.Systems.Bands
{
    [LoaCondition("bands_enabled")]
    public sealed class BandsEnabledCondition : ICondition
    {
        public BandsEnabledCondition(ScriptArgs args)
        {
        }

        public ConditionResult Evaluate(ScriptContext context) => ConditionResult.Of(context.BandsEnabled, "bands are switched off");
    }

    [LoaCondition("campaign_founder_is_female")]
    public sealed class CampaignFounderIsFemaleCondition : ICondition
    {
        public CampaignFounderIsFemaleCondition(ScriptArgs args)
        {
        }

        public ConditionResult Evaluate(ScriptContext context) => ConditionResult.Of(
            context.BandUnlocks?.FounderIsFemale == true, "the founding captain was not a woman");
    }

    /// <summary>
    /// Lets the player recruit a band from the camp from now on, whatever its culture or tier.
    /// Unlocks are the player's, so there is no scope. An id that no pack defines is still unlocked, so a
    /// pack loaded later can supply the band; the camp list leaves it out until then.
    /// &lt;Effect type="unlock_band" band="loa:khuzait_khans_guard"/&gt;
    /// </summary>
    [LoaEffect("unlock_band")]
    public sealed class UnlockBandEffect : IEffect, IDescribedScript
    {
        private readonly string _band;

        public UnlockBandEffect(ScriptArgs args)
        {
            _band = args.Require("band");
        }

        public EffectResult Apply(ScriptContext context)
        {
            if (context.BandUnlocks == null)
            {
                return EffectResult.Skipped("bands are not set up in this context");
            }

            return context.BandUnlocks.Unlock(_band)
                ? EffectResult.Done($"unlocked band {_band}")
                : EffectResult.Done($"band {_band} was already unlocked");
        }

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_fx_band}Unlocks the {BAND} band", true, ("BAND", "@band:" + _band)) { UnlockedBandId = _band };
    }

    /// <summary>
    /// Holds when the player has unlocked a band (unlock_band).
    /// &lt;Condition type="band_unlocked" band="loa:khuzait_khans_guard"/&gt;
    /// </summary>
    [LoaCondition("band_unlocked")]
    public sealed class BandUnlockedCondition : ICondition
    {
        private readonly string _band;

        public BandUnlockedCondition(ScriptArgs args)
        {
            _band = args.Require("band");
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (context.BandUnlocks == null)
            {
                return ConditionResult.Fail("bands are not set up in this context");
            }

            return ConditionResult.Of(context.BandUnlocks.IsUnlocked(_band), $"band {_band} is not unlocked");
        }
    }
}
