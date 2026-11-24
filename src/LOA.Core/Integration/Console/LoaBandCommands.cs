using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using LOA.Services;
using LOA.Services.Content;
using LOA.Systems.Bands;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace LOA.Integration.Console
{
    /// <summary>
    /// Debug commands for bands and the mercenary market. Plain English, as console output is developer
    /// tooling. Pattern as in LoaModifierCommands (CommandLineFunctionality in refs/1.5.7).
    /// </summary>
    internal static class LoaBandCommands
    {
        private const string SystemName = "Bands";
        private const int MaxGiveCount = 20;

        /// <summary>loa.bands lists the party's bands with current and full size, capacity and unbanded men.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("bands", "loa")]
        public static string Bands(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var service = LoaServices.Bands;
            var unbanded = service.Reconcile();
            var text = new StringBuilder($"Bands: {service.Ledger.Count} of {service.Capacity} (base {BandService.BaseCapacity}"
                + string.Concat(service.CapacityBreakdown.Modifiers.Select(m => $", {m.SourceName} {m.Value:+0.##;-0.##;0}")) + ")");
            if (!LoaServices.Settings.BandsEnabled)
            {
                text.Append(". Bands are switched off in Mod Options, so nothing is reconciled or disbanded.");
            }

            foreach (var band in service.Ledger.Bands)
            {
                text.Append('\n').Append($"  #{band.Number} {BandTexts.NameOf(band)}  {band.Current}/{band.FullSize} {band.TroopId}  template {band.TemplateId}, from {band.Source}, day {band.AcquiredDay:0}");
            }

            foreach (var pair in unbanded)
            {
                text.Append('\n').Append($"  unbanded: {pair.Value} {pair.Key}");
            }

            return text.ToString();
        });

        /// <summary>loa.give_band &lt;id&gt; [count] adds full bands from a template, ignoring capacity.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("give_band", "loa")]
        public static string GiveBand(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (args == null || args.Count == 0)
            {
                return "Usage: loa.give_band <band id> [count]. loa.packs lists the band ids, e.g. loa:imperial_legionary.";
            }

            var templates = LoaServices.Content?.Bands;
            var template = templates?.Find(args[0]);
            if (template == null)
            {
                var similar = templates?.Entries.Select(e => e.Id).Where(id => id.IndexOf(args[0], StringComparison.OrdinalIgnoreCase) >= 0).Take(10).ToList() ?? new List<string>();
                return $"No band \"{args[0]}\"." + (similar.Count > 0 ? " Did you mean: " + string.Join(", ", similar) : " loa.packs lists the band ids.");
            }

            var count = 1;
            if (args.Count > 1 && (!int.TryParse(args[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out count) || count < 1 || count > MaxGiveCount))
            {
                return $"Count must be a whole number from 1 to {MaxGiveCount}.";
            }

            var service = LoaServices.Bands;
            var text = new StringBuilder();
            for (var i = 0; i < count; i++)
            {
                var result = service.Give(template, "console");
                if (!result.Ok)
                {
                    text.Append($"Could not give {template.Id}: {Describe(result.Failure)}.");
                    break;
                }

                text.Append($"Gave band #{result.Band!.Number}: {result.Men} {template.TroopId}.").Append('\n');
                if (result.OverCapacity)
                {
                    text.Append($"  Warning: the party now holds {service.Ledger.Count} bands, over its capacity of {service.Capacity}.").Append('\n');
                }
            }

            if (!LoaServices.Settings.BandsEnabled)
            {
                text.Append("Note: Bands are switched off in Mod Options.");
            }

            return text.ToString().TrimEnd();
        });

        /// <summary>loa.dismiss_band &lt;number&gt; sends a band's men away.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("dismiss_band", "loa")]
        public static string DismissBand(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (args == null || args.Count == 0 || !int.TryParse(args[0].TrimStart('#'), NumberStyles.Integer, CultureInfo.InvariantCulture, out var number))
            {
                return "Usage: loa.dismiss_band <band number>. loa.bands lists the numbers.";
            }

            var result = LoaServices.Bands.Dismiss(number);
            return result.Ok
                ? $"Dismissed band #{number}: {result.Men} {result.Band!.TroopId} left the party."
                : $"Could not dismiss band #{number}: {Describe(result.Failure)}.";
        });

        /// <summary>loa.refill_bands refills every band for gold, as the market's refill option does, from anywhere.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("refill_bands", "loa")]
        public static string RefillBands(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var results = LoaServices.Bands.RefillAll();
            if (results.Count == 0)
            {
                return "Every band is at full strength.";
            }

            var text = new StringBuilder();
            foreach (var result in results)
            {
                text.Append(result.Ok
                    ? $"Band #{result.Band!.Number}: +{result.Men} men for {result.Gold} gold."
                    : $"Band #{result.Band?.Number}: {Describe(result.Failure)}.").Append('\n');
            }

            return text.ToString().TrimEnd();
        });

        /// <summary>loa.market [town] lists a town's offers this week with prices. Defaults to the current town.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("market", "loa")]
        public static string Market(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (!TryTown(args, out var town, out var error))
            {
                return error;
            }

            return DescribeMarket(town!, LoaServices.Market.OffersFor(town!.Id));
        });

        /// <summary>loa.market_reroll [town] rolls a town's offers again for this week.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("market_reroll", "loa")]
        public static string MarketReroll(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (!TryTown(args, out var town, out var error))
            {
                return error;
            }

            return "Rerolled. " + DescribeMarket(town!, LoaServices.Market.Roll(town!.Id));
        });

        private static string DescribeMarket(TownInfo town, IReadOnlyList<MarketOffer> offers)
        {
            var market = LoaServices.Market;
            var text = new StringBuilder($"{town.Name} ({town.Id}), culture {town.CultureId}, prosperity {town.Prosperity:0}, owner relation {town.OwnerRelation}: "
                + $"up to tier {MarketRules.MaxTier(town.Prosperity)}, week {market.CurrentWeek}, {offers.Count} offer(s).");
            foreach (var offer in offers)
            {
                var template = market.TemplateOf(offer);
                var quote = market.Quote(offer);
                var failure = market.CanBuy(offer, out _);
                text.Append('\n').Append($"  [{offer.Slot}] {offer.TemplateId}");
                if (template == null || quote == null)
                {
                    text.Append("  (no longer loaded)");
                    continue;
                }

                text.Append($"  {template.Size} {template.TroopId}, {quote.Total} gold (base {quote.BaseCost}, relation x{quote.RelationFactor:0.##}"
                    + string.Concat(quote.Modifiers.Modifiers.Select(m => $", {m.SourceName} {m.Value:+0.##;-0.##;0}"))
                    + (quote.FloorApplied ? ", half-price floor" : string.Empty) + ")"
                    + (failure == BandFailure.None ? string.Empty : $"  [{Describe(failure)}]"));
            }

            if (!LoaServices.Settings.BandsEnabled)
            {
                text.Append('\n').Append("Note: Bands are switched off in Mod Options, so the market menu is hidden.");
            }

            return text.ToString();
        }

        private static bool TryTown(List<string>? args, out TownInfo? town, out string error)
        {
            town = null;
            error = string.Empty;
            var troops = LoaServices.Troops;
            string? id;
            if (args == null || args.Count == 0)
            {
                id = troops.CurrentTownId;
                if (id == null)
                {
                    error = "You are not in a town. Usage: loa.market <town id or name>, e.g. loa.market town_EN1.";
                    return false;
                }
            }
            else
            {
                var wanted = string.Join(" ", args).Trim();
                id = Settlement.All.FirstOrDefault(s => s.IsTown && (string.Equals(s.StringId, wanted, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(s.Name?.ToString(), wanted, StringComparison.OrdinalIgnoreCase)))?.StringId;
            }

            town = id == null ? null : troops.GetTown(id);
            if (town == null)
            {
                error = $"No town \"{string.Join(" ", args ?? new List<string>())}\". Use a town id like town_EN1 or a town's name.";
                return false;
            }

            return true;
        }

        private static string Describe(BandFailure failure)
        {
            switch (failure)
            {
                case BandFailure.NoTroop: return "its troop doesn't exist in this game";
                case BandFailure.NoMenAdded: return "no men could be added";
                case BandFailure.NotFound: return "no band has that number";
                case BandFailure.AlreadyFull: return "already full";
                case BandFailure.NotEnoughGold: return "not enough gold";
                case BandFailure.NoPlayer: return "there is no player hero";
                case BandFailure.OverCapacity: return "the party is at band capacity";
                case BandFailure.AlreadySold: return "sold";
                case BandFailure.NotInTown: return "not in a town";
                case BandFailure.NoOffer: return "no such offer";
                default: return failure.ToString();
            }
        }
    }
}
