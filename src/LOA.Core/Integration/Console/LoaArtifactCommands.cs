using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using LOA.Services;
using LOA.Services.Content;
using LOA.Systems.Artifacts;
using LOA.Systems.Camp;
using TaleWorlds.Library;

namespace LOA.Integration.Console
{
    /// <summary>
    /// Debug commands for artifacts (C12). Plain English, as console output is developer tooling.
    /// Pattern as in LoaSpawnCommands (CommandLineFunctionality in refs/1.5.7).
    /// </summary>
    internal static class LoaArtifactCommands
    {
        private const string SystemName = ArtifactService.SystemName;

        [CommandLineFunctionality.CommandLineArgumentFunction("commission_offer", "loa")]
        public static string CommissionOffer(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (!ArtifactCommissions.Enabled || LoaServices.ArtifactCommissions.Active != null)
            {
                return "Commissions are disabled or an expedition is already running.";
            }

            var templates = LoaServices.Content?.ArtifactCommissions;
            var id = args.FirstOrDefault();
            if (id == null || templates?.Find(id) == null)
            {
                return "Usage: loa.commission_offer <id>. Profiles: " + string.Join(", ", templates?.Entries.Select(e => e.Id) ?? Enumerable.Empty<string>());
            }

            if (!Adapters.CampaignCommissionHeroes.Eligible().Any())
            {
                return "Bring an eligible adult companion or family member into your party.";
            }

            return ArtifactCommissions.QueuePartyRequest(id)
                ? "Commission request added to the Artifacts tab."
                : "There is no room for a request or every eligible traveler has already made one.";
        });

