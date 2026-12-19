using System.Globalization;
using System.Text;
using LOA.Adapters;
using LOA.Services.Content;
using LOA.Systems.Bands;
using LOA.Systems.Intrigue;
using TaleWorlds.Localization;

namespace LOA.Systems.Contracts
{
    /// <summary>Player-facing contract text. Every string has a loa_ id; content texts come from the contract's XML.</summary>
    internal static class ContractTexts
    {
        public static TextObject CriminalLabel => new TextObject("{=loa_contract_board_criminal}Criminal");

        public static TextObject HeroName(string heroId) =>
            CampaignContracts.FindHero(heroId)?.Name ?? new TextObject("{=loa_contract_someone}someone");

        /// <summary>A compass point for scout reports, as in "last seen north-west of Zeonica".</summary>
        public static TextObject DirectionName(MapDirection direction)
        {
            switch (direction)
            {
                case MapDirection.North: return new TextObject("{=loa_direction_north}north");
                case MapDirection.NorthEast: return new TextObject("{=loa_direction_north_east}north-east");
                case MapDirection.East: return new TextObject("{=loa_direction_east}east");
                case MapDirection.SouthEast: return new TextObject("{=loa_direction_south_east}south-east");
                case MapDirection.South: return new TextObject("{=loa_direction_south}south");
                case MapDirection.SouthWest: return new TextObject("{=loa_direction_south_west}south-west");
                case MapDirection.West: return new TextObject("{=loa_direction_west}west");
                default: return new TextObject("{=loa_direction_north_west}north-west");
            }
        }

        public static TextObject SettlementName(string settlementId) =>
            CampaignContracts.FindSettlement(settlementId)?.Name ?? new TextObject("{=loa_contract_somewhere}somewhere");

        public static TextObject ItemName(ContractTemplate? template) =>
            CampaignContracts.ItemName(template?.ItemId) ?? new TextObject("{=loa_contract_goods}goods");

        /// <summary>
        /// The target's name: the lord for a missive, the kingdom for a war contract, the nearest town, castle or village
        /// for a hideout (every hideout is just called "Hideout", batch 3 note 1), else the settlement.
        /// </summary>
        public static TextObject TargetName(ContractTemplate? template, string targetId) =>
            template?.Target == ContractTarget.Lord ? HeroName(targetId)
            : template?.Target == ContractTarget.Faction ? CampaignContracts.FactionName(targetId) ?? new TextObject("{=loa_contract_some_kingdom}an enemy kingdom")
            : template?.Target == ContractTarget.PirateParty ? CampaignContracts.FindFieldParty(targetId)?.Name ?? new TextObject(template.Type == ContractType.PartyBounty ? "{=loa_bounty_outlaws}the outlaws" : "{=loa_pirate_crew}the pirate crew")
            : template?.Type == ContractType.Hideout ? HideoutPlace(targetId)
            : SettlementName(targetId);

        /// <summary>The town, castle or village nearest a hideout, or the hideout's own name if there is none.</summary>
        public static TextObject HideoutPlace(string hideoutId)
        {
            var world = new CampaignContracts();
            var point = world.SettlementPosition(hideoutId);
            var near = point == null ? null : world.NearestSettlement(point.Value);
            return SettlementName(near ?? hideoutId);
        }

        /// <summary>A war contract's goal as a count of deeds, for the quest log and the board.</summary>
        public static TextObject WarGoalName(WarGoal goal)
        {
            switch (goal)
            {
                case WarGoal.CaptureLords: return new TextObject("{=loa_contract_quest_task_name_capture}Lords captured");
                case WarGoal.RaidVillages: return new TextObject("{=loa_contract_quest_task_name_raid}Villages raided");
                case WarGoal.Score: return new TextObject("{=loa_contract_quest_task_name_score}War score");
                default: return new TextObject("{=loa_contract_quest_task_name_battles}Battles won");
            }
        }

        /// <summary>
        /// A content text with the contract's variables filled in: {GIVER}, {TOWN}, {TARGET} and {VILLAGE} (both the
        /// target), {LORD} (a missive's lord), {PARTIES} and {AMOUNT} (both the size), {ITEM} for a delivery, and {PRISONER} for a prison break.
        /// </summary>
        public static TextObject Fill(string text, ContractTemplate? template, string giverId, string townId, string targetId, int size, string? prisonerId = null) =>
            new TextObject(text)
                .SetTextVariable("PRISONER", HeroName(prisonerId ?? string.Empty))
                .SetTextVariable("GIVER", HeroName(giverId))
                .SetTextVariable("TOWN", SettlementName(townId))
                .SetTextVariable("VILLAGE", TargetName(template, targetId))
                .SetTextVariable("TARGET", TargetName(template, targetId))
                .SetTextVariable("LORD", TargetName(template, targetId))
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
                : Fill(template.Description, template, contract.GiverId, contract.TownId, contract.TargetId, contract.Parties, contract.FieldObjective);

        private static TextObject Description(ContractTemplate template, ContractOffer offer) =>
            Fill(template.Description, template, offer.GiverId, offer.TownId, offer.TargetId, offer.Parties,
                template.Type == ContractType.PrisonBreak && LOA.Services.LoaServices.IsReady
                    ? LOA.Services.LoaServices.Contracts.PrisonerFor(offer.TownId, offer.TargetId) : null);

