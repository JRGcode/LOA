using System;
using System.Collections.Generic;
using System.Globalization;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Scripting;
using LOA.Systems.Events;

namespace LOA.Systems.Artifacts
{
    internal sealed class SmithStock
    {
        public SmithStock(string town, IReadOnlyList<(ArtifactInstance Artifact, int Price)> offers)
        {
            Town = town;
            Offers = offers;
        }

        public string Town { get; }
        public IReadOnlyList<(ArtifactInstance Artifact, int Price)> Offers { get; }
        public bool Purchased { get; set; }
    }

    [LoaCondition("at_artifact_smith")]
    public sealed class AtArtifactSmithCondition : ICondition, IDescribedScript
    {
        public AtArtifactSmithCondition(ScriptArgs args) { }

        public ConditionResult Evaluate(ScriptContext context) =>
            ConditionResult.Of(context.Artifacts is { SmithTown: not null, HasSmithStock: true }, "no available artifact smith");

        public ScriptLine Describe(ScriptContext context) =>
            new ScriptLine("{=loa_smith_condition}Visit a town where you can enter the smithy", false);
    }

    [LoaEffect("offer_smith_artifacts")]
    public sealed class OfferSmithArtifactsEffect : IEffect, IDescribedScript
    {
        private readonly string _event;
        private readonly float _famedChance;
        private readonly float _masterworkChance;

        public OfferSmithArtifactsEffect(ScriptArgs args)
        {
            _event = args.Require("event");
            if (ContentIds.IsValid(_event))
            {
                args.Reference(ScriptReferenceKind.Event, _event);
            }
            else
            {
                args.Error("event must be a content id");
            }

            _famedChance = args.OptionalFloat("famedChance") ?? 0.10f;
            _masterworkChance = args.OptionalFloat("masterworkChance") ?? 0.02f;
            if (_famedChance < 0f || _masterworkChance < 0f || _famedChance + _masterworkChance > 1f)
            {
                args.Error("the rarity chances must be non-negative and sum to at most 1");
            }
        }

        public EffectResult Apply(ScriptContext context)
        {
            var behavior = EventsBehavior.Current;
            var artifacts = context.Artifacts;
            if (!context.EventsEnabled || behavior == null || behavior.Pending != null || behavior.IsShowing
                || artifacts?.SmithTown is not string town)
            {
                return EffectResult.Skipped("the smith cannot offer artifacts now");
            }

            var pending = LoaServices.Events.PrepareById(_event, town, context.SourceId, null, null, force: false, out var reason);
            if (pending == null)
            {
                return EffectResult.Skipped(reason);
            }

            var stock = artifacts.RollSmithStock("{=loa_smith_purchase_source}Commissioned from a town smith", _famedChance, _masterworkChance);
            if (stock.Count != 3)
            {
                return EffectResult.Skipped("the smith could not prepare three offers");
            }

            var offers = new List<(ArtifactInstance Artifact, int Price)>();
            var variables = new Dictionary<string, string>(StringComparer.Ordinal);
            for (var index = 0; index < stock.Count; index++)
            {
                var artifact = stock[index];
                var price = artifacts.SmithPrice(artifact);
                var number = (index + 1).ToString(CultureInfo.InvariantCulture);
                offers.Add((artifact, price));
                variables["ARTIFACT_" + number] = artifacts.NameOf(artifact);
                variables["RARITY_" + number] = ArtifactTexts.RarityName(artifact.Rarity);
                variables["PRICE_" + number] = price.ToString("N0", CultureInfo.CurrentCulture);
                variables["BONUSES_" + number] = ArtifactTexts.Bonuses(ArtifactService.BonusesOf(artifact));
            }

            pending.Context.SmithStock = new SmithStock(town, offers);
            pending.TextVariables = variables;
            pending.StillAvailable = () => LoaServices.Settings.ArtifactsEnabled && LoaServices.Settings.EventsEnabled && artifacts.SmithTown == town;
            return behavior.Offer(pending, out reason) ? EffectResult.Done("offered three artifacts") : EffectResult.Skipped(reason);
        }

        public ScriptLine Describe(ScriptContext context) =>
            new ScriptLine("{=loa_smith_offer_effect}See three artifacts for sale", true);
    }

    [LoaCondition("can_buy_smith_artifact")]
    public sealed class CanBuySmithArtifactCondition : ICondition, IDescribedScript
    {
        private readonly int _slot;

        public CanBuySmithArtifactCondition(ScriptArgs args) => _slot = BuySmithArtifactEffect.ReadSlot(args);

        public ConditionResult Evaluate(ScriptContext context) =>
            ConditionResult.Of(BuySmithArtifactEffect.CanBuy(context, _slot), "the smith's offer is unavailable or unaffordable");

        public ScriptLine Describe(ScriptContext context) =>
            new ScriptLine("{=loa_smith_afford}Have enough denars for this artifact", false);
    }

    [LoaEffect("buy_smith_artifact")]
    public sealed class BuySmithArtifactEffect : IEffect
    {
        private readonly int _slot;

        public BuySmithArtifactEffect(ScriptArgs args) => _slot = ReadSlot(args);

        internal static int ReadSlot(ScriptArgs args)
        {
            var slot = args.RequireInt("value");
            if (slot < 1 || slot > 3)
            {
                args.Error("value must be 1, 2 or 3");
            }

            return slot - 1;
        }

        internal static bool CanBuy(ScriptContext context, int slot)
        {
            var stock = context.SmithStock;
            return stock != null && !stock.Purchased && slot >= 0 && slot < stock.Offers.Count
                && context.Artifacts?.CanBuyFromSmith(stock.Offers[slot].Artifact, stock.Offers[slot].Price, stock.Town) == true;
        }

        public EffectResult Apply(ScriptContext context)
        {
            if (CanBuy(context, _slot) && context.SmithStock is SmithStock stock)
            {
                var (artifact, price) = stock.Offers[_slot];
                if (context.Artifacts?.BuyFromSmith(artifact, price, stock.Town) == true)
                {
                    stock.Purchased = true;
                    return EffectResult.Done("bought an artifact");
                }
            }

            return EffectResult.Skipped("the smith can no longer sell this artifact");
        }
    }
}
