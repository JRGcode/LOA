using System.Globalization;
using System.Text;
using LOA.Adapters;
using LOA.Services.Content;
using LOA.Systems.Bands;
using TaleWorlds.Localization;

namespace LOA.Systems.Contracts
{
    /// <summary>Player-facing contract text. Every string has a loa_ id; content texts come from the contract's XML.</summary>
    internal static class ContractTexts
    {
        public static TextObject HeroName(string heroId) =>
            CampaignContracts.FindHero(heroId)?.Name ?? new TextObject("{=loa_contract_someone}someone");

        public static TextObject SettlementName(string settlementId) =>
            CampaignContracts.FindSettlement(settlementId)?.Name ?? new TextObject("{=loa_contract_somewhere}somewhere");

        /// <summary>A content text with the contract's variables filled in.</summary>
        public static TextObject Fill(string text, string giverId, string townId, string targetId, int parties) =>
            new TextObject(text)
                .SetTextVariable("GIVER", HeroName(giverId))
                .SetTextVariable("TOWN", SettlementName(townId))
                .SetTextVariable("VILLAGE", SettlementName(targetId))
                .SetTextVariable("PARTIES", parties);

        public static TextObject Title(ContractTemplate? template, ActiveContract contract) =>
            template == null
                ? new TextObject("{=loa_contract_quest_title}Contract")
                : Fill(template.Title, contract.GiverId, contract.TownId, contract.TargetId, contract.Parties);

        public static TextObject Title(ContractTemplate template, ContractOffer offer) =>
            Fill(template.Title, offer.GiverId, offer.TownId, offer.TargetId, offer.Parties);

        public static TextObject Description(ContractTemplate? template, ActiveContract contract) =>
            template == null
                ? new TextObject("{=loa_contract_quest_no_text}This contract's content is no longer loaded.")
                : Fill(template.Description, contract.GiverId, contract.TownId, contract.TargetId, contract.Parties);

        public static TextObject Task(ActiveContract contract) =>
            new TextObject("{=loa_contract_quest_task_text}Beat the {PARTIES} raider parties near {VILLAGE}.")
                .SetTextVariable("PARTIES", contract.Parties)
                .SetTextVariable("VILLAGE", SettlementName(contract.TargetId));

        public static TextObject Danger(ContractDanger danger)
        {
            switch (danger)
            {
                case ContractDanger.Low: return new TextObject("{=loa_contract_danger_low}Low");
                case ContractDanger.Moderate: return new TextObject("{=loa_contract_danger_moderate}Moderate");
                case ContractDanger.High: return new TextObject("{=loa_contract_danger_high}High");
                default: return new TextObject("{=loa_contract_danger_deadly}Deadly");
            }
        }

        /// <summary>The board entry's title line: who, what, the tier and the danger.</summary>
        public static string OfferLine(ContractOffer offer, ContractQuote quote) =>
            new TextObject("{=loa_contract_offer_line}{GIVER}: {TITLE} (tier {TIER}, {DANGER})")
                .SetTextVariable("GIVER", HeroName(offer.GiverId))
                .SetTextVariable("TITLE", Title(quote.Template, offer))
                .SetTextVariable("TIER", offer.Tier)
                .SetTextVariable("DANGER", Danger(quote.Danger))
                .ToString();

