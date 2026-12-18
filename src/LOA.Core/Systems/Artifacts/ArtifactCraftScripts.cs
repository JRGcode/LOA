using LOA.Services.Scripting;

namespace LOA.Systems.Artifacts
{
    /// <summary>
    /// Opens the smith's made-to-order pages: the player picks a type, a rarity and, for a price, each bonus.
    /// Prices are four whole numbers, common to illustrious. Both are optional.
    /// &lt;Effect type="artifact_craft" [prices="2500 45000 110000 180000"] [bonusPrices="750 6000 15000 25000"]/&gt;
    /// </summary>
    [LoaEffect("artifact_craft")]
    public sealed class ArtifactCraftEffect : IEffect, IDescribedScript
    {
        private readonly ArtifactCraftPrices _prices = ArtifactCraftPrices.Default;

        public ArtifactCraftEffect(ScriptArgs args)
        {
            var basePrices = ArtifactCraftPrices.Parse(args.Optional("prices"), out var baseError);
            if (baseError != null)
            {
                args.Error("prices " + baseError);
            }

            var bonusPrices = ArtifactCraftPrices.Parse(args.Optional("bonusPrices"), out var bonusError);
            if (bonusError != null)
            {
                args.Error("bonusPrices " + bonusError);
            }

            if (baseError == null && bonusError == null)
            {
                _prices = new ArtifactCraftPrices(basePrices, bonusPrices);
            }
        }

        public ArtifactCraftPrices Prices => _prices;

        public EffectResult Apply(ScriptContext context)
        {
            if (context.Artifacts?.Enabled != true || context.Artifacts.CraftableTypes().Count == 0)
            {
                return EffectResult.Skipped("there is nothing a smith can make");
            }

            return context.OpenArtifactCraft?.Invoke(context, _prices) == true
                ? EffectResult.Done("opened the smith's made-to-order pages")
                : EffectResult.Skipped("the smith's made-to-order pages can't open here");
        }

        public ScriptLine Describe(ScriptContext context) =>
            new ScriptLine("{=loa_fx_craft_artifact}Choose the type, quality and bonuses of an artifact, then pay the smith's price", true);
    }
}
