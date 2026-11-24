using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using LOA.Integration;
using LOA.Integration.Content;
using LOA.Services;
using LOA.State;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace LOA.Systems.Bands
{
    /// <summary>
    /// The Bands system (C01) and the mercenary market (C02) in game: saves the ledger and this week's offers,
    /// disbands empty bands each day, adds the town market menu, and closes tavern mercenaries for adventurers.
    /// Follows refs/1.5.7 CampaignBehaviors/RecruitmentCampaignBehavior.cs (town_backstreet/recruit_mercenaries,
    /// the mercenary_recruit_start lines, GetMercenaryData) and PlayerTownVisitCampaignBehavior.cs (the "town"
    /// menu). Keys and ids are in State/SaveIds.md. Nothing here throws into the game: every callback is guarded.
    /// </summary>
    internal sealed class BandsBehavior : CampaignBehaviorBase
    {
        private const string SystemName = "Bands";
        private const string BandsKey = "loa_bands";
        private const string OffersKey = "loa_market_offers";

        private const string MarketMenuId = "loa_market";
        private const string TownMenuId = "town";
        private const string VolunteersOptionId = "recruit_volunteers";
        private const int FallbackMarketIndex = 6;

        private const string BackstreetMenuId = "town_backstreet";
        private const string TavernMercenariesOptionId = "recruit_mercenaries";

        private List<SavedBand>? _savedBands;
        private List<SavedMarketOffer>? _savedOffers;

        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
            CampaignEvents.OnAfterSessionLaunchedEvent.AddNonSerializedListener(this, OnAfterSessionLaunched);
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, OnDailyTick);
        }

        public override void SyncData(IDataStore dataStore)
        {
            try
            {
                if (dataStore.IsSaving)
                {
                    // Always saved, even with the switch off, so turning Bands back on finds the bands again.
                    _savedBands = LoaServices.BandLedger.Bands.Select(SavedBand.From).ToList();
                    _savedOffers = LoaServices.MarketBoard.ToList(MarketRules.WeekOf(LoaServices.Clock.Now)).Select(SavedMarketOffer.From).ToList();
                }

                dataStore.SyncData(BandsKey, ref _savedBands);
                dataStore.SyncData(OffersKey, ref _savedOffers);
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to save or load bands", ex);
            }
        }

        private void OnSessionLaunched(CampaignGameStarter starter)
        {
            try
            {
                // The game has loaded its troops by now, so band troop ids can be checked.
                ContentStartup.CheckBandTroops();

                var bands = SavedBand.RestoreAll(_savedBands, out var skipped);
                LoaServices.BandLedger.Restore(bands, out var duplicates);
                foreach (var reason in skipped.Concat(duplicates))
                {
                    LoaLog.Warn(SystemName, $"Skipped a saved band: {reason}");
                }

                var offers = SavedMarketOffer.RestoreAll(_savedOffers, out var skippedOffers);
                LoaServices.MarketBoard.Restore(offers, MarketRules.WeekOf(LoaServices.Clock.Now));
                foreach (var reason in skippedOffers)
                {
                    LoaLog.Warn(SystemName, $"Skipped a saved market offer: {reason}");
                }

                LoaServices.Bands.Reconcile();
                LoaLog.Info(SystemName, $"Loaded {bands.Count} band(s) and {offers.Count} market offer(s)");
                _savedBands = null;
                _savedOffers = null;

                AddMarketMenu(starter);
                AddTavernLine(starter);
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to start bands", ex);
            }
        }

        private void OnAfterSessionLaunched(CampaignGameStarter starter)
        {
            // After every behaviour's OnSessionLaunched, so the vanilla town menus and options exist.
            try
            {
                AddTownOption(starter);
                CloseTavernMercenaries(starter);
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to add the market to the town menu", ex);
            }
        }

        private void OnDailyTick()
        {
            try
            {
                if (!LoaServices.Settings.BandsEnabled || !LoaServices.IsReady)
                {
                    return;
                }

                foreach (var band in LoaServices.Bands.DisbandEmpty())
                {
                    var name = BandTexts.NameOf(band);
                    LoaLog.Info(SystemName, $"Disbanded band #{band.Number} ({band.TemplateId}): no men left");
                    InformationManager.DisplayMessage(new InformationMessage(
                        new TextObject("{=loa_band_disbanded}Your band of {BAND} is no more: none of its men are left.").SetTextVariable("BAND", name).ToString()));
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to check bands for the day", ex);
            }
        }

        // ---- The town option and the market menu ----

        private static void AddTownOption(CampaignGameStarter starter)
        {
            var options = starter.GetPresumedGameMenu(TownMenuId)?.MenuOptions.ToList() ?? new List<GameMenuOption>();
            var index = options.FindIndex(o => o.IdString == VolunteersOptionId);
            var found = index >= 0;
            if (!found)
            {
                LoaLog.Warn(SystemName, $"The town menu has no {VolunteersOptionId} option; putting the market at place {FallbackMarketIndex}");
            }

            starter.AddGameMenuOption(TownMenuId, "loa_market", "{=loa_market_open}Visit the mercenary market",
                args => Guard(() =>
                {
                    args.optionLeaveType = GameMenuOption.LeaveType.Recruit;
                    return LoaServices.Settings.BandsEnabled && LoaServices.IsReady && LoaServices.Troops.CurrentTownId != null;
                }),
                args => Guard(() => GameMenu.SwitchToMenu(MarketMenuId)),
                isLeave: false,
                index: found ? index + 1 : FallbackMarketIndex);
        }

        private static void AddMarketMenu(CampaignGameStarter starter)
        {
            starter.AddGameMenu(MarketMenuId, "{=loa_market_menu}{LOA_MARKET_TEXT}", args => Guard(SetMarketText));

            for (var slot = 0; slot < MarketRules.MaxOffers; slot++)
            {
                var current = slot;
                starter.AddGameMenuOption(MarketMenuId, "loa_market_offer_" + current, "{=loa_market_offer_slot_" + current + "}{LOA_MARKET_OFFER_" + current + "}",
                    args => Guard(() => OfferCondition(args, current)),
                    args => Guard(() => BuyOffer(current)));
            }

            starter.AddGameMenuOption(MarketMenuId, "loa_market_refill", "{=loa_market_refill}Refill your bands: {MEN} men for {COST}{GOLD_ICON}",
                args => Guard(() => RefillCondition(args)),
                args => Guard(RefillAll));

            starter.AddGameMenuOption(MarketMenuId, "loa_market_leave", "{=loa_market_leave}Back to the town centre",
                args => Guard(() =>
                {
                    args.optionLeaveType = GameMenuOption.LeaveType.Leave;
                    return true;
                }),
                args => Guard(() => GameMenu.SwitchToMenu(TownMenuId)),
                isLeave: true);
        }

        private static void SetMarketText()
        {
            var townId = LoaServices.Troops.CurrentTownId;
            var town = townId == null ? null : LoaServices.Troops.GetTown(townId);
            var service = LoaServices.Bands;
            service.Reconcile();

            var text = new StringBuilder();
            text.Append(new TextObject("{=loa_market_header}Sellswords drink in the market square of {TOWN}, waiting for a captain. Whole bands hire out together, and new ones arrive each week.")
                .SetTextVariable("TOWN", town?.Name ?? "?"));
            text.Append("\n\n").Append(new TextObject("{=loa_market_capacity}Bands in your company: {COUNT} of {CAPACITY}.")
                .SetTextVariable("COUNT", service.Ledger.Count)
                .SetTextVariable("CAPACITY", service.Capacity));
            var sources = BandTexts.CapacitySources(service.CapacityBreakdown);
            if (sources.Length > 0)
            {
                text.Append(' ').Append(new TextObject("{=loa_market_capacity_sources}({SOURCES})").SetTextVariable("SOURCES", sources));
            }

            foreach (var band in service.Ledger.Bands)
            {
                text.Append('\n').Append(new TextObject("{=loa_market_band_line}{BAND}: {CURRENT}/{FULL}")
                    .SetTextVariable("BAND", BandTexts.NameOf(band))
                    .SetTextVariable("CURRENT", band.Current)
                    .SetTextVariable("FULL", band.FullSize));
            }

            if (townId != null && LoaServices.Market.OffersFor(townId).Count == 0)
            {
                text.Append("\n\n").Append(new TextObject("{=loa_market_empty}No bands are for hire here this week."));
            }

            MBTextManager.SetTextVariable("LOA_MARKET_TEXT", text.ToString());
        }

        private static bool OfferCondition(MenuCallbackArgs args, int slot)
        {
            var townId = LoaServices.Troops.CurrentTownId;
            if (townId == null)
            {
                return false;
            }

            var market = LoaServices.Market;
            var offer = market.OffersFor(townId).FirstOrDefault(o => o.Slot == slot);
            var template = offer == null ? null : market.TemplateOf(offer);
            if (offer == null || template == null)
            {
                return false;
            }

            args.optionLeaveType = GameMenuOption.LeaveType.Recruit;
            var troop = LoaServices.Troops.GetTroop(template.TroopId);
            var failure = market.CanBuy(offer, out var quote);
            MBTextManager.SetTextVariable("LOA_MARKET_OFFER_" + slot, new TextObject("{=loa_market_offer}Hire {BAND}: {MEN} men, tier {TIER} ({PRICE}{GOLD_ICON})")
                .SetTextVariable("BAND", BandTexts.NameOf(template.Id, template.TroopId))
                .SetTextVariable("MEN", template.Size)
                .SetTextVariable("TIER", troop?.Tier ?? 0)
                .SetTextVariable("PRICE", quote?.Total ?? 0));

            var owner = LoaServices.Troops.GetTown(townId)?.OwnerName;
            if (failure != BandFailure.None)
            {
                args.IsEnabled = false;
                args.Tooltip = BandTexts.Failure(failure);
            }
            else if (quote != null)
            {
                args.Tooltip = BandTexts.PriceTooltip(quote, owner);
            }

            return true;
        }

        private static void BuyOffer(int slot)
        {
            var townId = LoaServices.Troops.CurrentTownId;
            if (townId == null)
            {
                Message(BandTexts.Failure(BandFailure.NotInTown));
                return;
            }

            var result = LoaServices.Market.Buy(townId, slot);
            if (result.Ok)
            {
                LoaLog.Info(SystemName, $"Bought band #{result.Band!.Number} ({result.Band.TemplateId}) in {townId} for {result.Gold} gold");
                Message(new TextObject("{=loa_market_bought}{BAND} join your company: {MEN} men for {GOLD}{GOLD_ICON}.")
                    .SetTextVariable("BAND", BandTexts.NameOf(result.Band))
                    .SetTextVariable("MEN", result.Men)
                    .SetTextVariable("GOLD", result.Gold));
            }
            else
            {
                Message(BandTexts.Failure(result.Failure));
            }

            GameMenu.SwitchToMenu(MarketMenuId);
        }

        private static bool RefillCondition(MenuCallbackArgs args)
        {
            if (LoaServices.Troops.CurrentTownId == null)
            {
                return false;
            }

            var service = LoaServices.Bands;
            var cost = service.QuoteRefillAll(out var men);
            if (men <= 0)
            {
                return false;
            }

            args.optionLeaveType = GameMenuOption.LeaveType.Recruit;
            MBTextManager.SetTextVariable("MEN", men);
            MBTextManager.SetTextVariable("COST", cost);

            var lines = new StringBuilder();
            var cheapest = int.MaxValue;
            foreach (var band in service.Ledger.Bands.Where(b => !b.IsFull))
            {
                var quote = service.QuoteRefill(band);
                cheapest = Math.Min(cheapest, quote.Total);
                if (lines.Length > 0)
                {
                    lines.Append("\n\n");
                }

                lines.Append(new TextObject("{=loa_market_refill_band}{BAND}, {MISSING} missing:").SetTextVariable("BAND", BandTexts.NameOf(band)).SetTextVariable("MISSING", band.Missing))
                    .Append('\n').Append(BandTexts.PriceTooltip(quote, null));
            }

            var gold = LoaServices.World.MainHeroId is string hero ? LoaServices.World.GetGold(hero) : 0;
            if (gold < cheapest)
            {
                args.IsEnabled = false;
                args.Tooltip = BandTexts.Failure(BandFailure.NotEnoughGold);
            }
            else
            {
                args.Tooltip = new TextObject("{=loa_market_refill_tooltip}Bands are refilled in order while your gold lasts.\n\n{LINES}").SetTextVariable("LINES", lines.ToString());
            }

            return true;
        }

        private static void RefillAll()
        {
            var results = LoaServices.Bands.RefillAll();
            var men = results.Where(r => r.Ok).Sum(r => r.Men);
            var gold = results.Where(r => r.Ok).Sum(r => r.Gold);
            if (men > 0)
            {
                LoaLog.Info(SystemName, $"Refilled {results.Count(r => r.Ok)} band(s): {men} men for {gold} gold");
                Message(new TextObject("{=loa_market_refilled}{MEN} men join your bands for {GOLD}{GOLD_ICON}.").SetTextVariable("MEN", men).SetTextVariable("GOLD", gold));
            }

            var failed = results.FirstOrDefault(r => !r.Ok && r.Failure != BandFailure.AlreadyFull);
            if (failed != null)
            {
                Message(BandTexts.Failure(failed.Failure));
            }

            GameMenu.SwitchToMenu(MarketMenuId);
        }

        // ---- Tavern mercenaries ----

        private static void CloseTavernMercenaries(CampaignGameStarter starter)
        {
            var menu = starter.GetPresumedGameMenu(BackstreetMenuId);
            var option = menu?.MenuOptions.FirstOrDefault(o => o.IdString == TavernMercenariesOptionId);
            if (option == null)
            {
                LoaLog.Warn(SystemName, $"No {BackstreetMenuId}/{TavernMercenariesOptionId} menu option found; tavern mercenaries stay open from the menu");
                return;
            }

            // Wrap the vanilla condition rather than patch it: hidden while closed, vanilla otherwise.
            var original = option.OnCondition;
            option.OnCondition = args => !GameClans.ClosesTavernMercenaries(Hero.MainHero) && (original == null || original(args));
            LoaLog.Info(SystemName, "Tavern mercenaries close for adventurers while the lockdown and Bands are on");
        }

        private static void AddTavernLine(CampaignGameStarter starter)
        {
            // Priority 110 wins over the vanilla mercenary_recruit_start lines (100) for the tavern mercenary only.
            starter.AddDialogLine("loa_mercenary_closed", "start", "close_window",
                "{=loa_mercenary_closed}Sorry, captain. Free companies hire out by the band these days, not by the head. Try the mercenary market.",
                () => Guard(IsClosedTavernMercenary), null, 110);
        }

        private static bool IsClosedTavernMercenary()
        {
            var settlement = PlayerEncounter.EncounterSettlement;
            if (settlement == null || !settlement.IsTown || Hero.OneToOneConversationHero != null || !GameClans.ClosesTavernMercenaries(Hero.MainHero))
            {
                return false;
            }

            var data = Campaign.Current.GetCampaignBehavior<RecruitmentCampaignBehavior>()?.GetMercenaryData(settlement.Town);
            return data != null && data.Number > 0 && data.TroopType != null && CharacterObject.OneToOneConversationCharacter == data.TroopType;
        }

        // ---- Helpers ----

        private static void Message(TextObject text) => InformationManager.DisplayMessage(new InformationMessage(text.ToString()));

        private static bool Guard(Func<bool> check)
        {
            try
            {
                return check();
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "A market menu or dialogue check failed", ex);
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
                LoaLog.Error(SystemName, "A market menu action failed", ex);
            }
        }
    }
}
