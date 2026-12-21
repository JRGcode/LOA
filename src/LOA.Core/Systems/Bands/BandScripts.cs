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

    /// <summary>
    /// The party's morale is at most this. For the dilemmas where a low-spirited company threatens to break.
    /// &lt;Condition type="morale_at_most" value="25"/&gt;
    /// </summary>
    [LoaCondition("morale_at_most")]
    public sealed class MoraleAtMostCondition : ICondition, IDescribedScript
    {
        private readonly int _value;

        public MoraleAtMostCondition(ScriptArgs args)
        {
            _value = args.RequireInt("value");
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (context.PlayerParty == null)
            {
                return ConditionResult.Fail("the player's party is not set up in this context");
            }

            var morale = context.PlayerParty.Morale;
            return ConditionResult.Of(morale <= _value, $"the party's morale is {morale:0}, needs to be at most {_value}");
        }

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_cond_morale_at_most}Needs morale of {VALUE} or less", false, ("VALUE", _value.ToString(System.Globalization.CultureInfo.InvariantCulture)));
    }

    /// <summary>
    /// Some band of the player's is down to this share of its full size or less, in percent (a band that lost most of
    /// its men in a bad defeat). &lt;Condition type="band_strength_at_most" value="50"/&gt;
    /// </summary>
    [LoaCondition("band_strength_at_most")]
    public sealed class BandStrengthAtMostCondition : ICondition
    {
        private readonly int _percent;

        public BandStrengthAtMostCondition(ScriptArgs args)
        {
            _percent = args.RequireInt("value");
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (context.Bands == null)
            {
                return ConditionResult.Fail("bands are not set up in this context");
            }

            context.Bands.Reconcile();
            var weakest = BandService.WeakestShare(context.Bands.Ledger);
            return ConditionResult.Of(weakest.HasValue && weakest.Value * 100f <= _percent, $"no band is at {_percent}% of its strength or less");
        }
    }

    /// <summary>
    /// The player loses a band: its men leave the company and it is dropped from the ledger. The weakest band (the
    /// smallest share of its full size) goes, the newest of equals. Nothing happens, and the effect says so, with no
    /// bands. Always paired with a way out in the dilemma that uses it. &lt;Effect type="lose_band"/&gt;
    /// </summary>
    [LoaEffect("lose_band")]
    public sealed class LoseBandEffect : IEffect, IDescribedScript
    {
        public LoseBandEffect(ScriptArgs args)
        {
        }

        public EffectResult Apply(ScriptContext context)
        {
            if (context.Bands == null)
            {
                return EffectResult.Skipped("bands are not set up in this context");
            }

            context.Bands.Reconcile();
            var band = BandService.WeakestBand(context.Bands.Ledger);
            if (band == null)
            {
                return EffectResult.Skipped("the player has no band to lose");
            }

            var name = band.TemplateId;
            var result = context.Bands.Dismiss(band.Number);
            return result.Ok ? EffectResult.Done($"lost band #{band.Number} ({name}): {result.Men} men left") : EffectResult.Skipped("the band could not be dismissed");
        }

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_fx_lose_band}Your weakest band leaves the company", false);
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