        /// <summary>The name of the quest log's progress bar.</summary>
        public static TextObject ProgressName(ContractTemplate? template)
        {
            switch (template?.Type)
            {
                case ContractType.Deliver: return new TextObject("{=loa_contract_quest_task_name_deliver}Goods handed over");
                case ContractType.Escort: return new TextObject("{=loa_contract_quest_task_name_escort}Caravan arrived");
                case ContractType.Missive: return new TextObject("{=loa_contract_quest_task_name_missive}Missive handed over");
                case ContractType.Hideout: return new TextObject("{=loa_contract_quest_task_name_hideout}Hideout cleared");
                case ContractType.War: return WarGoalName(template!.Goal);
                case ContractType.Transport: return new TextObject("{=loa_contract_quest_task_name_transport}Goods delivered");
                case ContractType.Vip: return new TextObject("{=loa_contract_quest_task_name_vip}Arrived safely");
                case ContractType.Task: return new TextObject("{=loa_contract_quest_task_name_task}Matter settled");
                case ContractType.ScholarTour:
                    return template!.TourProgress != null ? new TextObject(template.TourProgress)
                        : new TextObject("{=loa_contract_quest_task_name_scholar}Keepsakes collected");
                case ContractType.Tournament: return new TextObject("{=loa_contract_quest_task_name_tournament}Tournament won");
                case ContractType.BoardGame: return new TextObject("{=loa_contract_quest_task_name_board}Game won");
                case ContractType.TakeAlley: return new TextObject("{=loa_contract_quest_task_name_alley}Alley taken");
                case ContractType.Smith: return new TextObject("{=loa_contract_quest_task_name_smith}Weapon handed over");
                case ContractType.TradeProfit: return new TextObject("{=loa_contract_quest_task_name_trade}Trading profit (denars)");
                case ContractType.ScoutArmy: return new TextObject("{=loa_contract_quest_task_name_scout}Hours kept in sight");
                case ContractType.Disguise: return new TextObject("{=loa_contract_quest_task_name_disguise}Contact set up");
                case ContractType.HouseJob: return new TextObject("{=loa_contract_quest_task_name_house}House visited");
                default: return new TextObject("{=loa_contract_quest_task}Parties beaten");
            }
        }

        public static TextObject BoatRequired => new TextObject("{=loa_contract_boat_required}Your company needs a ship to take this bounty.");