        /// <summary>The board entry's tooltip: the job, the pay, the time and the risk.</summary>
        public static string OfferHint(ContractOffer offer, ContractQuote quote)
        {
            var text = new StringBuilder();
            text.Append(Fill(quote.Template.Description, offer.GiverId, offer.TownId, offer.TargetId, offer.Parties));
            text.Append("\n\n").Append(new TextObject("{=loa_contract_offer_pay}Pay: {GOLD}{GOLD_ICON}, {PRESTIGE} Prestige, +{RELATION} relation with {GIVER}.")
                .SetTextVariable("GOLD", quote.Gold)
                .SetTextVariable("GOLD_ICON", BandTexts.GoldIcon)
                .SetTextVariable("PRESTIGE", quote.Prestige)
                .SetTextVariable("RELATION", quote.Tier.Relation)
                .SetTextVariable("GIVER", HeroName(offer.GiverId)));
            text.Append('\n').Append(new TextObject("{=loa_contract_offer_fail}Failing or abandoning it: {RELATION} relation.")
                .SetTextVariable("RELATION", quote.Tier.FailRelation.ToString(CultureInfo.InvariantCulture)));
            text.Append('\n').Append(new TextObject("{=loa_contract_offer_days}Time: {DAYS} days.")
                .SetTextVariable("DAYS", quote.Template.Days.ToString("0.#", CultureInfo.InvariantCulture)));
            text.Append('\n').Append(new TextObject("{=loa_contract_offer_danger}Danger: {DANGER}. About {ENEMY} raiders in all, against your {PLAYER} men.")
                .SetTextVariable("DANGER", Danger(quote.Danger))
                .SetTextVariable("ENEMY", quote.EnemyMen)
                .SetTextVariable("PLAYER", quote.PlayerMen));
            return text.ToString();
        }

        public static TextObject Accepted(ActiveContract contract, ContractTemplate? template) =>
            new TextObject("{=loa_contract_accepted}You take the contract: {TITLE}. You have {DAYS} days.")
                .SetTextVariable("TITLE", Title(template, contract))
                .SetTextVariable("DAYS", (contract.DueDay - contract.StartDay).ToString("0.#", CultureInfo.InvariantCulture));

        public static TextObject Progress(ActiveContract contract) =>
            new TextObject("{=loa_contract_progress}Raiders beaten: {DONE} of {ALL}.")
                .SetTextVariable("DONE", contract.Defeated)
                .SetTextVariable("ALL", contract.Parties);

        public static TextObject Ended(ContractEnd end, ContractTemplate? template)
        {
            var title = Title(template, end.Contract);
            switch (end.Outcome)
            {
                case ContractOutcome.Succeeded:
                    return new TextObject("{=loa_contract_succeeded}Contract done: {TITLE}. {GIVER} pays you {GOLD} denars, and you gain {PRESTIGE} Prestige.")
                        .SetTextVariable("TITLE", title)
                        .SetTextVariable("GIVER", HeroName(end.Contract.GiverId))
                        .SetTextVariable("GOLD", end.Gold)
                        .SetTextVariable("PRESTIGE", ((int)end.Prestige).ToString(CultureInfo.InvariantCulture));
                case ContractOutcome.Failed:
                    return new TextObject("{=loa_contract_failed}Contract failed: {TITLE}. {GIVER} will remember it.")
                        .SetTextVariable("TITLE", title)
                        .SetTextVariable("GIVER", HeroName(end.Contract.GiverId));
                default:
                    return new TextObject("{=loa_contract_cancelled}Contract cancelled: {TITLE}. No one holds it against you.")
                        .SetTextVariable("TITLE", title);
            }
        }

        public static TextObject PrestigeLine(int prestige) =>
            new TextObject("{=loa_prestige_line}Prestige: {PRESTIGE}.").SetTextVariable("PRESTIGE", prestige);

        public static TextObject ContractsLine(int active, int max) =>
            new TextObject("{=loa_contract_camp_line}Contracts held: {COUNT} of {MAX}.")
                .SetTextVariable("COUNT", active)
                .SetTextVariable("MAX", max);

        public static TextObject ContractLine(ActiveContract contract, ContractTemplate? template, double now) =>
            new TextObject("{=loa_contract_camp_entry}{TITLE}: {DONE} of {ALL} beaten, {DAYS} day(s) left.")
                .SetTextVariable("TITLE", Title(template, contract))
                .SetTextVariable("DONE", contract.Defeated)
                .SetTextVariable("ALL", contract.Parties)
                .SetTextVariable("DAYS", ((int)System.Math.Max(0, System.Math.Ceiling(contract.DueDay - now))).ToString(CultureInfo.InvariantCulture));
    }
}
