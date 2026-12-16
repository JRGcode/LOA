using System.Collections.Generic;
using System.Linq;
using System.Text;
using LOA.Services;
using LOA.Systems.NpcAdventurers;
using TaleWorlds.Library;

namespace LOA.Integration.Console
{
    /// <summary>
    /// Debug commands for NPC adventurers (C25). Plain English, as console output is developer tooling. Pattern as in
    /// LoaEventCommands (CommandLineFunctionality in refs/1.5.7). A company is named by its id (loa_npc_3), its number (3),
    /// or its leader's hero id.
    /// </summary>
    internal static class LoaNpcAdventurerCommands
    {
        private const string SystemName = NpcAdventurerService.SystemName;
        private const string NotSetUp = "NPC adventurers are not set up. Load a campaign first.";

        /// <summary>loa.adventurers lists every company, what it is doing, and the named adventurers that are retired.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("adventurers", "loa")]
        public static string Adventurers(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var service = LoaServices.NpcAdventurersOrNull;
            if (service == null)
            {
                return NotSetUp;
            }

            var text = new StringBuilder($"NPC adventurers {(service.Enabled ? "on" : "off")}: {service.Companies.Count} (minimum {service.MinimumCompanies}, cap {service.Cap}).");
            foreach (var company in service.Companies)
            {
                text.Append($"\n  {company.Id}{(company.DefinitionId.Length > 0 ? $" ({company.DefinitionId})" : string.Empty)}{(company.Met ? ", met" : string.Empty)}: {service.Describe(company)}");
            }

            if (service.State.Retired.Count > 0)
            {
                text.Append("\n  Retired: " + string.Join(", ", service.State.Retired));
            }

            return text.ToString();
        });

