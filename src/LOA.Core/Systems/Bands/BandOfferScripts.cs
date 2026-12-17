using System.Globalization;
using LOA.Services.Scripting;

namespace LOA.Systems.Bands
{
    /// <summary>The band a recruitable_band scope picked, with the camp's current price for it.</summary>
    internal static class BandPick
    {
        public static string ReadScope(ScriptArgs args)
        {
            var scope = args.Scope() ?? string.Empty;
            if (scope.Length == 0)
            {
                args.Error("needs scope=\"...\", a <Scope pick=\"recruitable_band\"> of the event");
            }

            return ScriptContext.NormalizeScopeName(scope);
        }

        public static RecruitChoice? Choice(ScriptContext context, string scope) =>
            context.BandPicks.TryGetValue(scope, out var band) ? context.Recruitment?.Invoke().Choice(band, offered: true) : null;

        public static string Price(RecruitChoice choice) => choice.Quote.Total.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Holds when the picked band can be recruited now: there is room and the player can pay the camp price.
    /// &lt;Condition type="can_recruit_picked_band" scope="offered"/&gt;
    /// </summary>
    [LoaCondition("can_recruit_picked_band")]
    public sealed class CanRecruitPickedBandCondition : ICondition, IDescribedScript
    {
        private readonly string _scope;

        public CanRecruitPickedBandCondition(ScriptArgs args)
        {
            _scope = BandPick.ReadScope(args);
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            var choice = BandPick.Choice(context, _scope);
            return ConditionResult.Of(choice?.CanRecruit == true, choice == null ? "no band is on offer" : $"the band can't join: {choice.Failure}");
        }

        public ScriptLine? Describe(ScriptContext context) => BandPick.Choice(context, _scope) is { } choice
            ? new ScriptLine("{=loa_cond_picked_band}Needs {PRICE} denars and room for the band", false, ("PRICE", BandPick.Price(choice)))
            : null;
    }

    /// <summary>
    /// Recruits the picked band at the camp price. &lt;Effect type="recruit_picked_band" scope="offered"/&gt;
    /// </summary>
    [LoaEffect("recruit_picked_band")]
    public sealed class RecruitPickedBandEffect : IEffect, IDescribedScript
    {
        private readonly string _scope;

        public RecruitPickedBandEffect(ScriptArgs args)
        {
            _scope = BandPick.ReadScope(args);
        }

        public EffectResult Apply(ScriptContext context)
        {
            if (!context.BandPicks.TryGetValue(_scope, out var band) || context.Recruitment == null)
            {
                return EffectResult.Skipped("no band is on offer");
            }

            var result = context.Recruitment().Recruit(band, offered: true);
            return result.Ok ? EffectResult.Done($"recruited {band}") : EffectResult.Skipped($"could not recruit {band}");
        }

        public ScriptLine? Describe(ScriptContext context) => BandPick.Choice(context, _scope) is { } choice
            ? new ScriptLine("{=loa_fx_picked_band}{BAND}: {MEN} men join for {PRICE} denars", true,
                ("BAND", "@band:" + choice.Template.Id), ("MEN", choice.Template.Size.ToString(CultureInfo.InvariantCulture)),
                ("PRICE", BandPick.Price(choice)))
            : null;
    }
}
