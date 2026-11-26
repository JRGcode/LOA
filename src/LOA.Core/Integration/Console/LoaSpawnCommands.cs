using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Spawning;
using TaleWorlds.Library;

namespace LOA.Integration.Console
{
    /// <summary>
    /// Debug commands for the PartySpawner (C06). Plain English, as console output is developer tooling.
    /// Pattern as in LoaCampCommands (CommandLineFunctionality in refs/1.5.7).
    /// </summary>
    internal static class LoaSpawnCommands
    {
        private const string SystemName = PartySpawner.SystemName;
        private const string ConsoleOwner = "console";

        /// <summary>loa.spawn_party &lt;template&gt; [tier] [behaviour] spawns a template party near the player, owned by the console.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("spawn_party", "loa")]
        public static string SpawnParty(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var spawner = LoaServices.Spawner;
            if (args == null || args.Count < 1)
            {
                return "Usage: loa.spawn_party <spawn id> [tier] [patrol|ambush|travel|flee|hold|hunt]. Spawns: "
                    + string.Join(", ", spawner.Templates.Select(t => $"{t.Id} ({BehaviourName(t.Behaviour)})"));
            }

            if (!LoaServices.Settings.SpawnerEnabled)
            {
                return "The spawner is switched off in Mod Options.";
            }

            var request = new SpawnRequest(args[0], ConsoleOwner);
            if (args.Count >= 2)
            {
                if (!int.TryParse(args[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var tier) || tier < 1)
                {
                    return $"Tier \"{args[1]}\" must be a whole number, 1 or more.";
                }

                request.Tier = tier;
            }

            if (args.Count >= 3)
            {
                if (!SpawnDefinitions.TryBehaviour(args[2], out var behaviour))
                {
                    return $"Behaviour \"{args[2]}\" must be patrol, ambush, travel, flee, hold or hunt.";
                }

                request.Behaviour = behaviour;
            }

            var result = spawner.Spawn(request);
            var text = new StringBuilder();
            foreach (var warning in result.Warnings)
            {
                LoaLog.Warn(SystemName, warning);
                text.Append("Warning: ").Append(warning).Append('\n');
            }

            if (!result.Ok)
            {
                LoaLog.Warn(SystemName, $"Could not spawn {args[0]}: {result.Error}");
                return text.Append("Could not spawn: ").Append(result.Error).ToString();
            }

            var record = result.Record!;
            LoaLog.Info(SystemName, $"Spawned {record.PartyId} from {record.TemplateId} for {record.OwnerId}: {result.Size} men, {BehaviourName(record.Behaviour)}");
            return text.Append($"Spawned {record.PartyId}: {result.Size} men, {BehaviourName(record.Behaviour)}")
                .Append(record.TargetSettlementId == null ? string.Empty : $" to {record.TargetSettlementId}")
                .Append($", leaves in {(record.ExpiresDay - LoaServices.Clock.Now).ToString("0.#", CultureInfo.InvariantCulture)} day(s).")
                .ToString();
        });

        /// <summary>loa.spawned lists every spawned party, its owner, behaviour, time left, position, nearest town and distance from you.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("spawned", "loa")]
        public static string Spawned(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var spawner = LoaServices.Spawner;
            var now = LoaServices.Clock.Now;
            var parties = LoaServices.Parties;
            var records = spawner.Registry.Records;
            var player = parties.PlayerPosition;
            var text = new StringBuilder($"Spawner switch {LoaServices.Settings.SpawnerEnabled}. Spawned parties: {records.Count}");
            foreach (var r in records)
            {
                var position = parties.PartyPosition(r.PartyId);
                text.Append('\n').Append($"  {r.PartyId}: {r.TemplateId}, owner {r.OwnerId}, {BehaviourName(r.Behaviour)}")
                    .Append(r.TargetSettlementId == null ? string.Empty : $" to {r.TargetSettlementId}")
                    .Append(r.Sprung ? ", sprung" : string.Empty)
                    .Append(r.Releasing ? ", leaving after its battle" : string.Empty)
                    .Append($", {(r.ExpiresDay - now).ToString("0.#", CultureInfo.InvariantCulture)} day(s) left")
                    .Append(position == null ? ", not on the map" : $", at {position}")
                    .Append(position == null ? string.Empty : $", nearest town {parties.NearestTown(position.Value) ?? "none"}")
                    .Append(position == null || player == null ? string.Empty
                        : $", {player.Value.DistanceTo(position.Value).ToString("0.#", CultureInfo.InvariantCulture)} from you");
            }

            return text.ToString();
        });

        /// <summary>loa.despawn &lt;party id|all&gt; takes spawned parties off the map.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("despawn", "loa")]
        public static string Despawn(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (args == null || args.Count < 1)
            {
                return "Usage: loa.despawn <party id|all>. loa.spawned lists the ids.";
            }

            var spawner = LoaServices.Spawner;
            if (args[0] == "all")
            {
                return $"Removed {spawner.ReleaseEverything()} spawned part(ies). Any in a battle leave when it ends.";
            }

            return spawner.ReleaseParty(args[0])
                ? $"Removed {args[0]}. If it was in a battle it leaves when the battle ends."
                : $"No spawned party {args[0]}. loa.spawned lists them.";
        });

        private static string BehaviourName(SpawnBehaviour behaviour) => behaviour.ToString().ToLowerInvariant();
    }
}