        public static TextObject Task(ActiveContract contract, ContractTemplate? template) =>
            template?.Type == ContractType.PrisonBreak
                ? new TextObject("{=loa_contract_task_prison_break}Stage a prison break through the keep menu at {KEEP} and escape with {PRISONER}.")
                    .SetTextVariable("KEEP", SettlementName(contract.TargetId))
                    .SetTextVariable("PRISONER", HeroName(contract.FieldObjective ?? string.Empty))
            : template?.Type == ContractType.VillageRescue
                ? new TextObject("{=loa_contract_task_hostage}Speak to the villagers at {VILLAGE}, then enter the villa from the village menu. Free the hostage and reach the exit.")
                    .SetTextVariable("VILLAGE", SettlementName(contract.TargetId))
            : template?.Type == ContractType.PartyBounty
                ? new TextObject("{=loa_contract_task_bounty}Find and defeat {OUTLAWS}. Follow the tracked party on the campaign map; it keeps moving.")
                    .SetTextVariable("OUTLAWS", TargetName(template, contract.TargetId))
            : template?.Type == ContractType.PirateBounty
                ? new TextObject("{=loa_contract_task_pirate}Find and defeat {PIRATES}. Follow the tracked fleet on the campaign map.")
                    .SetTextVariable("PIRATES", TargetName(template, contract.TargetId))
            : template?.Type == ContractType.ScholarTour && contract.Itinerary.Count == ScholarRoute.StopCount
                ? new TextObject(template.TourTask ?? "{=loa_contract_scholar_itinerary}Collect keepsakes in order from {FIRST}, {SECOND}, and {THIRD}, then return to the scholar in {TOWN}.")
                    .SetTextVariable("GIVER", HeroName(contract.GiverId))
                    .SetTextVariable("FIRST", SettlementName(contract.Itinerary[0]))
                    .SetTextVariable("SECOND", SettlementName(contract.Itinerary[1]))
                    .SetTextVariable("THIRD", SettlementName(contract.Itinerary[2]))
                    .SetTextVariable("TOWN", SettlementName(contract.TownId))
            : template?.Type == ContractType.Hideout && template.Quiet
                ? new TextObject("{=loa_contract_quest_task_hideout_quiet}Clear the bandit hideout near {TARGET}. Go in quietly by night for the full pay: a direct assault pays only the base fee.")
                    .SetTextVariable("TARGET", HideoutPlace(contract.TargetId))
            : template?.Type == ContractType.TradeProfit
                ? new TextObject("{=loa_contract_quest_task_trade}Make {AMOUNT} denars of trading profit for {GIVER} of {TOWN}, buying goods cheap and selling them dear in any market.")
                    .SetTextVariable("AMOUNT", contract.Parties)
                    .SetTextVariable("GIVER", HeroName(contract.GiverId))
                    .SetTextVariable("TOWN", SettlementName(contract.TownId))
            : template?.Type == ContractType.ScoutArmy
                ? new TextObject("{=loa_contract_quest_task_scout}Find the party of {LORD} and keep it in sight for {AMOUNT} hours without coming to blows. Only hours spent near it on the open map count.")
                    .SetTextVariable("LORD", HeroName(contract.TargetId))
                    .SetTextVariable("AMOUNT", contract.Parties)
            : template?.Type == ContractType.Disguise
                ? new TextObject("{=loa_contract_quest_task_disguise}Go to {TARGET} by day, slip into its streets in disguise from the town menu, and set up a contact for {GIVER}.")
                    .SetTextVariable("TARGET", SettlementName(contract.TargetId))
                    .SetTextVariable("GIVER", HeroName(contract.GiverId))
            : template?.Type == ContractType.HouseJob
                ? new TextObject("{=loa_contract_quest_task_house_talk}Walk into the house {GIVER} pointed out in {TOWN}, speak to whoever is inside, and see the job through.")
                    .SetTextVariable("GIVER", HeroName(contract.GiverId))
                    .SetTextVariable("TOWN", SettlementName(contract.TargetId))
            : template?.Type == ContractType.Hideout
                ? new TextObject("{=loa_contract_quest_task_hideout}Attack the bandit hideout near {TARGET} and clear it.")
                    .SetTextVariable("TARGET", HideoutPlace(contract.TargetId))
            : template?.Type == ContractType.War
                ? (template.Goal == WarGoal.CaptureLords
                    ? new TextObject("{=loa_contract_quest_task_capture}Take {PARTIES} lord(s) of {TARGET} prisoner.")
                    : template.Goal == WarGoal.RaidVillages
                        ? new TextObject("{=loa_contract_quest_task_raid}Raid {PARTIES} village(s) of {TARGET}.")
                    : template.Goal == WarGoal.Score
                        ? new TextObject("{=loa_contract_quest_task_score}Earn {PARTIES} war score against {TARGET}: 3 for each lord taken prisoner, 2 for each field battle won, 1 for each village raided.")
                        : new TextObject("{=loa_contract_quest_task_battles}Win {PARTIES} field battle(s) against {TARGET}."))
                    .SetTextVariable("PARTIES", contract.Parties)
                    .SetTextVariable("TARGET", TargetName(template, contract.TargetId))
            : template?.Type == ContractType.Transport && ContractService.CargoOf(contract, template) is { } cargo
                ? new TextObject("{=loa_contract_quest_task_cargo}Take {AMOUNT} {ITEM} from {TOWN} to {TARGET}. They are in your inventory: arrive with fewer and you are marked a thief.")
                    .SetTextVariable("AMOUNT", cargo.Amount)
                    .SetTextVariable("ITEM", CargoName(cargo.Item))
                    .SetTextVariable("TOWN", SettlementName(contract.TownId))
                    .SetTextVariable("TARGET", SettlementName(contract.TargetId))
            : template?.Type == ContractType.Transport
                ? new TextObject("{=loa_contract_quest_task_transport}Carry {GIVER}'s goods from {TOWN} to {TARGET}.")
                    .SetTextVariable("GIVER", HeroName(contract.GiverId))
                    .SetTextVariable("TOWN", SettlementName(contract.TownId))
                    .SetTextVariable("TARGET", SettlementName(contract.TargetId))
            : template?.Type == ContractType.Vip
                ? new TextObject("{=loa_contract_quest_task_vip}Bring {PERSON} safely from {TOWN} to {TARGET}. They ride in your party and can't be hurt, but if they are taken or leave it, the contract fails.")
                    .SetTextVariable("PERSON", contract.Extra == null || contract.Extra == ContractService.WarExtra
                        ? new TextObject("{=loa_contract_vip_someone}your charge") : HeroName(contract.Extra))
                    .SetTextVariable("TOWN", SettlementName(contract.TownId))
                    .SetTextVariable("TARGET", SettlementName(contract.TargetId))
            : template?.Type == ContractType.Escort
                ? new TextObject("{=loa_contract_quest_task_escort}Ride with the caravan from {TOWN} to {TARGET} and stay with it until it is inside the gates.")
                    .SetTextVariable("TOWN", SettlementName(contract.TownId))
                    .SetTextVariable("TARGET", SettlementName(contract.TargetId))
            : template?.Type == ContractType.Missive
                ? new TextObject("{=loa_contract_quest_task_missive}Find {LORD} and hand over {GIVER}'s missive in person.")
                    .SetTextVariable("LORD", HeroName(contract.TargetId))
                    .SetTextVariable("GIVER", HeroName(contract.GiverId))
            : template?.Type == ContractType.Tournament
                ? new TextObject("{=loa_contract_quest_task_tournament}Join the tournament in {TARGET} and win it for {GIVER}.")
                    .SetTextVariable("GIVER", HeroName(contract.GiverId))
                    .SetTextVariable("TARGET", SettlementName(contract.TargetId))
            : template?.Type == ContractType.BoardGame
                ? new TextObject("{=loa_contract_quest_task_board}Play a game in the tavern or keep of {TARGET} and win it for {GIVER}.")
                    .SetTextVariable("GIVER", HeroName(contract.GiverId))
                    .SetTextVariable("TARGET", SettlementName(contract.TargetId))
            : template?.Type == ContractType.TakeAlley
                ? new TextObject("{=loa_contract_quest_task_alley}Clear the gang from an alley in {TARGET} and hold it.")
                    .SetTextVariable("TARGET", SettlementName(contract.TargetId))
            : template?.Type == ContractType.Smith
                ? new TextObject("{=loa_contract_quest_task_smith}Forge {WEAPON} of tier {TIER} or better and hand it over in {TOWN} from the town menu.")
                    .SetTextVariable("WEAPON", WeaponName(contract.Parties))
                    .SetTextVariable("TIER", SmithOrder.MinTier(contract.Tier))
                    .SetTextVariable("TOWN", SettlementName(contract.TownId))
            : template?.Type == ContractType.Task
                ? new TextObject("{=loa_contract_quest_task_task}Visit {TARGET} and settle the matter for {GIVER}.")
                    .SetTextVariable("GIVER", HeroName(contract.GiverId))
                    .SetTextVariable("TARGET", SettlementName(contract.TargetId))
            : template?.Type == ContractType.Deliver && template.Target == ContractTarget.Castle
                ? new TextObject("{=loa_contract_quest_task_deliver_castle}Bring {AMOUNT} {ITEM} to {CASTLE} for {GIVER}, and hand them over from the castle menu.")
                    .SetTextVariable("AMOUNT", contract.Parties)
                    .SetTextVariable("ITEM", ItemName(template))
                    .SetTextVariable("GIVER", HeroName(contract.GiverId))
                    .SetTextVariable("CASTLE", SettlementName(contract.TargetId))
            : template?.Type == ContractType.Deliver
                ? new TextObject("{=loa_contract_quest_task_deliver}Bring {AMOUNT} {ITEM} to {GIVER} in {TOWN}, and hand them over from the town menu.")
                    .SetTextVariable("AMOUNT", contract.Parties)
                    .SetTextVariable("ITEM", ItemName(template))
                    .SetTextVariable("GIVER", HeroName(contract.GiverId))
                    .SetTextVariable("TOWN", SettlementName(contract.TownId))
                : new TextObject("{=loa_contract_quest_task_beat}Beat the {PARTIES} hostile parties near {TARGET}.")
                    .SetTextVariable("PARTIES", contract.Parties)
                    .SetTextVariable("TARGET", SettlementName(contract.TargetId));

