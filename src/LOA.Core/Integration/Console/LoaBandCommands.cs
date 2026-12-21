using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using LOA.Services;
using LOA.Services.Content;
using LOA.Systems.Bands;
using TaleWorlds.Library;

namespace LOA.Integration.Console
{
    /// <summary>
    /// Debug commands for bands and camp recruitment. Plain English, as console output is developer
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
                + string.Concat(service.CapacityBreakdown.Modifiers.Select(m => $", {m.SourceName} {m.Value:+0.##;-0.##;0}")) + ")"
                + $", company factor x{BandTexts.Factor(service.CompanyFactor)} ({service.Ledger.TotalFullSize} men at full size)"
                + $", {LoaServices.BandUnlocks.Count} unlock(s)"
                + $", unit cap {service.UnitCap} (base {BandService.BaseUnitCap}"
                + string.Concat(service.UnitCapBreakdown.Modifiers.Select(m => $", {m.SourceName} {m.Value:+0.##;-0.##;0}")) + ")");
            if (!LoaServices.Settings.BandsEnabled)
            {
                text.Append(". Bands are switched off in Mod Options, so the camp is closed.");
            }

            foreach (var band in service.Ledger.Bands)
            {
                text.Append('\n').Append($"  #{band.Number} {BandTexts.NameOf(band)}  {band.Current}/{band.FullSize} (base {band.BaseSize}, max {service.MaxSizeOf(band)}) {band.TroopId}  template {band.TemplateId}, from {band.Source}, day {band.AcquiredDay:0}");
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

            if (!TryTemplate(args[0], out var template, out var error))
            {
                return error;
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
                var result = service.Give(template!, "console");
                if (!result.Ok)
                {
                    text.Append($"Could not give {template!.Id}: {Describe(result.Failure)}.");
                    break;
                }

                text.Append($"Gave band #{result.Band!.Number}: {result.Men} {template!.TroopId}.").Append('\n');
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

        /// <summary>loa.grow_band &lt;number&gt; grows a band by its base size for the fee, as the camp screen's Grow button does.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("grow_band", "loa")]
        public static string GrowBand(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (args == null || args.Count == 0 || !int.TryParse(args[0].TrimStart('#'), NumberStyles.Integer, CultureInfo.InvariantCulture, out var number))
            {
                return "Usage: loa.grow_band <band number>. loa.bands lists the numbers. Then loa.refill_bands fills the new places.";
            }

            var result = LoaServices.Bands.Grow(number);
            return result.Ok
                ? $"Band #{number} grew by {result.Men} places to {result.Band!.FullSize} (max {LoaServices.Bands.MaxSizeOf(result.Band)}) for {result.Gold} gold."
                : $"Could not grow band #{number}: {Describe(result.Failure)}.";
        });

        /// <summary>loa.refill_bands refills every band for gold, as the camp's refill option does.</summary>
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

        /// <summary>loa.camp opens the camp menu, as the X hotkey does on the map.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("camp", "loa")]
        public static string Camp(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var reason = CampMenu.TryOpen();
            return reason == null ? "Opened the camp menu. Close the console to see it." : "The camp can't open: " + reason;
        });

        /// <summary>loa.camp_screen opens the camp and bands screen (U01) straight from the map.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("camp_screen", "loa")]
        public static string CampScreen(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var reason = UI.Camp.CampScreenView.TryOpen();
            return reason == null ? "Opened the camp screen. Close the console to see it." : "The camp screen can't open: " + reason;
        });

        /// <summary>loa.purpose_prompt shows the prompt to choose a purpose now, whatever the company's purpose.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("purpose_prompt", "loa")]
        public static string PurposePromptNow(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            Integration.PurposePrompt.Show();
            return "Showing the purpose prompt. Close the console to see it. It would come up by itself now: "
                + (Integration.PurposePrompt.Wanted() ? "yes" : "no (a purpose is chosen, or the camp or its screen is off)") + ".";
        });

        /// <summary>loa.recruitable lists every band the camp offers now, with prices, and why any is greyed out.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("recruitable", "loa")]
        public static string Recruitable(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var recruitment = LoaServices.Recruitment;
            var service = LoaServices.Bands;
            var choices = recruitment.Choices();
            var text = new StringBuilder($"Hero culture {recruitment.HeroCultureId ?? "none"}; {service.Ledger.Count} of {service.Capacity} bands; "
                + $"company factor now x{BandTexts.Factor(service.CompanyFactor)}; {LoaServices.BandUnlocks.Count} unlock(s). {choices.Count} band(s) on offer:");
            foreach (var choice in choices)
            {
                var quote = choice.Quote;
                text.Append('\n').Append($"  {choice.Template.Id}  tier {choice.Troop.Tier}, {choice.Template.Size} {choice.Template.TroopId}, {quote.Total} gold "
                    + $"(base {quote.BaseCost}, company x{BandTexts.Factor(quote.CompanyFactor)}"
                    + string.Concat(quote.Modifiers.Modifiers.Select(m => $", {m.SourceName} {m.Value:+0.##;-0.##;0}"))
                    + (quote.FloorApplied ? ", half-price floor" : string.Empty) + ")"
                    + (choice.ByUnlock ? "  [unlocked]" : string.Empty)
                    + (choice.CanRecruit ? string.Empty : $"  [{Describe(choice.Failure)}]"));
            }

            if (!LoaServices.Settings.BandsEnabled)
            {
                text.Append('\n').Append("Note: Bands are switched off in Mod Options, so the camp is closed.");
            }

            return text.ToString();
        });

        /// <summary>loa.recruit_band &lt;id&gt; recruits a band as the camp does: same rules, same price.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("recruit_band", "loa")]
        public static string RecruitBand(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (args == null || args.Count == 0)
            {
                return "Usage: loa.recruit_band <band id>. loa.recruitable lists what the camp offers.";
            }

            var result = LoaServices.Recruitment.Recruit(args[0]);
            return result.Ok
                ? $"Recruited band #{result.Band!.Number} ({result.Band.TemplateId}): {result.Men} {result.Band.TroopId} for {result.Gold} gold."
                : $"Could not recruit {args[0]}: {Describe(result.Failure)}.";
        });

        /// <summary>
        /// loa.promote &lt;band number&gt; [troop id] lists a band's promotions with their price and experience, or promotes the
        /// whole band to the troop. loa.band_xp &lt;band number&gt; &lt;xp&gt; adds experience to the band's troop type for testing.
        /// </summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("promote", "loa")]
        public static string Promote(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (args == null || args.Count == 0 || !int.TryParse(args[0], out var number))
            {
                return "Usage: loa.promote <band number> [troop id]. Without a troop id it lists the promotions.";
            }

            var band = LoaServices.BandLedger.Find(number);
            if (band == null)
            {
                return $"There is no band #{number}.";
            }

            var promotion = LoaServices.Promotion;
            if (args.Count == 1)
            {
                var options = promotion.OptionsFor(band);
                return options.Count == 0
                    ? $"Band #{number} ({band.TroopId}) has no higher rank."
                    : $"Band #{number} ({band.TroopId}), shared experience {promotion.PoolOf(band)}:\n" + string.Join("\n", options.Select(o =>
                        $"  {o.TargetId}: {o.Men} men, {o.Gold} gold, {o.Prestige} Prestige, experience {o.XpPool}/{o.XpNeeded}, battles {o.Battles}/{o.BattlesNeeded}"
                        + (o.CanPromote ? " (ready)" : $" ({Describe(o.Failure)})")));
            }

            var result = promotion.Promote(number, args[1]);
            return result.Ok
                ? $"Promoted band #{number} to {args[1]}: {result.Men} men for {result.Gold} gold."
                : $"Could not promote band #{number}: {Describe(result.Failure)}.";
        });

        /// <summary>loa.band_battles &lt;band number&gt; &lt;battles&gt; adds battles to a band's bond and its rank, for testing.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("band_battles", "loa")]
        public static string BandBattles(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (args == null || args.Count < 2 || !int.TryParse(args[0], out var number) || !int.TryParse(args[1], out var battles))
            {
                return "Usage: loa.band_battles <band number> <battles>. Adds battles to the band's bond and to its battles at its rank.";
            }

            var band = LoaServices.BandLedger.Find(number);
            if (band == null)
            {
                return $"There is no band #{number}.";
            }

            band.Battles = Math.Max(0, band.Battles + battles);
            band.RankBattles = Math.Max(0, band.RankBattles + battles);
            return $"Band #{number}: {band.Battles} battles in all ({BandBond.LevelOf(band)}), {band.RankBattles} at this rank.";
        });

        [CommandLineFunctionality.CommandLineArgumentFunction("band_xp", "loa")]
        public static string BandXp(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (args == null || args.Count < 2 || !int.TryParse(args[0], out var number) || !int.TryParse(args[1], out var xp))
            {
                return "Usage: loa.band_xp <band number> <xp>. Adds experience to the roster's pool for the band's troop type.";
            }

            var band = LoaServices.BandLedger.Find(number);
            if (band == null)
            {
                return $"There is no band #{number}.";
            }

            var troops = LoaServices.Troops;
            troops.SetPartyXp(band.TroopId, troops.GetPartyXp(band.TroopId) + xp);
            return $"{band.TroopId} now holds {troops.GetPartyXp(band.TroopId)} experience in the roster.";
        });

        /// <summary>loa.unlock_band [id] unlocks a band for camp recruitment, as the unlock_band effect does. No id lists the unlocks.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("unlock_band", "loa")]
        public static string UnlockBand(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var unlocks = LoaServices.BandUnlocks;
            if (args == null || args.Count == 0)
            {
                return unlocks.Count == 0
                    ? "No bands are unlocked. Usage: loa.unlock_band <band id>, e.g. loa.unlock_band loa:khuzait_khans_guard."
                    : "Unlocked bands: " + string.Join(", ", unlocks.ToList());
            }

            if (!TryTemplate(args[0], out var template, out var error))
            {
                return error;
            }

            return unlocks.Unlock(template!.Id)
                ? $"Unlocked {template.Id}. The camp now offers it."
                : $"{template.Id} was already unlocked.";
        });

        /// <summary>loa.lock_band &lt;id&gt; takes an unlock away again, for testing.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("lock_band", "loa")]
        public static string LockBand(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (args == null || args.Count == 0)
            {
                return "Usage: loa.lock_band <band id>.";
            }

            return LoaServices.BandUnlocks.Lock(args[0])
                ? $"Locked {args[0]} again. Bands already recruited stay."
                : $"{args[0]} was not unlocked.";
        });

        private static bool TryTemplate(string id, out BandTemplate? template, out string error)
        {
            var templates = LoaServices.Content?.Bands;
            template = templates?.Find(id);
            error = string.Empty;
            if (template != null)
            {
                return true;
            }

            var similar = templates?.Entries.Select(e => e.Id).Where(e => e.IndexOf(id, StringComparison.OrdinalIgnoreCase) >= 0).Take(10).ToList() ?? new List<string>();
            error = $"No band \"{id}\"." + (similar.Count > 0 ? " Did you mean: " + string.Join(", ", similar) : " loa.packs lists the band ids.");
            return false;
        }

        private static string Describe(BandFailure failure)
        {
            switch (failure)
            {
                case BandFailure.NoTroop: return "its troop doesn't exist in this game";
                case BandFailure.NotBattleTested: return "not enough battles at its rank";
                case BandFailure.NoMenAdded: return "no men could be added";
                case BandFailure.NotFound: return "no band has that number";
                case BandFailure.AlreadyFull: return "already full";
                case BandFailure.NotEnoughGold: return "not enough gold";
                case BandFailure.NoPlayer: return "there is no player hero";
                case BandFailure.OverCapacity: return "the party is at band capacity";
                case BandFailure.UnknownBand: return "no band with that id is loaded";
                case BandFailure.AtUnitCap: return "the band is at the unit cap";
                case BandFailure.NotRecruitable: return "not open to this hero (another culture or reward-only) and not unlocked";
                case BandFailure.TierLocked: return "above the tier the Barracks tents allow (tier 6 also needs clan tier 2)";
                default: return failure.ToString();
            }
        }
    }
}