        [CommandLineFunctionality.CommandLineArgumentFunction("commission_status", "loa")]
        public static string CommissionStatus(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var trip = LoaServices.ArtifactCommissions.Active;
            if (trip == null)
            {
                var requests = ArtifactCommissions.Requests();
                return "No funded expedition. Pending requests: " + (requests.Count == 0 ? "none" : string.Join(", ",
                    requests.Select(r => $"{r.TemplateId} from {r.HeroId} until day {r.ExpiresDay:0.##}")));
            }

            if (LoaServices.ArtifactCommissions.ReturnedArtifact is ArtifactInstance returned)
            {
                return $"Awaiting keep or sell: {LoaServices.Artifacts.NameOf(returned)} ({returned.Rarity}).";
            }

            var odds = ArtifactRarities.All.Select(rarity => $"{rarity}: {Enumerable.Range(0, 100).Count(roll => trip.RarityAt(roll) == rarity)}%");
            return $"{trip.TemplateId}, traveler {trip.HeroId}, away {trip.TravelerAway}, elapsed {trip.Elapsed:0.##}/{trip.Days} days, paused {trip.Paused}, "
                + $"dilemmas {trip.Outcomes.Count}/{trip.Dilemmas.Count} [{string.Join(", ", trip.Outcomes)}]. Current return odds: {string.Join(", ", odds)}.";
        });

        [CommandLineFunctionality.CommandLineArgumentFunction("commission_step", "loa")]
        public static string CommissionStep(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var trip = LoaServices.ArtifactCommissions.Active;
            if (!ArtifactCommissions.Enabled || trip == null || trip.Paused || LoaServices.ArtifactCommissions.ReturnedArtifact != null
                || Adapters.CampaignCommissionHeroes.IsCaptive(trip.HeroId))
            {
                return "No active, unpaused expedition.";
            }

            var nextDay = trip.Outcomes.Count == trip.Dilemmas.Count ? trip.Days : trip.Dilemmas[trip.Outcomes.Count].Day;
            trip.Elapsed = System.Math.Max(trip.Elapsed, nextDay);
            trip.LastTick = LoaServices.Clock.Now;
            return "Expedition advanced to its next milestone. Close the console and advance campaign time by an hour.";
        });

        /// <summary>loa.artifacts lists the artifacts owned, the slots and the artifact content.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("artifacts", "loa")]
        public static string Artifacts(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var service = LoaServices.Artifacts;
            var text = new StringBuilder($"Artifacts switch {LoaServices.Settings.ArtifactsEnabled}. Wear factor {service.WearFactor:0.##}, daily Prestige {service.DailyPrestige:0.##}.");
            text.Append($"\nOwned: {service.Owned.Count}");
            foreach (var a in service.Owned)
            {
                text.Append($"\n  {a.Id} {(a.Equipped ? "[equipped]" : "[stored]")} {service.NameOf(a)} ({a.TemplateId}, {a.Rarity}, {a.EquippedSlot}), "
                    + $"durability {a.Durability:0.#}, improved {a.Improvements}, repair {service.RepairCost(a)} gold: {CampTexts.Effects(ArtifactService.BonusesOf(a))}");
            }

            text.Append("\nSlots: ").Append(string.Join(", ", ArtifactSlots.CarriedPositions.Concat(ArtifactSlots.Camp).Select(s => $"{s}={service.InSlot(s)?.Id ?? "-"}")));
            text.Append("\nTemplates: ").Append(string.Join(", ", service.Templates.Select(t => $"{t.Id} ({t.Rarity}{(t.IsUnique ? ", unique" : string.Empty)})")));
            return text.ToString();
        });

        /// <summary>loa.give_artifact &lt;template id&gt; gives the player an artifact.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("give_artifact", "loa")]
        public static string GiveArtifact(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var service = LoaServices.Artifacts;
            if (args == null || args.Count < 1)
            {
                return "Usage: loa.give_artifact <template id>. Templates: " + string.Join(", ", service.Templates.Select(t => t.Id));
            }

            var result = service.Grant(args[0], "console");
            if (!result.Ok)
            {
                return $"Not given: {result.Failure}.";
            }

            ArtifactsBehavior.TellFound();
            var a = result.Artifact!;
            return $"Gave {a.Id}: {service.NameOf(a)} ({a.Rarity}, {a.Slot}): {CampTexts.Effects(a.Bonuses)}.";
        });

        /// <summary>loa.equip_artifact &lt;artifact id&gt; puts an owned artifact in its slot.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("equip_artifact", "loa")]
        public static string EquipArtifact(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (args == null || args.Count < 1)
            {
                return "Usage: loa.equip_artifact <artifact id> [slot key]. See loa.artifacts.";
            }

            var service = LoaServices.Artifacts;
            var result = service.Equip(args[0], args.Skip(1).FirstOrDefault());
            return result.Ok
                ? $"Equipped {result.Artifact!.Id} in {result.Artifact.EquippedSlot}{(result.Replaced == null ? string.Empty : $"; {result.Replaced.Id} went back to storage")}."
                : $"Not equipped: {result.Failure}.";
        });

        /// <summary>loa.unequip_artifact &lt;artifact id&gt; puts an artifact back in storage.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("unequip_artifact", "loa")]
        public static string UnequipArtifact(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (args == null || args.Count < 1)
            {
                return "Usage: loa.unequip_artifact <artifact id>. See loa.artifacts.";
            }

            var result = LoaServices.Artifacts.Unequip(args[0]);
            return result.Ok ? $"{result.Artifact!.Id} went back to storage." : $"Not unequipped: {result.Failure}.";
        });

        /// <summary>loa.repair_artifact &lt;artifact id&gt; [free] repairs an artifact; "free" skips the town and the gold.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("repair_artifact", "loa")]
        public static string RepairArtifact(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (args == null || args.Count < 1)
            {
                return "Usage: loa.repair_artifact <artifact id> [free]. Without free it needs a town and the gold.";
            }

            var force = args.Count > 1 && args[1] == "free";
            var result = LoaServices.Artifacts.Repair(args[0], force);
            return result.Ok ? $"Repaired {result.Artifact!.Id} for {result.Gold} gold." : $"Not repaired: {result.Failure}.";
        });

        /// <summary>loa.improve_artifact &lt;artifact id&gt; [free] spends Prestige to improve an artifact (batch 2 note 9); "free" skips the town and the cost.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("improve_artifact", "loa")]
        public static string ImproveArtifact(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (args == null || args.Count < 1)
            {
                return "Usage: loa.improve_artifact <artifact id> [free]. Without free it needs a town and the Prestige.";
            }

            var force = args.Count > 1 && args[1] == "free";
            var result = LoaServices.Artifacts.Improve(args[0], force);
            return result.Ok
                ? $"Improved {result.Artifact!.Id} to {result.Artifact.Improvements} of {ArtifactService.MaxImprovements} for {result.Gold} Prestige."
                : $"Not improved: {result.Failure}.";
        });

        /// <summary>loa.artifact_wear &lt;amount&gt; wears every equipped artifact, to test breaking.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("artifact_wear", "loa")]
        public static string ArtifactWear(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (args == null || args.Count < 1 || !float.TryParse(args[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var amount) || amount <= 0f)
            {
                return "Usage: loa.artifact_wear <amount>, e.g. loa.artifact_wear 50. Quality and artifact_wear adjust the amount.";
            }

            var service = LoaServices.Artifacts;
            var broken = service.Wear(amount);
            foreach (var a in broken)
            {
                Systems.Bands.CampMenu.Message(ArtifactTexts.BrokeMessage(a, service));
            }

            return $"Applied {amount:0.#} base wear to equipped artifacts before quality and modifier adjustments. Broke: {(broken.Count == 0 ? "none" : string.Join(", ", broken.Select(a => a.Id)))}.";
        });

        /// <summary>loa.remove_artifact &lt;artifact id&gt; deletes an owned artifact, for testing.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("remove_artifact", "loa")]
        public static string RemoveArtifact(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (args == null || args.Count < 1)
            {
                return "Usage: loa.remove_artifact <artifact id>. See loa.artifacts.";
            }

            var result = LoaServices.Artifacts.Remove(args[0]);
            return result.Ok ? $"Removed {result.Artifact!.Id}." : $"Not removed: {result.Failure}.";
        });
    }
}