        private static TextObject WeaponName(int parties) => SmithOrder.Kind(parties) switch
        {
            "sword" => new TextObject("{=loa_smith_kind_sword}a one-handed sword"),
            "great_sword" => new TextObject("{=loa_smith_kind_great_sword}a two-handed sword"),
            "axe" => new TextObject("{=loa_smith_kind_axe}an axe"),
            _ => new TextObject("{=loa_smith_kind_polearm}a polearm"),
        };

        private static TextObject CargoName(string itemId) =>
            TaleWorlds.ObjectSystem.MBObjectManager.Instance?.GetObject<TaleWorlds.Core.ItemObject>(itemId)?.Name ?? new TextObject(itemId);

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
            (quote.Template.Type == ContractType.Escort || quote.Template.Type == ContractType.Missive
                || quote.Template.Type == ContractType.Transport || quote.Template.Type == ContractType.Vip || quote.Template.Type == ContractType.Disguise
                ? new TextObject("{=loa_contract_offer_line_travel}{GIVER}: {TITLE} (tier {TIER}, to {TARGET}, {DANGER})")
                    .SetTextVariable("TARGET", TargetName(quote.Template, offer.TargetId))
                    .SetTextVariable("DANGER", Danger(quote.Danger))
            : quote.Template.Type == ContractType.War || quote.Template.Type == ContractType.ScoutArmy
                ? new TextObject("{=loa_contract_offer_line_war}{GIVER}: {TITLE} (tier {TIER}, against {TARGET}, {DANGER})")
                    .SetTextVariable("TARGET", TargetName(quote.Template, offer.TargetId))
                    .SetTextVariable("DANGER", Danger(quote.Danger))
            : quote.Template.Type == ContractType.Task
                ? new TextObject("{=loa_contract_offer_line_task}{GIVER}: {TITLE} (tier {TIER}, town dilemma)")
            : quote.Template.Type == ContractType.Deliver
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
            text.Append(Description(template, offer));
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
            if (quote.Tier.RenownGain > 0)
            {
                text.Append('\n').Append(new TextObject("{=loa_contract_offer_renown}Work of this standing adds {RENOWN} renown to your clan's name.")
                    .SetTextVariable("RENOWN", quote.Tier.RenownGain));
            }

            if (VillageRelationLine(offer, quote, quote.Tier.Relation) is { } village)
            {
                text.Append('\n').Append(village);
            }

            text.Append('\n').Append((quote.LordGiver
                    ? new TextObject("{=loa_contract_offer_pay_lord}The wealth of {GIVER}'s clan sets the pay at {PERCENT}% of the usual.")
                    : new TextObject("{=loa_contract_offer_pay_notable}{GIVER}'s power in town sets the pay at {PERCENT}% of the usual."))
                .SetTextVariable("GIVER", HeroName(offer.GiverId))
                .SetTextVariable("PERCENT", ((int)System.Math.Round(quote.PayFactor * 100)).ToString(CultureInfo.InvariantCulture)));
            text.Append('\n').Append(new TextObject("{=loa_contract_offer_fail}Failing or abandoning it: {RELATION} relation.")
                .SetTextVariable("RELATION", quote.Tier.FailRelation.ToString(CultureInfo.InvariantCulture)));
            text.Append('\n').Append(new TextObject("{=loa_contract_offer_days}Time: {DAYS} days.")
                .SetTextVariable("DAYS", quote.Days.ToString("0.#", CultureInfo.InvariantCulture)));
            text.Append('\n').Append(DangerLine(offer, quote));
            if (quote.NeedsBoat)
            {
                text.Append('\n').Append(BoatRequired);
            }

            if (quote.Tier.ArtifactChance > 0f)
            {
                text.Append('\n').Append(TierArtifact(quote));
            }
            if (quote.AboveRenown)
            {
                text.Append('\n').Append(new TextObject("{=loa_contract_offer_beyond_renown}Beyond your renown: word of your name brought this work early. It pays well, and it is far more dangerous than you are used to.").ToString());
            }

            var rule = RuleLine(offer, quote);
            if (rule != null)
            {
                text.Append('\n').Append(rule);
            }

            return text.ToString();
        }

