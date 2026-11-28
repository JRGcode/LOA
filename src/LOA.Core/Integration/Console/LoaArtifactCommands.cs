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

        /// <summary>loa.artifacts lists the artifacts owned, the slots and the artifact content.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("artifacts", "loa")]
        public static string Artifacts(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var service = LoaServices.Artifacts;
            var text = new StringBuilder($"Artifacts switch {LoaServices.Settings.ArtifactsEnabled}. Wear factor {service.WearFactor:0.##}, daily Prestige {service.DailyPrestige:0.##}.");
            text.Append($"\nOwned: {service.Owned.Count}");
            foreach (var a in service.Owned)
            {
                text.Append($"\n  {a.Id} {(a.Equipped ? "[equipped]" : "[stored]")} {service.NameOf(a)} ({a.TemplateId}, {a.Rarity}, {a.Slot}), "
                    + $"durability {a.Durability:0.#}, repair {service.RepairCost(a)} gold: {CampTexts.Effects(a.Bonuses)}");
            }

            text.Append("\nSlots: ").Append(string.Join(", ", ArtifactSlots.All.Select(s => $"{s}={service.InSlot(s)?.Id ?? "-"}")));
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
                return "Usage: loa.equip_artifact <artifact id>. See loa.artifacts.";
            }

            var service = LoaServices.Artifacts;
            var result = service.Equip(args[0]);
            return result.Ok
                ? $"Equipped {result.Artifact!.Id} in {result.Artifact.Slot}{(result.Replaced == null ? string.Empty : $"; {result.Replaced.Id} went back to storage")}."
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

        /// <summary>loa.artifact_wear &lt;amount&gt; wears every equipped artifact, to test breaking.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("artifact_wear", "loa")]
        public static string ArtifactWear(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (args == null || args.Count < 1 || !float.TryParse(args[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var amount) || amount <= 0f)
            {
                return "Usage: loa.artifact_wear <amount>, e.g. loa.artifact_wear 50. It is scaled by artifact_wear.";
            }

            var service = LoaServices.Artifacts;
            var broken = service.Wear(amount);
            foreach (var a in broken)
            {
                Systems.Bands.CampMenu.Message(ArtifactTexts.BrokeMessage(a, service));
            }

            return $"Wore equipped artifacts by {amount * service.WearFactor:0.#}. Broke: {(broken.Count == 0 ? "none" : string.Join(", ", broken.Select(a => a.Id)))}.";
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
