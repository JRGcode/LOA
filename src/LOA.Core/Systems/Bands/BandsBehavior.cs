using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Adapters;
using LOA.Integration;
using LOA.Integration.Content;
using LOA.Services;
using LOA.State;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace LOA.Systems.Bands
{
    /// <summary>
    /// The Bands system in game (C01, C03): saves the ledger and the player's band unlocks, adds the camp menu
    /// (CampMenu), and closes tavern mercenaries for adventurers. Follows refs/1.5.7
    /// CampaignBehaviors/RecruitmentCampaignBehavior.cs (town_backstreet/recruit_mercenaries, the
    /// mercenary_recruit_start lines, GetMercenaryData). Keys and ids are in State/SaveIds.md. The C02 market's
    /// loa_market_offers key is no longer synced; SavedMarketOffer stays registered so C02 saves still load.
    /// Nothing here throws into the game: every callback is guarded.
    /// </summary>
    internal sealed class BandsBehavior : CampaignBehaviorBase
    {
        private const string SystemName = "Bands";
        private const string BandsKey = "loa_bands";
        private const string UnlocksKey = "loa_unlocked_bands";
        private const string FounderKey = "loa_bands_founder";

        private const string BackstreetMenuId = "town_backstreet";
        private const string TavernMercenariesOptionId = "recruit_mercenaries";

        private List<SavedBand>? _savedBands;
        private List<string>? _savedUnlocks;
        private int _savedFounder;

        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
            CampaignEvents.OnAfterSessionLaunchedEvent.AddNonSerializedListener(this, OnAfterSessionLaunched);
#if GAME_1_4
            CampaignEvents.OnCharacterCreationIsOverEvent.AddNonSerializedListener(this, () => OnCharacterCreationIsOver(0));
#else
            CampaignEvents.OnCharacterCreationIsOverEvent.AddNonSerializedListener(this, OnCharacterCreationIsOver);
#endif
            CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, OnHourlyTick);
            CampaignEvents.OnPlayerBattleEndEvent.AddNonSerializedListener(this, OnPlayerBattleEnd);
        }

        public override void SyncData(IDataStore dataStore)
        {
            try
            {
                if (dataStore.IsSaving)
                {
                    // Always saved, even with the switch off, so turning Bands back on finds the bands again.
                    _savedBands = LoaServices.BandLedger.Bands.Select(SavedBand.From).ToList();
                    _savedUnlocks = LoaServices.BandUnlocks.ToList();
                    _savedFounder = LoaServices.BandUnlocks.FounderIsFemale is bool female ? (female ? 2 : 1) : 0;
                }

                dataStore.SyncData(BandsKey, ref _savedBands);
                dataStore.SyncData(UnlocksKey, ref _savedUnlocks);
                dataStore.SyncData(FounderKey, ref _savedFounder);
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
                LoaServices.BandLedger.Restore(bands);
                foreach (var reason in skipped)
                {
                    LoaLog.Warn(SystemName, $"Skipped a saved band: {reason}");
                }

                LoaServices.BandUnlocks.Load(_savedUnlocks);
                if (_savedFounder == 1 || _savedFounder == 2)
                {
                    LoaServices.BandUnlocks.RecordFounder(_savedFounder == 2);
                }
                LoaServices.Bands.Reconcile();
                LoaLog.Info(SystemName, $"Loaded {bands.Count} band(s) and {LoaServices.BandUnlocks.Count} band unlock(s)");
                _savedBands = null;
                _savedUnlocks = null;

                CampMenu.Add(starter);
                AddTavernLine(starter);
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to start bands", ex);
            }
        }

        private void OnAfterSessionLaunched(CampaignGameStarter starter)
        {
            // After every behaviour's OnSessionLaunched, so the vanilla backstreet menu and its options exist.
            try
            {
                if (Hero.MainHero != null)
                {
                    LoaServices.BandUnlocks.RecordFounder(Hero.MainHero.IsFemale);
                }

                CloseTavernMercenaries(starter);
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to close tavern mercenaries", ex);
            }

            _clanTierApplied = -1;
            ApplyClanTierCap();
            ApplySwornBonus();
            RefreshPartySize("on load");
        }

        /// <summary>
        /// Every band with men in the line gains a battle when the fight is a real one (BandBond.Counts): that is its bond,
        /// and what a promotion asks for. Fired before the results are committed, so the men who fought are still counted.
        /// </summary>
        private static void OnPlayerBattleEnd(MapEvent mapEvent)
        {
            try
            {
                if (mapEvent == null || !LoaServices.IsReady || !LoaServices.Settings.BandsEnabled || !mapEvent.HasWinner)
                {
                    return;
                }

                var own = mapEvent.GetMapEventSide(mapEvent.PlayerSide).HealthyTroopCountAtMapEventStart;
                var enemySide = mapEvent.PlayerSide == TaleWorlds.Core.BattleSideEnum.Attacker ? TaleWorlds.Core.BattleSideEnum.Defender : TaleWorlds.Core.BattleSideEnum.Attacker;
                var enemy = mapEvent.GetMapEventSide(enemySide).HealthyTroopCountAtMapEventStart;
                var crossed = new List<Band>();
                var gained = LoaServices.Bands.RecordBattle(enemy, own, crossed);
                if (gained > 0)
                {
                    LoaLog.Info(SystemName, $"{gained} band(s) fought a battle against {enemy} men");
                }

                if (crossed.Count > 0)
                {
                    ApplySwornBonus();
                }

                foreach (var band in crossed)
                {
                    InformationManager.DisplayMessage(new InformationMessage(new TaleWorlds.Localization.TextObject("{=loa_band_bond_grew}{BAND} has fought beside you long enough to be called {LEVEL}.")
                        .SetTextVariable("BAND", BandTexts.NameOf(band)).SetTextVariable("LEVEL", BandTexts.BondName(BandBond.LevelOf(band))).ToString(), TaleWorlds.Library.Colors.White));
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to record a band's battle", ex);
            }
        }

        private static void OnHourlyTick()
        {
            ApplyClanTierCap();
            ApplySwornBonus();
            RefreshPartySize("hourly");
        }

        /// <summary>Keeps the sworn bands' hit points in the modifier stack (BandService.ApplySworn). Nothing with Bands off.</summary>
        private static void ApplySwornBonus()
        {
            try
            {
                if (!LoaServices.IsReady)
                {
                    return;
                }

                var name = new TaleWorlds.Localization.TextObject("{=loa_bands_sworn_source}Sworn bands").ToString();
                if (LoaServices.Settings.BandsEnabled)
                {
                    LoaServices.Bands.ApplySworn(name);
                }
                else
                {
                    LoaServices.Modifiers.RemoveSource(BandService.SwornSourceId);
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to apply the sworn bands' hit points", ex);
            }
        }

        private static int _clanTierApplied = -1;

        /// <summary>
        /// The band unit cap the player's clan tier gives (+1 from tier 3, one more each tier after), as a modifier named
        /// for the tier so the unit cap tooltip shows it. Checked at load and every hour; nothing with Bands off.
        /// </summary>
        private static void ApplyClanTierCap()
        {
            try
            {
                if (!LoaServices.IsReady || Clan.PlayerClan == null)
                {
                    return;
                }

                var tier = LoaServices.Settings.BandsEnabled ? Clan.PlayerClan.Tier : 0;
                if (tier == _clanTierApplied && LoaServices.Modifiers.GetActive().Any(m => m.SourceId == BandService.ClanTierSourceId)
                    == (BandService.ClanTierUnitCap(tier) > 0))
                {
                    return;
                }

                _clanTierApplied = tier;
                var name = new TaleWorlds.Localization.TextObject("{=loa_bands_clan_tier_source}Clan tier {TIER}").SetTextVariable("TIER", tier).ToString();
                var bonus = LoaServices.Bands.ApplyClanTier(tier, name);
                LoaLog.Info(SystemName, $"Clan tier {tier}: band unit cap +{bonus}");
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to apply the clan tier's band unit cap", ex);
            }
        }

        /// <summary>
        /// Batch 6: the game caches the party size limit, and a value read while the save loaded is vanilla's, not
        /// LOA's. Left stale, troops desert at the next daily tick though the bands fit. Checked at load and every
        /// hour, so a switch or clan change is picked up too.
        /// </summary>
        private static void RefreshPartySize(string when)
        {
            try
            {
                if (!LoaServices.IsReady || Campaign.Current == null)
                {
                    return;
                }

                if (PartySizeCache.Refresh(TaleWorlds.CampaignSystem.Party.MobileParty.MainParty, out var cached, out var fresh))
                {
                    LoaLog.Info(SystemName, $"Party size limit was stale ({when}): cached {cached}, now {fresh}");
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to refresh the party size limit", ex);
            }
        }

        private static void OnCharacterCreationIsOver(int index)
        {
            if (LoaServices.IsReady && Hero.MainHero != null)
            {
                LoaServices.BandUnlocks.RecordFounder(Hero.MainHero.IsFemale, fromCharacterCreation: true);
            }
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
                "{=loa_mercenary_closed_camp}Sorry, captain. Free companies hire out by the band these days, not by the head. Raise your own bands at your camp.",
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

        private static bool Guard(Func<bool> check)
        {
            try
            {
                return check();
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "A tavern dialogue check failed", ex);
                return false;
            }
        }
    }
}