        public static TextObject TierArtifact(ContractQuote quote) => new TextObject(
            "{=loa_contract_artifact_odds}{CHANCE}% chance of a random artifact. If found, {FAMED}% famed and {MASTERWORK}% masterwork.")
            .SetTextVariable("CHANCE", (int)System.Math.Round(100 * quote.Tier.ArtifactChance))
            .SetTextVariable("FAMED", (int)System.Math.Round(100 * quote.Tier.FamedChance))
            .SetTextVariable("MASTERWORK", (int)System.Math.Round(100 * quote.Tier.MasterworkChance));

        // ---- The contract board window (the notes batch after C25, after CK3's contract window) ----

        /// <summary>The kind of work, for the board's type line.</summary>
        public static TextObject TypeName(ContractTemplate template)
        {
            switch (template.Type)
            {
                case ContractType.PrisonBreak: return new TextObject("{=loa_contract_type_breakout}Prison break");
                case ContractType.VillageRescue: return new TextObject("{=loa_contract_type_hostage}Hostage rescue");
                case ContractType.PirateBounty: return new TextObject("{=loa_contract_type_pirate}Pirate bounty");
                case ContractType.PartyBounty: return new TextObject("{=loa_contract_type_bounty}Bounty");
                case ContractType.Deliver: return new TextObject("{=loa_contract_type_deliver}Delivery");
                case ContractType.Escort: return new TextObject("{=loa_contract_type_escort}Caravan escort");
                case ContractType.Missive: return new TextObject("{=loa_contract_type_missive}Missive");
                case ContractType.Hideout: return new TextObject("{=loa_contract_type_hideout}Hideout clearing");
                case ContractType.War: return new TextObject("{=loa_contract_type_war}Mercenary work: {GOAL}").SetTextVariable("GOAL", WarGoalName(template.Goal));
                case ContractType.Transport: return new TextObject("{=loa_contract_type_transport}Transport");
                case ContractType.Vip: return new TextObject("{=loa_contract_type_vip}Personal escort");
                case ContractType.Task: return new TextObject("{=loa_contract_type_task}Settlement dilemma");
                case ContractType.Tournament: return new TextObject("{=loa_contract_type_tournament}Tournament");
                case ContractType.BoardGame: return new TextObject("{=loa_contract_type_board}Board game");
                case ContractType.TakeAlley: return new TextObject("{=loa_contract_type_alley}Alley");
                case ContractType.Smith: return new TextObject("{=loa_contract_type_smith}Smithing order");
                case ContractType.TradeProfit: return new TextObject("{=loa_contract_type_trade}Trade venture");
                case ContractType.ScoutArmy: return new TextObject("{=loa_contract_type_scout}Scouting");
                case ContractType.Disguise: return new TextObject("{=loa_contract_type_disguise}Disguised contact");
                case ContractType.HouseJob: return new TextObject("{=loa_contract_type_house}House job");
                default: return new TextObject("{=loa_contract_type_beat}Hunt");
            }
        }

        /// <summary>"Caravan escort · Danger: Moderate · 12 days".</summary>
        public static string BoardTypeLine(ContractQuote quote) =>
            (quote.Template.Type == ContractType.Task
                ? new TextObject("{=loa_contract_board_task_line}{TYPE}  ·  {DAYS} days")
                : new TextObject("{=loa_contract_board_type_line}{TYPE}  ·  Danger: {DANGER}  ·  {DAYS} days")
                    .SetTextVariable("DANGER", Danger(quote.Danger)))
                .SetTextVariable("TYPE", TypeName(quote.Template))
                .SetTextVariable("DAYS", quote.Days.ToString("0.#", CultureInfo.InvariantCulture))
                .ToString();

        /// <summary>The giver's line under their name: "Posted in Tyal".</summary>
        public static string BoardGiverLine(ContractOffer offer) =>
            new TextObject("{=loa_contract_board_giver_line}Posted in {TOWN}").SetTextVariable("TOWN", SettlementName(offer.TownId)).ToString();

        /// <summary>The description, then what the work does for the town when it says.</summary>
        public static string BoardDescription(ContractOffer offer, ContractQuote quote)
        {
            var template = quote.Template;
            var text = new StringBuilder();
            text.Append(Description(template, offer));
            if (template.Outcome != null)
            {
                text.Append("\n\n").Append(Fill(template.Outcome, template, offer.GiverId, offer.TownId, offer.TargetId, offer.Parties));
            }

            if (quote.AddsCrime)
            {
                text.Append("\n\n").Append(new TextObject(template.Type == ContractType.Task
                    ? "{=loa_contract_board_criminal_attempt}Attempting this job adds {CRIME} crime rating with the faction that governs {TOWN}."
                    : "{=loa_contract_board_criminal_acceptance}Accepting this work adds {CRIME} crime rating with the faction that governs {TOWN}.")
                    .SetTextVariable("CRIME", quote.Crime).SetTextVariable("TOWN", SettlementName(offer.TownId)));
            }

            return text.ToString();
        }

        /// <summary>When a success is exceptional: "Finish within 6 days".</summary>
        public static string BoardExceptionalWhen(ContractQuote quote) =>
            new TextObject("{=loa_contract_board_exceptional_when}Finish within {DAYS} days")
                .SetTextVariable("DAYS", (quote.Days * ContractService.ExceptionalShare).ToString("0.#", CultureInfo.InvariantCulture))
                .ToString();

