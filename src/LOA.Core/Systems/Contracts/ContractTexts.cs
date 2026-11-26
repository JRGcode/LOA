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

        public static TextObject ItemName(ContractTemplate? template) =>
            CampaignContracts.ItemName(template?.ItemId) ?? new TextObject("{=loa_contract_goods}goods");

        /// <summary>
        /// A content text with the contract's variables filled in: {GIVER}, {TOWN}, {TARGET} and {VILLAGE} (both the
        /// target), {PARTIES} and {AMOUNT} (both the size), and {ITEM} for a delivery.
        /// </summary>
        public static TextObject Fill(string text, ContractTemplate? template, string giverId, string townId, string targetId, int size) =>
            new TextObject(text)
                .SetTextVariable("GIVER", HeroName(giverId))
                .SetTextVariable("TOWN", SettlementName(townId))
                .SetTextVariable("VILLAGE", SettlementName(targetId))
                .SetTextVariable("TARGET", SettlementName(targetId))
                .SetTextVariable("PARTIES", size)
                .SetTextVariable("AMOUNT", size)
                .SetTextVariable("ITEM", ItemName(template));

        public static TextObject Title(ContractTemplate? template, ActiveContract contract) =>
            template == null
                ? new TextObject("{=loa_contract_quest_title}Contract")
                : Fill(template.Title, template, contract.GiverId, contract.TownId, contract.TargetId, contract.Parties);

        public static TextObject Title(ContractTemplate template, ContractOffer offer) =>
            Fill(template.Title, template, offer.GiverId, offer.TownId, offer.TargetId, offer.Parties);

        public static TextObject Description(ContractTemplate? template, ActiveContract contract) =>
            template == null
                ? new TextObject("{=loa_contract_quest_no_text}This contract's content is no longer loaded.")
                : Fill(template.Description, template, contract.GiverId, contract.TownId, contract.TargetId, contract.Parties);

        public static TextObject Task(ActiveContract contract, ContractTemplate? template) =>
            template?.Type == ContractType.Deliver
                ? new TextObject("{=loa_contract_quest_task_deliver}Bring {AMOUNT} {ITEM} to {GIVER} in {TOWN}, and hand them over from the town menu.")
                    .SetTextVariable("AMOUNT", contract.Parties)
                    .SetTextVariable("ITEM", ItemName(template))
                    .SetTextVariable("GIVER", HeroName(contract.GiverId))
                    .SetTextVariable("TOWN", SettlementName(contract.TownId))
                : new TextObject("{=loa_contract_quest_task_beat}Beat the {PARTIES} hostile parties near {TARGET}.")
                    .SetTextVariable("PARTIES", contract.Parties)
                    .SetTextVariable("TARGET", SettlementName(contract.TargetId));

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

        /// <summary>The board entry's title line: who, what, the tier and the danger (or the goods, for a delivery).</summary>
        public static string OfferLine(ContractOffer offer, ContractQuote quote) =>
            (quote.Template.Type == ContractType.Deliver
                ? new TextObject("{=loa_contract_offer_line_deliver}{GIVER}: {TITLE} (tier {TIER}, {HAVE} of {AMOUNT} carried)")
                    .SetTextVariable("HAVE", quote.Have)
                    .SetTextVariable("AMOUNT", offer.Parties)
                : new TextObject("{=loa_contract_offer_line}{GIVER}: {TITLE} (tier {TIER}, {DANGER})")
                    .SetTextVariable("DANGER", Danger(quote.Danger)))
                .SetTextVariable("GIVER", HeroName(offer.GiverId))
                .SetTextVariable("TITLE", Title(quote.Template, offer))
                .SetTextVariable("TIER", offer.Tier)
                .ToString();

        /// <summary>The board entry's tooltip: the job, the pay, the time and the risk.</summary>
        public static string OfferHint(ContractOffer offer, ContractQuote quote)
        {
            var template = quote.Template;
            var text = new StringBuilder();
            text.Append(Fill(template.Description, template, offer.GiverId, offer.TownId, offer.TargetId, offer.Parties));
            if (template.Outcome != null)
            {
                text.Append("\n\n").Append(Fill(template.Outcome, template, offer.GiverId, offer.TownId, offer.TargetId, offer.Parties));
            }

            text.Append("\n\n").Append(new TextObject("{=loa_contract_offer_pay}Pay: {GOLD}{GOLD_ICON}, {PRESTIGE} Prestige, +{RELATION} relation with {GIVER}.")
                .SetTextVariable("GOLD", quote.Gold)
                .SetTextVariable("GOLD_ICON", BandTexts.GoldIcon)
                .SetTextVariable("PRESTIGE", quote.Prestige)
                .SetTextVariable("RELATION", quote.Tier.Relation)
                .SetTextVariable("GIVER", HeroName(offer.GiverId)));
            text.Append('\n').Append((quote.LordGiver
                    ? new TextObject("{=loa_contract_offer_pay_lord}The wealth of {GIVER}'s clan sets the pay at {PERCENT}% of the usual.")
                    : new TextObject("{=loa_contract_offer_pay_notable}{GIVER}'s power in town sets the pay at {PERCENT}% of the usual."))
                .SetTextVariable("GIVER", HeroName(offer.GiverId))
                .SetTextVariable("PERCENT", ((int)System.Math.Round(quote.PayFactor * 100)).ToString(CultureInfo.InvariantCulture)));
            text.Append('\n').Append(new TextObject("{=loa_contract_offer_fail}Failing or abandoning it: {RELATION} relation.")
                .SetTextVariable("RELATION", quote.Tier.FailRelation.ToString(CultureInfo.InvariantCulture)));
            text.Append('\n').Append(new TextObject("{=loa_contract_offer_days}Time: {DAYS} days.")
                .SetTextVariable("DAYS", quote.Template.Days.ToString("0.#", CultureInfo.InvariantCulture)));
            if (template.Type == ContractType.Deliver)
            {
                text.Append('\n').Append(new TextObject("{=loa_contract_offer_goods}Goods: {AMOUNT} {ITEM}. You carry {HAVE}.")
                    .SetTextVariable("AMOUNT", offer.Parties)
                    .SetTextVariable("ITEM", ItemName(template))
                    .SetTextVariable("HAVE", quote.Have));
            }
            else
            {
                text.Append('\n').Append(new TextObject("{=loa_contract_offer_danger_men}Danger: {DANGER}. About {ENEMY} men in all, against your {PLAYER}.")
                    .SetTextVariable("DANGER", Danger(quote.Danger))
                    .SetTextVariable("ENEMY", quote.EnemyMen)
                    .SetTextVariable("PLAYER", quote.PlayerMen));
            }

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
            (template?.Type == ContractType.Deliver
                ? new TextObject("{=loa_contract_camp_entry_deliver}{TITLE}: carrying {DONE} of {ALL} {ITEM}, {DAYS} day(s) left.")
                    .SetTextVariable("DONE", new CampaignContracts().PlayerItemCount(template.ItemId!))
                    .SetTextVariable("ITEM", ItemName(template))
                : new TextObject("{=loa_contract_camp_entry}{TITLE}: {DONE} of {ALL} beaten, {DAYS} day(s) left.")
                    .SetTextVariable("DONE", contract.Defeated))
                .SetTextVariable("TITLE", Title(template, contract))
                .SetTextVariable("ALL", contract.Parties)
                .SetTextVariable("DAYS", ((int)System.Math.Max(0, System.Math.Ceiling(contract.DueDay - now))).ToString(CultureInfo.InvariantCulture));

        public static TextObject DeliverOption(int count) =>
            new TextObject("{=loa_contract_deliver_option}Hand over contract goods ({COUNT})").SetTextVariable("COUNT", count);

        /// <summary>A line of the hand-over tooltip: what the delivery needs and what the party carries.</summary>
        public static TextObject DeliverNeed(ActiveContract contract, ContractTemplate? template, int have) =>
            new TextObject("{=loa_contract_deliver_need}{TITLE}: {HAVE} of {AMOUNT} {ITEM}.")
                .SetTextVariable("TITLE", Title(template, contract))
                .SetTextVariable("HAVE", have)
                .SetTextVariable("AMOUNT", contract.Parties)
                .SetTextVariable("ITEM", ItemName(template));
    }
}
