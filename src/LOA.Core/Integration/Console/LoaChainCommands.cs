using System.Collections.Generic;
using System.Linq;
using System.Text;
using LOA.Services;
using LOA.Systems.Chains;
using LOA.Systems.Decisions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Library;

namespace LOA.Integration.Console
{
    /// <summary>
    /// Debug commands for decisions and chains (C16, C17). Plain English, as console output is developer tooling.
    /// Pattern as in LoaEventCommands (CommandLineFunctionality in refs/1.5.7).
    /// </summary>
    internal static class LoaChainCommands
    {
        /// <summary>loa.decisions lists every decision, whether it can be taken now and why not.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("decisions", "loa")]
        public static string Decisions(List<string> args) => ConsoleGuard.Run(DecisionService.SystemName, () =>
        {
            var service = LoaServices.Decisions;
            var visible = new HashSet<string>(service.Visible().Select(v => v.Template.Id));
            var text = new StringBuilder($"Decisions {LoaServices.Settings.DecisionsEnabled}. {service.All.Count()} loaded, {visible.Count} open to you.");
            foreach (var template in service.All.OrderBy(d => d.Category ?? string.Empty).ThenBy(d => d.Id))
            {
                var view = service.ViewOf(template.Id);
                var state = !visible.Contains(template.Id) ? "hidden"
                    : view == null || view.Enabled ? "ready"
                    : "blocked: " + string.Join("; ", view.Reasons.Select(r => r.Plain()));
                text.Append($"\n  {template.Id} [{template.Category ?? "-"}] cooldown {template.CooldownDays}d, {state}");
            }

            return text.ToString();
        });

        /// <summary>loa.take_decision &lt;id&gt; [force] takes a decision now. With force its conditions and cooldown are skipped.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("take_decision", "loa")]
        public static string TakeDecision(List<string> args) => ConsoleGuard.Run(DecisionService.SystemName, () =>
        {
            var service = LoaServices.Decisions;
            if (args == null || args.Count < 1)
            {
                return "Usage: loa.take_decision <decision id> [force]. Decisions: " + string.Join(", ", service.All.Select(d => d.Id));
            }

            var force = args.Count > 1 && args[1] == "force";
            if (!service.Take(args[0], force, out var message, out var lines))
            {
                return $"Not taken: {message}.";
            }

            return $"Took {args[0]}{(force ? " (forced)" : string.Empty)}." + string.Concat(lines.Select(l => "\n  " + l.Plain()));
        });

        /// <summary>loa.start_chain &lt;id&gt; starts a chain at its first stage, even if it is once-only and has run.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("start_chain", "loa")]
        public static string StartChain(List<string> args) => ConsoleGuard.Run(ChainService.SystemName, () =>
        {
            var service = LoaServices.Chains;
            if (args == null || args.Count < 1)
            {
                return "Usage: loa.start_chain <chain id>. Chains: " + string.Join(", ", service.All.Select(c => c.Id));
            }

            var settlement = MobileParty.MainParty?.CurrentSettlement?.StringId;
            var settlements = settlement == null ? null : new Dictionary<string, string> { ["settlement"] = settlement };
            if (!service.Start(args[0], null, settlements, force: true, out var reason))
            {
                return $"Not started: {reason}.";
            }

            return Describe(service, args[0]);
        });

        /// <summary>loa.chain_goto &lt;id&gt; &lt;stage&gt; moves a running chain to a stage.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("chain_goto", "loa")]
        public static string ChainGoto(List<string> args) => ConsoleGuard.Run(ChainService.SystemName, () =>
        {
            if (args == null || args.Count < 2)
            {
                return "Usage: loa.chain_goto <chain id> <stage id>";
            }

            var service = LoaServices.Chains;
            return service.GoTo(args[0], args[1], out var reason) ? Describe(service, args[0]) : $"Not moved: {reason}.";
        });

        /// <summary>loa.chain_stop &lt;id&gt; ends a running chain with the result "stopped" and cleans up its parties and events.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("chain_stop", "loa")]
        public static string ChainStop(List<string> args) => ConsoleGuard.Run(ChainService.SystemName, () =>
        {
            if (args == null || args.Count < 1)
            {
                return "Usage: loa.chain_stop <chain id>";
            }

            return LoaServices.Chains.Stop(args[0], out var reason) ? $"Stopped {args[0]}." : $"Not stopped: {reason}.";
        });

        /// <summary>loa.chains lists the chains, the running ones with their stage and objectives, and how the others ended.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("chains", "loa")]
        public static string Chains(List<string> args) => ConsoleGuard.Run(ChainService.SystemName, () =>
        {
            var service = LoaServices.Chains;
            var text = new StringBuilder($"Chains {LoaServices.Settings.ChainsEnabled}. {service.All.Count()} loaded.");
            foreach (var chain in service.All.OrderBy(c => c.Id))
            {
                if (service.IsRunning(chain.Id))
                {
                    text.Append("\n").Append(Describe(service, chain.Id));
                    continue;
                }

                var end = service.State.LastEnd(chain.Id);
                text.Append($"\n  {chain.Id}: {(end == null ? "not started" : $"ended with {end.Result} on day {end.Day:0.#}")}{(chain.Repeatable ? ", repeatable" : string.Empty)}");
            }

            return text.ToString();
        });

        private static string Describe(ChainService service, string chainId)
        {
            var entry = service.Journal().FirstOrDefault(j => j.Chain.Id == chainId);
            if (entry == null)
            {
                var ended = service.EndedWith(chainId);
                return ended == null ? $"{chainId} is not running." : $"{chainId} ended with {ended}.";
            }

            var run = entry.Run;
            var text = new StringBuilder($"  {chainId} on stage {run.StageId}{(entry.DaysLeft == null ? string.Empty : $", {entry.DaysLeft:0.#} day(s) left")}");
            var scopes = run.Heroes.Select(p => $"{p.Key}={p.Value}").Concat(run.Settlements.Select(p => $"{p.Key}={p.Value}")).ToList();
            if (scopes.Count > 0)
            {
                text.Append($", scopes {string.Join(", ", scopes)}");
            }

            for (var i = 0; i < entry.Objectives.Count; i++)
            {
                var objective = entry.Objectives[i].Objective;
                var party = run.Parties.TryGetValue(i, out var p) ? $", party {p}" : string.Empty;
                text.Append($"\n    [{(entry.Objectives[i].Done ? "x" : " ")}] {objective.Type}{(objective.EventId == null ? string.Empty : " " + objective.EventId)}"
                    + $"{(objective.Scope == null ? string.Empty : " " + objective.Scope)}{party}");
            }

            return text.ToString();
        }
    }
}