        /// <summary>When a success is plain: "Finish within 12 days".</summary>
        public static string BoardSuccessWhen(ContractQuote quote) =>
            new TextObject("{=loa_contract_board_success_when}Finish within {DAYS} days")
                .SetTextVariable("DAYS", quote.Days.ToString("0.#", CultureInfo.InvariantCulture))
                .ToString();

        /// <summary>A success's gold. Exceptional pays half again.</summary>
        public static string BoardGold(ContractQuote quote, bool exceptional) =>
            (exceptional ? ContractService.ExceptionalAmount(quote.Gold) : quote.Gold).ToString(CultureInfo.InvariantCulture);

        /// <summary>A success's Prestige, shown beside LOA's Prestige icon (batch 3 note 3). Exceptional pays half again.</summary>
        public static string BoardPrestige(ContractQuote quote, bool exceptional) =>
            (exceptional ? ContractService.ExceptionalAmount(quote.Prestige) : quote.Prestige).ToString(CultureInfo.InvariantCulture);

        /// <summary>What else a success brings, one reward a line, under the gold and Prestige row.</summary>
        private static string? VillageNotable(ContractOffer offer, ContractQuote quote) => LOA.Services.LoaServices.IsReady
            ? LOA.Services.LoaServices.Contracts.VillageNotable(quote.Template, offer.TargetId, offer.GiverId) : null;

        /// <summary>A line for the village's notable, whose standing moves with the giver's. Null without one.</summary>
        private static TextObject? VillageRelationLine(ContractOffer offer, ContractQuote quote, int relation) =>
            relation != 0 && VillageNotable(offer, quote) is string notable
                ? new TextObject("{=loa_contract_board_village_relation}{RELATION} relation with {NOTABLE} of {VILLAGE}")
                    .SetTextVariable("RELATION", relation.ToString("+0;-0", CultureInfo.InvariantCulture))
                    .SetTextVariable("NOTABLE", HeroName(notable))
                    .SetTextVariable("VILLAGE", SettlementName(offer.TargetId))
                : null;

        public static string BoardRewards(ContractOffer offer, ContractQuote quote, bool exceptional)
        {
            var text = new StringBuilder();
            if (quote.Tier.Relation != 0)
            {
                text.Append('\n').Append(new TextObject("{=loa_contract_board_reward_relation}+{RELATION} relation with {GIVER}")
                    .SetTextVariable("RELATION", quote.Tier.Relation)
                    .SetTextVariable("GIVER", HeroName(offer.GiverId)));
            }

            if (VillageRelationLine(offer, quote, quote.Tier.Relation) is { } village)
            {
                text.Append('\n').Append(village);
            }

            if (quote.Tier.GearTier > 0)
            {
                text.Append('\n').Append(new TextObject("{=loa_contract_board_reward_gear}A random piece of tier {TIER} gear")
                    .SetTextVariable("TIER", quote.Tier.GearTier));
            }

            if (quote.Tier.RewardTableId != null)
            {
                text.Append('\n').Append(new TextObject("{=loa_contract_board_reward_pick}A reward of your choosing from {GIVER}")
                    .SetTextVariable("GIVER", HeroName(offer.GiverId)));
            }

            // IntrigueService.QuestDone: a finished quest leaves a lord or notable owing a minor favour, unless they owe one
            // already, so the line shows only when they owe none (batch 3 note 2).
            if (LOA.Services.LoaServices.IsReady && LOA.Services.LoaServices.Settings.IntrigueEnabled
                && LOA.Services.LoaServices.IntrigueOrNull is IntrigueService intrigue && intrigue.OutstandingFavour(offer.GiverId) == null)
            {
                text.Append('\n').Append(new TextObject("{=loa_contract_board_reward_favour}{GIVER} owes you a favour")
                    .SetTextVariable("GIVER", HeroName(offer.GiverId)));
            }

            return text.ToString().TrimStart('\n');
        }

        /// <summary>When the contract fails: if it goes wrong, is abandoned or runs out of time.</summary>
        public static string BoardFailureWhen(ContractQuote quote) =>
            new TextObject("{=loa_contract_board_failure_when}Abandoned, or not done in {DAYS} days")
                .SetTextVariable("DAYS", quote.Days.ToString("0.#", CultureInfo.InvariantCulture))
                .ToString();

        /// <summary>What failing costs, and what makes this kind of contract fail.</summary>
        public static string BoardFailures(ContractOffer offer, ContractQuote quote)
        {
            var text = new StringBuilder();
            text.Append(quote.Tier.FailRelation != 0
                ? new TextObject("{=loa_contract_board_fail_relation}{RELATION} relation with {GIVER}")
                    .SetTextVariable("RELATION", quote.Tier.FailRelation.ToString(CultureInfo.InvariantCulture))
                    .SetTextVariable("GIVER", HeroName(offer.GiverId))
                : new TextObject("{=loa_contract_board_fail_nothing}No pay, and no harm done"));
            if (VillageRelationLine(offer, quote, quote.Tier.FailRelation) is { } village)
            {
                text.Append('\n').Append(village);
            }

            var rule = RuleLine(offer, quote);
            if (rule != null)
            {
                text.Append('\n').Append(rule);
            }

            return text.ToString();
        }

        /// <summary>What lies in wait, for the failures tab.</summary>
        public static string BoardDangers(ContractOffer offer, ContractQuote quote) => DangerLine(offer, quote).ToString();