        /// <summary>loa.spawn_adventurer [named id|random] [culture id] spawns a company at the town nearest the player.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("spawn_adventurer", "loa")]
        public static string SpawnAdventurer(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var service = LoaServices.NpcAdventurersOrNull;
            if (service == null)
            {
                return NotSetUp;
            }

            var definition = args != null && args.Count > 0 && args[0] != "random" ? args[0] : null;
            var culture = args != null && args.Count > 1 ? args[1] : null;
            var result = service.Spawn(definition, culture);
            return result.Ok ? $"Spawned {result.Company!.Id}: {service.Describe(result.Company)}" : $"Not spawned: {result.Reason}.";
        });

        /// <summary>loa.adventurer_plan &lt;company&gt; makes the company choose what to do now, as on its planning day.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("adventurer_plan", "loa")]
        public static string AdventurerPlan(List<string> args) => WithCompany(args, "loa.adventurer_plan <company>", (service, company) =>
        {
            if (company.Plan == NpcPlan.Following || company.Plan == NpcPlan.Working)
            {
                return $"{company.Id} is {company.Plan.ToString().ToLowerInvariant()}; it plans again when that ends.";
            }

            var decision = service.Plan(company);
            return $"{company.Id} chose {decision.Kind}{(decision.TownId != null ? " to " + decision.TownId : string.Empty)}{(decision.JobId != null ? " for " + decision.JobId : string.Empty)}. Now: {service.Describe(company)}";
        });

        /// <summary>
        /// loa.adventurer_take &lt;company&gt; [offer id] makes the company take a board offer now, wherever it is. Without an
        /// offer id it takes one the player has seen, else any posted offer, so the rival message can be tested.
        /// </summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("adventurer_take", "loa")]
        public static string AdventurerTake(List<string> args) => WithCompany(args, "loa.adventurer_take <company> [offer id]", (service, company) =>
        {
            var offerId = args.Count > 1 ? args[1] : null;
            if (offerId == null)
            {
                var state = LoaServices.ContractState;
                var offers = state.Offers;
                offerId = (offers.FirstOrDefault(o => state.WasSeen(o.Id)) ?? offers.FirstOrDefault())?.Id;
                if (offerId == null)
                {
                    return "No offers are posted. Visit a town's contract board, or use loa.contract_post.";
                }
            }

            return service.TakeOffer(company, offerId, out var reason)
                ? $"{company.Id} took {offerId}. Now: {service.Describe(company)}"
                : $"{company.Id} did not take {offerId}: {reason}.";
        });

        /// <summary>loa.adventurer_resolve &lt;company&gt; ends the company's contract now, rolling success or failure.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("adventurer_resolve", "loa")]
        public static string AdventurerResolve(List<string> args) => WithCompany(args, "loa.adventurer_resolve <company>", (service, company) =>
        {
            if (company.Plan != NpcPlan.Working)
            {
                return $"{company.Id} is not on a contract.";
            }

            var success = service.Resolve(company);
            return $"{company.Id} {(success ? "saw its contract through" : "failed its contract")}. Now: {service.Describe(company)}";
        });

        /// <summary>loa.hire_adventurer &lt;company&gt; [free] hires the company as its leader's line does, free if asked.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("hire_adventurer", "loa")]
        public static string HireAdventurer(List<string> args) => WithCompany(args, "loa.hire_adventurer <company> [free]", (service, company) =>
        {
            var free = args.Count > 1 && args[1] == "free";
            var cost = service.HireCost(company);
            return service.Hire(company, free, out var reason)
                ? $"Hired {company.Id}{(free ? " free" : $" for {cost} denars")}. It follows you until your next contract ends."
                : $"Not hired: {reason}.";
        });

        /// <summary>loa.dismiss_adventurer lets the hired company go.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("dismiss_adventurer", "loa")]
        public static string DismissAdventurer(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var service = LoaServices.NpcAdventurersOrNull;
            if (service == null)
            {
                return NotSetUp;
            }

            var hired = service.Hired;
            return hired != null && service.Dismiss(hired, notify: true) ? $"{hired.Id} goes its own way." : "No company is hired.";
        });

        /// <summary>
        /// loa.sponsor_company opens the sponsor picker, paying as the decision does; loa.sponsor_company &lt;hero id&gt;
        /// sends that companion or family member out at once, free. With "list" it names who could lead one.
        /// </summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("sponsor_company", "loa")]
        public static string SponsorCompany(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var service = LoaServices.NpcAdventurersOrNull;
            if (service == null)
            {
                return NotSetUp;
            }

            if (args == null || args.Count == 0)
            {
                var asked = service.AskToSponsor(LoaServices.Prestige);
                return asked.Applied ? "Pick who leads the company." : $"Can't sponsor a company: {asked.Message}.";
            }

            if (args[0] == "list")
            {
                var candidates = service.SponsorCandidates();
                return candidates.Count == 0
                    ? "No companion or grown family member in your party can lead a company."
                    : string.Join("\n", candidates.Select(c => $"{c.HeroId}: {c.Name}{(c.IsCompanion ? " (companion)" : " (family)")}"));
            }

            var result = service.Sponsor(args[0], charge: false);
            return result.Ok ? $"Sponsored {result.Company!.Id}: {service.Describe(result.Company)}." : $"Not sponsored: {result.Reason}.";
        });

        /// <summary>loa.remove_adventurer &lt;company&gt; takes the company out of the game now.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("remove_adventurer", "loa")]
        public static string RemoveAdventurer(List<string> args) => WithCompany(args, "loa.remove_adventurer <company>", (service, company) =>
            service.End(company, "removed from the console", remove: true) ? $"Removed {company.Id}." : $"{company.Id} was already gone.");

        private static string WithCompany(List<string> args, string usage, System.Func<NpcAdventurerService, NpcCompany, string> action) =>
            ConsoleGuard.Run(SystemName, () =>
            {
                var service = LoaServices.NpcAdventurersOrNull;
                if (service == null)
                {
                    return NotSetUp;
                }

                if (args == null || args.Count < 1)
                {
                    return "Usage: " + usage + ". loa.adventurers lists the companies.";
                }

                var company = service.Find(args[0]);
                return company == null ? $"No company {args[0]}. loa.adventurers lists them." : action(service, company);
            });
    }
}
