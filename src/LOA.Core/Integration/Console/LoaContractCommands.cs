using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using LOA.Adapters;
using LOA.Services;
using LOA.Systems.Contracts;
using TaleWorlds.Library;

namespace LOA.Integration.Console
{
    /// <summary>
    /// Debug commands for contracts and Prestige (C07, C08). Plain English, as console output is developer tooling.
    /// Pattern as in LoaSpawnCommands (CommandLineFunctionality in refs/1.5.7).
    /// </summary>
    internal static class LoaContractCommands
    {
        private const string SystemName = ContractService.SystemName;

        /// <summary>loa.contracts lists the active contracts and the boards.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("contracts", "loa")]
        public static string Contracts(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var service = LoaServices.Contracts;
            var now = LoaServices.Clock.Now;
            var text = new StringBuilder($"Contracts switch {LoaServices.Settings.ContractsEnabled}, spawner switch {LoaServices.Settings.SpawnerEnabled}. Prestige {LoaServices.Prestige.Amount:0.#}.");
            text.Append($"\nFinished with a success: {service.State.Succeeded}. Kingdoms offer mercenary service from {LOA.Systems.Landing.MercenaryOffers.ContractsNeeded}, ")
                .Append($"or above {LOA.Systems.Landing.MercenaryOffers.PrestigeNeeded:0} Prestige: {(LOA.Systems.Landing.MercenaryOffers.Qualified(service.State.Succeeded, LoaServices.Prestige.Amount) ? "offers open" : "not yet")}.");
            text.Append($"\nSuccessful criminal contracts: {service.State.CriminalSucceeded}.");
            foreach (var patron in service.State.LordContractsByCulture.OrderBy(entry => entry.Key))
            {
                text.Append($"\n  {patron.Key} lord contracts: {patron.Value}");
            }

            text.Append($"\nActive contracts: {service.State.Active.Count} of {ContractService.MaxActive}");
            foreach (var c in service.State.Active)
            {
                text.Append($"\n  {c.Id}: {c.TemplateId} tier {c.Tier}, giver {c.GiverId} of {c.TownId}, near {c.TargetId}, beaten {c.Defeated}/{c.Parties}, ")
                    .Append($"{(c.DueDay - now).ToString("0.#", CultureInfo.InvariantCulture)} day(s) left, pays {c.Gold} gold, {c.Prestige} Prestige, ")
                    .Append($"+{c.Relation}/{c.FailRelation} relation, parties [{string.Join(", ", c.PartyIds)}]");
            }

            text.Append($"\nOffers on the map: {service.State.Offers.Count} of {service.MapCap}");
            foreach (var o in service.State.Offers)
            {
                var left = ContractService.OfferDays - (now - o.CreatedDay);
                text.Append($"\n  {o.Id}: {o.TemplateId} tier {o.Tier} in {o.TownId}, giver {o.GiverId}, at {o.TargetId}, size {o.Parties}, ")
                    .Append($"pay x{service.PayFactor(o.GiverId).ToString("0.##", CultureInfo.InvariantCulture)}, lapses in {left.ToString("0.#", CultureInfo.InvariantCulture)} day(s)");
            }

            text.Append("\nTemplates: ").Append(string.Join(", ", service.Templates.Select(t => $"{t.Id} (tiers {string.Join("/", t.Tiers.Select(x => x.Level))})")));
            return text.ToString();
        });

        /// <summary>loa.spawn_contract &lt;id&gt; [tier] starts a contract in the player's town, or the nearest one.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("spawn_contract", "loa")]
        public static string SpawnContract(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var service = LoaServices.Contracts;
            if (args == null || args.Count < 1)
            {
                return "Usage: loa.spawn_contract <contract id> [tier]. Contracts: " + string.Join(", ", service.Templates.Select(t => t.Id));
            }

            if (!ContractsBehavior.Running)
            {
                return "Contracts or the spawner is switched off in Mod Options.";
            }

            var tier = 1;
            if (args.Count >= 2 && (!int.TryParse(args[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out tier) || tier < 1))
            {
                return $"Tier \"{args[1]}\" must be a whole number, 1 or more.";
            }

            var town = CampaignContracts.PlayerTownId();
            if (town == null)
            {
                return "No campaign is running.";
            }

            var result = service.StartDirect(args[0], tier, town);
            var text = new StringBuilder();
            foreach (var warning in result.Warnings)
            {
                LoaLog.Warn(SystemName, warning);
                text.Append("Warning: ").Append(warning).Append('\n');
            }

            if (result.Contract is not ActiveContract c)
            {
                LoaLog.Warn(SystemName, $"Could not start {args[0]}: {result.Error}");
                return text.Append("Could not start: ").Append(result.Error).ToString();
            }

            LoaLog.Info(SystemName, $"Started {c.Id} ({c.TemplateId} tier {c.Tier}) from the console in {c.TownId}");
            return text.Append($"Started {c.Id}: {c.Parties} part(ies) near {c.TargetId} for {c.GiverId} of {c.TownId}, pays {c.Gold} gold and {c.Prestige} Prestige.").ToString();
        });

        /// <summary>loa.contract_end &lt;id&gt; success|fail|cancel ends a contract now.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("contract_end", "loa")]
        public static string ContractEnd(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (args == null || args.Count < 2)
            {
                return "Usage: loa.contract_end <contract id> success|fail|cancel. See loa.contracts for ids.";
            }

            ContractOutcome outcome;
            switch (args[1].ToLowerInvariant())
            {
                case "success": outcome = ContractOutcome.Succeeded; break;
                case "fail": outcome = ContractOutcome.Failed; break;
                case "cancel": outcome = ContractOutcome.Cancelled; break;
                default: return $"\"{args[1]}\" must be success, fail or cancel.";
            }

            return LoaServices.Contracts.End(args[0], outcome)
                ? $"Ended {args[0]}: {outcome}."
                : $"There is no active contract \"{args[0]}\". See loa.contracts.";
        });

