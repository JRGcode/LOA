using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Adapters;
using LOA.Integration;
using LOA.Services;
using LOA.Systems.Bands;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace LOA.Systems.Provisions
{
    /// <summary>
    /// The Provisions system in game (C04): saves the stockpile, charges travel every hour by distance, ground
    /// and party size, starves men at zero every day, pools the party's food into provisions once, turns them back into grain when provisions end, and adds
    /// "Buy provisions" to the town menu. Only the adventurer's own party, and only with the switch on
    /// (Integration/Upkeep). Follows refs/1.5.7 FoodConsumptionBehavior (daily party tick) and
    /// PlayerTownVisitCampaignBehavior (the "town" menu). Keys are in State/SaveIds.md.
    /// Nothing here throws into the game: every callback is guarded.
    /// </summary>
    internal sealed class ProvisionsBehavior : CampaignBehaviorBase
    {
        private const string SystemName = "Provisions";
        private const string AmountKey = "loa_provisions";
        private const string ConvertedKey = "loa_provisions_converted";
        private const string TownSoldKey = "loa_provisions_town_sold";
        private const string TownMenuId = "town";
        private const int LowWarningDays = 3;
        private const int BuyFill = -1;

        private static readonly int[] BuyAmounts = { 10, 25, 50 };

        private float _savedAmount;
        private bool _savedConverted;
        private Dictionary<string, float> _savedTownSold = new Dictionary<string, float>();
        private CampaignVec2? _lastPosition;
        private bool _loggedTickFailure;

        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
            CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, OnHourlyTick);
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, OnDailyTick);
            CampaignEvents.DailyTickPartyEvent.AddNonSerializedListener(this, OnDailyPartyTick);
        }

        public override void SyncData(IDataStore dataStore)
        {
            try
            {
                if (dataStore.IsSaving)
                {
                    // Always saved. Once provisions end (switch off, clan landed) the stockpile is already grain again.
                    _savedAmount = LoaServices.ProvisionStore.Amount;
                    _savedConverted = LoaServices.ProvisionStore.Converted;
                    _savedTownSold = new Dictionary<string, float>(LoaServices.ProvisionStore.TownSold);
                }

                // A save from before C04 has neither key, so both keep their defaults: empty and not yet pooled.
                dataStore.SyncData(AmountKey, ref _savedAmount);
                dataStore.SyncData(ConvertedKey, ref _savedConverted);

                // A save from before town stocks has no key: every market starts full.
                dataStore.SyncData(TownSoldKey, ref _savedTownSold);
                _savedTownSold ??= new Dictionary<string, float>();
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to save or load provisions", ex);
            }
        }

        private void OnSessionLaunched(CampaignGameStarter starter)
        {
            try
            {
                LoaServices.ProvisionStore.Load(_savedAmount, _savedConverted, _savedTownSold);
                LoaLog.Info(SystemName, $"Loaded {LoaServices.ProvisionStore.Amount:0.#} provisions (food pooled: {_savedConverted})");
                // The adventurer state is new for each campaign (LoaServices.Initialize), so this never stacks.
                LoaServices.Adventurers.Changed += ReturnFoodIfEnded;
                AddTownMenu(starter);
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to start provisions", ex);
            }
        }

        // ---- Ticks ----

        private void OnHourlyTick()
        {
            try
            {
                var party = MobileParty.MainParty;
                if (party == null || !Upkeep.ProvisionsApply(party))
                {
                    _lastPosition = null;
                    ReturnFoodIfEnded();
                    return;
                }

                var service = LoaServices.Provisions;
                if (!service.Store.Converted)
                {
                    PoolFood(party, service);
                }

                // Never starving by vanilla's count: provisions do that job.
                if (party.Party.RemainingFoodPercentage < 0)
                {
                    party.Party.RemainingFoodPercentage = 0;
                }

                var position = party.Position;
                var last = _lastPosition;
                _lastPosition = position;
                if (last == null || party.CurrentSettlement != null || Hero.MainHero == null || Hero.MainHero.IsPrisoner)
                {
                    return;
                }

                // ProvisionService.TravelCost ignores jumps (teleports, loading) longer than an hour's march.
                service.Charge(position.Distance(last.Value), CampaignProvisions.GroundUnder(party));
            }
            catch (Exception ex)
            {
                if (!_loggedTickFailure)
                {
                    _loggedTickFailure = true;
                    LoaLog.Error(SystemName, "The hourly provisions tick failed", ex);
                }
            }
        }

        // Clear starvation saved before caravans stopped consuming food.
        private static void OnDailyPartyTick(MobileParty party)
        {
            if (party.Party.RemainingFoodPercentage < 0 && Upkeep.CaravanFoodExempt(party))
            {
                party.Party.RemainingFoodPercentage = 0;
            }
        }

        private void OnDailyTick()
        {
            try
            {
                // Markets restock whether or not the player lives on provisions today.
                LoaServices.Provisions.RestockTowns(CampaignProvisions.TownProsperity);

                var party = MobileParty.MainParty;
                if (party == null || !Upkeep.ProvisionsApply(party) || Hero.MainHero == null || Hero.MainHero.IsPrisoner)
                {
                    return;
                }

                var service = LoaServices.Provisions;
                if (service.Store.IsEmpty)
                {
                    var dead = service.Starve(LoaServices.Random);
                    if (dead.Count > 0)
                    {
                        LoaLog.Info(SystemName, "Starved: " + string.Join(", ", dead.Select(d => $"{d.Value} {d.Key}")));
                        Message(ProvisionTexts.Starved(dead), Colors.Red);
                    }

                    return;
                }

                var days = service.DaysLeft;
                if (days >= 0 && days <= LowWarningDays && party.CurrentSettlement == null)
                {
                    Message(ProvisionTexts.RunningLow(days), Colors.Yellow);
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "The daily provisions tick failed", ex);
            }
        }

        // The clan landed (oath, grant, founding, load) or provisions were switched off: vanilla food is back, so the
        // stockpile becomes grain again. Runs when the adventurer flag changes and every hour, which also catches the
        // switch and a flag cleared before the store loaded.
        private static void ReturnFoodIfEnded()
        {
            try
            {
                var party = MobileParty.MainParty;
                var service = LoaServices.Provisions;
                if (!Upkeep.ProvisionsEnded(party) || (!service.Store.Converted && service.Store.IsEmpty))
                {
                    return;
                }

                var grain = service.Store.Whole / ProvisionRules.ProvisionsPerFoodItem;
                if (!CampaignProvisions.AddGrain(party, grain))
                {
                    LoaLog.Warn(SystemName, "No grain item to turn provisions back into; the stockpile is kept");
                    return;
                }

                service.ReturnAsFood();
                LoaLog.Info(SystemName, $"Provisions ended: returned {grain} grain to the party");
                if (grain > 0)
                {
                    Message(ProvisionTexts.ReturnedAsFood(grain), Colors.White);
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to turn provisions back into food", ex);
            }
        }

        private static void PoolFood(MobileParty party, ProvisionService service)
        {
            var items = CampaignProvisions.TakeAllFood(party);
            var added = service.ConvertFood(items);
            LoaLog.Info(SystemName, $"Pooled {items} food item(s) into {added} provisions");
            if (added > 0)
            {
                Message(ProvisionTexts.Converted(added), Colors.White);
            }
        }

        // ---- Buying in towns ----

        private static void AddTownMenu(CampaignGameStarter starter)
        {
            starter.AddGameMenuOption(TownMenuId, "loa_town_buy_provisions", "{=loa_provisions_buy_option}{LOA_BUY_PROVISIONS}",
                args => Guard(() => BuyCondition(args)),
                args => Guard(ShowBuyList),
                index: 4);
        }

        private static Town? CurrentTown()
        {
            var settlement = Settlement.CurrentSettlement;
            return settlement != null && settlement.IsTown ? settlement.Town : null;
        }

        private static bool BuyCondition(MenuCallbackArgs args)
        {
            if (!Upkeep.ProvisionsApplyToPlayer() || CurrentTown() is not Town town)
            {
                return false;
            }

            args.optionLeaveType = GameMenuOption.LeaveType.Trade;
            var service = LoaServices.Provisions;
            var price = CampaignProvisions.PricePerProvision(town);
            var stock = StockLeft(town);
            MBTextManager.SetTextVariable("LOA_BUY_PROVISIONS", new TextObject("{=loa_provisions_buy_stock}Buy provisions ({AMOUNT} of {CAPACITY}, {PRICE}{GOLD_ICON} each, {STOCK} for sale)")
                .SetTextVariable("AMOUNT", service.Store.Whole)
                .SetTextVariable("CAPACITY", service.Capacity)
                .SetTextVariable("PRICE", price)
                .SetTextVariable("STOCK", stock)
                .SetTextVariable("GOLD_ICON", BandTexts.GoldIcon));
            if (service.Room <= 0)
            {
                args.IsEnabled = false;
                args.Tooltip = new TextObject("{=loa_provisions_buy_full}Your company can carry no more provisions.");
            }
            else if (stock <= 0)
            {
                args.IsEnabled = false;
                args.Tooltip = new TextObject("{=loa_provisions_buy_sold_out}The market has no more provisions to spare. It restocks over the next week.");
            }
            else if (Hero.MainHero.Gold < price)
            {
                args.IsEnabled = false;
                args.Tooltip = new TextObject("{=loa_provisions_buy_gold}You can't afford any provisions here.");
            }
            else
            {
                var lines = ProvisionTexts.UseLines(service) + "\n" + ProvisionTexts.MarketLine(stock).ToString();
                var priceBreakdown = LoaServices.Modifiers.Calculate(LOA.Services.Modifiers.StatKeys.ProvisionsPrice);
                if (!priceBreakdown.IsEmpty)
                {
                    lines += "\n" + ProvisionTexts.PriceLines(priceBreakdown);
                }

                args.Tooltip = new TextObject("{=loa_provisions_buy_tooltip}{LINES}").SetTextVariable("LINES", lines);
            }

            return true;
        }

        private static void ShowBuyList()
        {
            if (CurrentTown() is not Town town)
            {
                return;
            }

            var service = LoaServices.Provisions;
            var price = CampaignProvisions.PricePerProvision(town);
            var affordable = Hero.MainHero.Gold / price;
            var stock = StockLeft(town);
            var elements = new List<InquiryElement>();
            foreach (var amount in BuyAmounts.Concat(new[] { BuyFill }))
            {
                var count = amount == BuyFill ? Math.Min(stock, Math.Min(service.Room, affordable)) : amount;
                var title = amount == BuyFill
                    ? new TextObject("{=loa_provisions_buy_fill}As many as you can: {COUNT} for {COST} denars")
                    : new TextObject("{=loa_provisions_buy_amount}{COUNT} provisions for {COST} denars");
                title.SetTextVariable("COUNT", count).SetTextVariable("COST", count * price);
                var enabled = count > 0 && count <= service.Room && count <= affordable && count <= stock;
                elements.Add(new InquiryElement(amount, title.ToString(), null, enabled, string.Empty));
            }

            MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(
                new TextObject("{=loa_provisions_buy_title}Buy provisions").ToString(),
                new TextObject("{=loa_provisions_buy_text_stock}Grain, salt meat and hard bread for the march, packed and salted at half again the town's grain price. {MARKET}\n\n{LINE}")
                    .SetTextVariable("MARKET", ProvisionTexts.MarketLine(stock))
                    .SetTextVariable("LINE", ProvisionTexts.CampLine(service)).ToString(),
                elements,
                isExitShown: true,
                minSelectableOptionCount: 1,
                maxSelectableOptionCount: 1,
                affirmativeText: new TextObject("{=loa_provisions_buy_confirm}Buy").ToString(),
                negativeText: new TextObject("{=loa_camp_cancel}Cancel").ToString(),
                affirmativeAction: selected => Guard(() => Buy(selected)),
                negativeAction: _ => { }));
        }

        private static void Buy(List<InquiryElement> selected)
        {
            if (selected.FirstOrDefault()?.Identifier is not int amount || CurrentTown() is not Town town)
            {
                return;
            }

            var service = LoaServices.Provisions;
            var price = CampaignProvisions.PricePerProvision(town);
            var count = Math.Min(Math.Min(amount == BuyFill ? service.Room : amount, Hero.MainHero.Gold / price), StockLeft(town));
            var added = service.Add(count);
            if (added <= 0)
            {
                return;
            }

            service.SellFromTown(town.Settlement.StringId, added);
            CampaignProvisions.PayTown(town.Settlement, added * price);
            LoaLog.Info(SystemName, $"Bought {added} provisions in {town.Settlement.StringId} for {added * price} gold");
            if (Campaign.Current?.CurrentMenuContext?.GameMenu?.StringId == TownMenuId)
            {
                GameMenu.SwitchToMenu(TownMenuId);
            }
        }

        private static int StockLeft(Town town) => LoaServices.Provisions.TownStockLeft(town.Settlement.StringId, town.Prosperity);

        // ---- Helpers ----

        private static void Message(TextObject text, Color color) => InformationManager.DisplayMessage(new InformationMessage(text.ToString(), color));

        private static bool Guard(Func<bool> check)
        {
            try
            {
                return check();
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "A provisions menu check failed", ex);
                return false;
            }
        }

        private static void Guard(Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "A provisions menu action failed", ex);
            }
        }
    }
}