        /// <summary>A rule of this kind of contract that makes it fail, or null when it has none.</summary>
        private static TextObject? RuleLine(ContractOffer offer, ContractQuote quote)
        {
            var template = quote.Template;
            switch (template.Type)
            {
                case ContractType.War:
                    return new TextObject("{=loa_contract_offer_war_rule}Unless you serve a kingdom, you are at war with {TARGET} until it ends.")
                        .SetTextVariable("TARGET", TargetName(template, offer.TargetId));
                case ContractType.Escort:
                    return new TextObject("{=loa_contract_offer_escort_rule}Fails if the caravan is lost or arrives without you.");
                case ContractType.Vip:
                    return new TextObject("{=loa_contract_offer_vip_rule}Fails if your charge is captured or leaves your party.");
                case ContractType.Transport when template.Cargo.Count > 0:
                    return new TextObject("{=loa_contract_offer_cargo_rule}You carry their goods. Arrive with fewer than you were given and the contract fails, with crime rating for theft.");
                case ContractType.Tournament:
                    return new TextObject("{=loa_contract_offer_tournament_rule}Fails if anyone else wins the tournament.");
                case ContractType.BoardGame:
                    return new TextObject("{=loa_contract_offer_board_rule}The first game you finish with a result there settles it.");
                case ContractType.TakeAlley:
                    return new TextObject("{=loa_contract_offer_alley_rule}You need a companion free to run the alley, as the game requires.");
                case ContractType.Task:
                    return new TextObject("{=loa_contract_offer_task_rule}An unsuccessful check fails the job. Declining at the meeting ends it without penalty.");
                case ContractType.Hideout when template.Quiet:
                    return new TextObject("{=loa_contract_offer_quiet_rule}Pays half again only if you go in quietly by night. A direct assault pays the base fee.");
                case ContractType.TradeProfit:
                    return new TextObject("{=loa_contract_offer_trade_rule}Only profit on goods you bought and sold again counts, as the game reckons it for the Trade skill.");
                case ContractType.ScoutArmy:
                    return new TextObject("{=loa_contract_offer_scout_rule}Fails if you fight {LORD}'s party. Called off without penalty if the army breaks up or the war ends.")
                        .SetTextVariable("LORD", TargetName(template, offer.TargetId));
                case ContractType.Disguise:
                    return new TextObject("{=loa_contract_offer_disguise_rule}You go in alone. If the guards catch you, you are taken prisoner.");
                case ContractType.HouseJob:
                    return new TextObject("{=loa_contract_offer_house_rule}What you find inside settles it. An unsuccessful check fails the job.");
                default:
                    return null;
            }
        }