        /// <summary>loa.contract_needs [town id] says which contracts the town (default: the one the player is in, or nearest) needs today, and why not.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("contract_needs", "loa")]
        public static string ContractNeeds(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var town = args != null && args.Count > 0 ? args[0] : CampaignContracts.PlayerTownId();
            if (town == null)
            {
                return "No campaign is running.";
            }

            var needs = LoaServices.Contracts.Needs(town);
            return $"Needs in {town}: " + (needs.Count == 0
                ? "no contracts are loaded."
                : string.Join("; ", needs.Select(n => $"{n.Template.Id} {(n.Needed ? $"NEEDED (chance {n.Template.PostChance:0.###}/day)" : "not needed: " + n.Reason)}")));
        });

        /// <summary>loa.contract_post runs one day's posting now, as the daily tick does.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("contract_post", "loa")]
        public static string ContractPost(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (!ContractsBehavior.Running)
            {
                return "Contracts or the spawner is switched off in Mod Options.";
            }

            var service = LoaServices.Contracts;
            var posted = service.PostDaily();
            return $"Posted {posted} offer(s). The map now holds {service.State.Offers.Count} of {service.MapCap}: "
                + string.Join(", ", service.State.Offers.Select(o => $"{o.TemplateId} in {o.TownId}"));
        });

        /// <summary>
        /// loa.patron_letter [hero id] has a clan leader post a score contract on their town's board now (batch 2 note 12;
        /// batch 5 moved it from a letter pop-up to the board), skipping the daily chance and the cooldown. With a hero id
        /// only that town owner posts, trusted or not, even on a full board.
        /// </summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("patron_letter", "loa")]
        public static string PatronLetterCommand(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            if (!ContractsBehavior.Running)
            {
                return "Contracts or the spawner is switched off in Mod Options.";
            }

            var service = LoaServices.Contracts;
            var offer = service.PostPatron(args != null && args.Count > 0 ? args[0] : null);
            if (offer == null)
            {
                return $"No one would post score work now. It needs the player outside any kingdom, fewer than {ContractService.MaxActive} contracts, "
                    + $"a score contract in the content, a board with room and no score work on it, and a town owner at war who trusts the player ({ContractService.PatronPrestige} Prestige, or relation {ContractService.PatronRelation}). "
                    + $"Prestige now {LoaServices.Prestige.Whole}.";
            }

            ContractsBehavior.PatronNotice(offer);
            return $"{offer.GiverId} posted {offer.Id} in {offer.TownId}: {offer.TemplateId} tier {offer.Tier} against {offer.TargetId}, score {offer.Parties}.";
        });

        /// <summary>loa.harder_work asks the town the player is in for harder work, spending Prestige (batch 2 note 9).</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("harder_work", "loa")]
        public static string HarderWork(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var here = TaleWorlds.CampaignSystem.Settlements.Settlement.CurrentSettlement;
            if (here == null || !here.IsTown)
            {
                return "Enter a town first.";
            }

            var service = LoaServices.Contracts;
            var cost = service.HarderWorkCost();
            var offer = service.AskHarderWork(here.StringId, out var block);
            return offer == null
                ? $"Not posted: {block}. Level {service.HarderWorkLevel()}, cost {cost}, Prestige {LoaServices.Prestige.Whole}, cooldown {service.HarderWorkDaysLeft()} day(s) left."
                : $"Posted {offer.TemplateId} tier {offer.Tier} from {offer.GiverId} for {cost} Prestige.";
        });

        /// <summary>loa.contract_board fills the board of the town the player is in, and posts in the towns around it, skipping the daily chance and the map cap.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("contract_board", "loa")]
        public static string ContractBoard(List<string> args) => ConsoleGuard.Run(SystemName, () =>
        {
            var here = TaleWorlds.CampaignSystem.Settlements.Settlement.CurrentSettlement;
            if (here == null || !here.IsTown)
            {
                return "Enter a town first.";
            }

            var service = LoaServices.Contracts;
            var offers = service.FillBoards(here.StringId);
            return $"Posted {offers.Count} offer(s) in {here.StringId} (work it needs comes first): "
                + string.Join(", ", offers.Select(o => $"{o.TemplateId} tier {o.Tier} from {o.GiverId}"))
                + $". The map now holds {service.State.Offers.Count}: "
                + string.Join(", ", service.State.Offers.Where(o => o.TownId != here.StringId).Select(o => $"{o.TemplateId} in {o.TownId}"));
        });

        /// <summary>loa.prestige [amount] shows the player's Prestige, or adds (or with a minus, spends) some.</summary>
        [CommandLineFunctionality.CommandLineArgumentFunction("prestige", "loa")]
        public static string Prestige(List<string> args) => ConsoleGuard.Run("Prestige", () =>
        {
            var store = LoaServices.Prestige;
            if (args == null || args.Count < 1)
            {
                return $"Prestige: {store.Amount:0.#}.";
            }

            if (!float.TryParse(args[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var amount) || amount == 0)
            {
                return $"\"{args[0]}\" must be a number other than 0.";
            }

            var before = store.Amount;
            if (amount > 0)
            {
                store.Gain(amount, null);
            }
            else if (!store.TrySpend(-amount))
            {
                return $"Can't spend {-amount:0.#}: you have {store.Amount:0.#} Prestige.";
            }

            return $"Prestige {before:0.#} -> {store.Amount:0.#}.";
        });
    }
}