        /// <summary>The danger, and the enemy against the player's men where the contract knows them.</summary>
        private static TextObject DangerLine(ContractOffer offer, ContractQuote quote)
        {
            var template = quote.Template;
            if (template.Type == ContractType.Deliver)
            {
                return new TextObject("{=loa_contract_offer_goods}{AMOUNT} {ITEM} needed. You carry {HAVE}.")
                    .SetTextVariable("AMOUNT", offer.Parties)
                    .SetTextVariable("ITEM", ItemName(template))
                    .SetTextVariable("HAVE", quote.Have);
            }

            if (template.Type == ContractType.Hideout)
            {
                return new TextObject("{=loa_contract_offer_danger_hideout}Bandits on home ground. Only some of your men go in.");
            }

            if (template.Type == ContractType.War)
            {
                return new TextObject("{=loa_contract_offer_danger_war}{TARGET}'s lords ride with armies.")
                    .SetTextVariable("TARGET", TargetName(template, offer.TargetId));
            }

            if (template.Type == ContractType.Tournament)
            {
                return new TextObject("{=loa_contract_offer_danger_tournament}The best fighters in town will be in the lists.");
            }

            if (template.Type == ContractType.BoardGame)
            {
                return new TextObject("{=loa_contract_offer_danger_board}A contest of wits. No blades.");
            }

            if (template.Type == ContractType.TakeAlley)
            {
                return new TextObject("{=loa_contract_offer_danger_alley}A street fight against the gang that holds it.");
            }

            if (template.Type == ContractType.Smith)
            {
                return new TextObject("{=loa_contract_offer_danger_smith}Asked for: {WEAPON} of tier {TIER} or better, forged by you.")
                    .SetTextVariable("WEAPON", WeaponName(offer.Parties))
                    .SetTextVariable("TIER", SmithOrder.MinTier(offer.Tier));
            }

            if (template.Type == ContractType.Task)
            {
                return new TextObject("{=loa_contract_offer_danger_task}A test of skill, not of arms. If the check goes against you, the contract fails.");
            }

            if (template.Type == ContractType.TradeProfit)
            {
                return new TextObject("{=loa_contract_offer_danger_trade}{AMOUNT} denars of trading profit needed. Bandits prey on laden traders.")
                    .SetTextVariable("AMOUNT", offer.Parties);
            }

            if (template.Type == ContractType.ScoutArmy)
            {
                return new TextObject("{=loa_contract_offer_danger_scout}{LORD} rides with a war party. Keep it in sight for {AMOUNT} hours and stay out of its reach.")
                    .SetTextVariable("LORD", TargetName(template, offer.TargetId))
                    .SetTextVariable("AMOUNT", offer.Parties);
            }

            if (template.Type == ContractType.Disguise)
            {
                return new TextObject("{=loa_contract_offer_danger_disguise}Guards and informers in {TARGET}. Your men can't help you there.")
                    .SetTextVariable("TARGET", TargetName(template, offer.TargetId));
            }

            if (template.Type == ContractType.HouseJob)
            {
                return new TextObject("{=loa_contract_offer_danger_house}A private house in {TOWN}. Wits matter more than blades.")
                    .SetTextVariable("TOWN", SettlementName(offer.TargetId));
            }

            if (!template.BeatsParties)
            {
                return template.AmbushSpawnId == null
                    ? new TextObject("{=loa_contract_offer_danger_road}No known ambush.")
                    : new TextObject("{=loa_contract_offer_danger_ambush}Possible ambush: about {ENEMY} men against your {PLAYER}.")
                        .SetTextVariable("ENEMY", quote.EnemyMen)
                        .SetTextVariable("PLAYER", quote.PlayerMen);
            }

            return new TextObject("{=loa_contract_offer_danger_men}About {ENEMY} men against your {PLAYER}.")
                .SetTextVariable("ENEMY", quote.EnemyMen)
                .SetTextVariable("PLAYER", quote.PlayerMen);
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
                case ContractOutcome.Succeeded when end.Exceptional:
                    return new TextObject("{=loa_contract_succeeded_exceptional}Exceptional success — {TITLE}. Finished with time to spare. {GIVER} pays you {GOLD} denars and you gain {PRESTIGE} Prestige.")
                        .SetTextVariable("TITLE", title)
                        .SetTextVariable("GIVER", HeroName(end.Contract.GiverId))
                        .SetTextVariable("GOLD", end.Gold)
                        .SetTextVariable("PRESTIGE", ((int)end.Prestige).ToString(CultureInfo.InvariantCulture));
                case ContractOutcome.Succeeded:
                    return new TextObject("{=loa_contract_succeeded}Contract complete — {TITLE}. Your part of the bargain is fulfilled. {GIVER} pays you {GOLD} denars and you gain {PRESTIGE} Prestige.")
                        .SetTextVariable("TITLE", title)
                        .SetTextVariable("GIVER", HeroName(end.Contract.GiverId))
                        .SetTextVariable("GOLD", end.Gold)
                        .SetTextVariable("PRESTIGE", ((int)end.Prestige).ToString(CultureInfo.InvariantCulture));
                case ContractOutcome.Failed:
                    return new TextObject("{=loa_contract_failed}Contract failed — {TITLE}. {GIVER} will remember the unfinished agreement.")
                        .SetTextVariable("TITLE", title)
                        .SetTextVariable("GIVER", HeroName(end.Contract.GiverId));
                default:
                    return new TextObject("{=loa_contract_cancelled}Contract cancelled — {TITLE}. The agreement ends without penalty.")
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
            (template?.Type == ContractType.Escort || template?.Type == ContractType.Missive || template?.Type == ContractType.Hideout
                || template?.Type == ContractType.Transport || template?.Type == ContractType.Vip || template?.Type == ContractType.Task || template?.Type == ContractType.Tournament
                || template?.Type == ContractType.Disguise || template?.Type == ContractType.HouseJob
                ? new TextObject("{=loa_contract_camp_entry_travel}{TITLE}: to {TARGET}, {DAYS} day(s) left.")
                    .SetTextVariable("TARGET", TargetName(template, contract.TargetId))
            : template?.Type == ContractType.Deliver
                ? new TextObject("{=loa_contract_camp_entry_deliver}{TITLE}: carrying {DONE} of {ALL} {ITEM}, {DAYS} day(s) left.")
                    .SetTextVariable("DONE", new CampaignContracts().PlayerItemCount(template.ItemId!))
                    .SetTextVariable("ITEM", ItemName(template))
            : template?.Type == ContractType.TradeProfit
                ? new TextObject("{=loa_contract_camp_entry_trade}{TITLE}: {DONE} of {ALL} denars of profit made, {DAYS} day(s) left.")
                    .SetTextVariable("DONE", contract.Defeated)
            : template?.Type == ContractType.ScoutArmy
                ? new TextObject("{=loa_contract_camp_entry_scout}{TITLE}: {TARGET} kept in sight {DONE} of {ALL} hours, {DAYS} day(s) left.")
                    .SetTextVariable("TARGET", TargetName(template, contract.TargetId))
                    .SetTextVariable("DONE", contract.Defeated)
            : template?.Type == ContractType.War
                ? new TextObject("{=loa_contract_camp_entry_war}{TITLE}: {GOAL} {DONE} of {ALL}, {DAYS} day(s) left.")
                    .SetTextVariable("GOAL", WarGoalName(template.Goal))
                    .SetTextVariable("DONE", contract.Defeated)
                : new TextObject("{=loa_contract_camp_entry}{TITLE}: {DONE} of {ALL} beaten, {DAYS} day(s) left.")
                    .SetTextVariable("DONE", contract.Defeated))
                .SetTextVariable("TITLE", Title(template, contract))
                .SetTextVariable("ALL", contract.Parties)
                .SetTextVariable("DAYS", ((int)System.Math.Max(0, System.Math.Ceiling(contract.DueDay - now))).ToString(CultureInfo.InvariantCulture));

        /// <summary>The player's line to a lord they carry a missive for, with {GIVER} set by the condition.</summary>
        public const string MissiveGiveLine = "{=loa_contract_missive_give}A letter for you, from {LOA_MISSIVE_GIVER}. I was asked to see it into your hands personally.";

        public const string MissiveReplyLine = "{=loa_contract_missive_reply}Let me see the seal. Ah, yes. Tell {LOA_MISSIVE_GIVER} the letter reached my hand, and accept this for your journey.";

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
