using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Systems.Contracts;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.Core;
using TaleWorlds.Library;
using LOA.Adapters;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Party;

namespace LOA.Systems.Traits
{
    /// <summary>
    /// Trait bonuses in game (C23). Puts the bonuses for the player's trait levels into the modifier service when a
    /// session starts (after ModifierBehavior has restored the saved modifiers, so it is registered after it), when a
    /// trait level changes, and once a day, which also picks up loa.reload and the MCM switch.
    /// Leveled trait XP and contract counters are saved by hero; a hero owns the tracks they have a line for. A save
    /// made before ownership gives the player every track once, so nothing they had is lost. A new game sets the flag
    /// first: Campaign.cs (1.5.7) fires OnNewGameCreated, then OnSessionStart, and only then pushes character
    /// creation, whose picks are granted at OnCharacterCreationIsOver. Checked in refs/1.5.7: CampaignEvents.cs
    /// (OnSessionLaunchedEvent, OnNewGameCreatedEvent, DailyTickEvent, PlayerTraitChangedEvent as
    /// IMbEvent&lt;TraitObject, int&gt;). Nothing here throws into the game.
    /// </summary>
    internal sealed class TraitsBehavior : CampaignBehaviorBase
    {
        public const string SystemName = "Traits";
        private const string SaveKey = "loa_leveled_traits";
        private const string OwnedKey = "loa_leveled_traits_owned";

        private bool _loggedFailure;
        private List<string>? _saved = new List<string>();

        /// <summary>True once traits are owned: a new game, or a save already given its tracks. Missing (false) in older saves.</summary>
        private bool _ownership;
        private ContractState? _contracts;

        public override void RegisterEvents()
        {
            CampaignEvents.OnNewGameCreatedEvent.AddNonSerializedListener(this, OnNewGameCreated);
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, OnDailyTick);
            CampaignEvents.SettlementEntered.AddNonSerializedListener(this, OnSettlementEntered);
            CampaignEvents.PlayerTraitChangedEvent.AddNonSerializedListener(this, OnPlayerTraitChanged);
            CampaignEvents.OnPlayerBattleEndEvent.AddNonSerializedListener(this, OnBattle);
            CampaignEvents.TournamentFinished.AddNonSerializedListener(this, OnTournament);
            CampaignEvents.SiegeCompletedEvent.AddNonSerializedListener(this, OnSiege);
            CampaignEvents.SiegeEngineBuiltEvent.AddNonSerializedListener(this, OnSiegeEngine);
            CampaignEvents.RaidCompletedEvent.AddNonSerializedListener(this, OnRaid);
            CampaignEvents.HourlyTickPartyEvent.AddNonSerializedListener(this, OnPartyHour);
            CampaignEvents.OnPlayerCharacterChangedEvent.AddNonSerializedListener(this, OnPlayerChanged);
        }

        public override void SyncData(IDataStore dataStore)
        {
            try
            {
                if (dataStore.IsSaving)
                {
                    _saved = LoaServices.LeveledTraitState.Save();
                }

                dataStore.SyncData(SaveKey, ref _saved);
                dataStore.SyncData(OwnedKey, ref _ownership);
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to save or load leveled traits", ex);
            }
        }

        /// <summary>
        /// Puts the trait bonuses in when trait bonuses are on, or takes them out when off. Returns the number of
        /// modifiers in effect, or -1 when LOA isn't ready. Also called by the console commands.
        /// </summary>
        public static int Reapply()
        {
            var service = LoaServices.TraitBonusesOrNull;
            if (service == null)
            {
                return -1;
            }

            var leveledCount = LoaServices.LeveledTraitsOrNull?.Apply() ?? 0;
            if (!LoaServices.Settings.TraitBonusesEnabled)
            {
                service.Clear();
                return 0;
            }

            return service.Apply() + leveledCount;
        }

        private void OnNewGameCreated(CampaignGameStarter starter) => _ownership = true;

        private void OnSessionLaunched(CampaignGameStarter starter)
        {
            var skipped = LoaServices.LeveledTraitState.Load(_saved);
            if (skipped > 0)
            {
                LoaLog.Warn(SystemName, $"Skipped {skipped} damaged leveled trait line(s) in the save");
            }

            if (!_ownership)
            {
                var leveled = LoaServices.LeveledTraitsOrNull;
                if (leveled != null)
                {
                    // Before ownership every hero had every track, so the player keeps them all.
                    var granted = leveled.GrantAll();
                    _ownership = true;
                    LoaLog.Info(SystemName, $"Save from before trait ownership: gave the player {granted} leveled trait track(s)");
                }
            }

            if (_contracts != null)
            {
                _contracts.Ended -= OnContractEnded;
            }

            _contracts = LoaServices.ContractState;
            _contracts.Ended += OnContractEnded;
            Refresh();
        }

        private void OnContractEnded(ContractEnd end)
        {
            if (end.Outcome == ContractOutcome.Succeeded && LoaServices.Content?.Contracts.Find(end.Contract.TemplateId) is { } template)
            {
                var service = LoaServices.LeveledTraitsOrNull;
                var criminal = LoaServices.Contracts.IsCriminalWork(end.Contract);
                service?.RecordContract(template.Type, criminal);
                if (!criminal && (template.Type == ContractType.Escort || template.Type == ContractType.Vip))
                {
                    Record("protect_patron", end.Contract.GiverId);
                }

                if (!criminal && template.LongRoutes && end.Contract.DueDay - end.Contract.StartDay >= 18)
                {
                    var route = end.Contract.TownId + ":" + end.Contract.TargetId;
                    if (template.Type == ContractType.Escort && end.Exceptional && end.Contract.StartingStrength >= 20
                        && LoaServices.PlayerParty?.HealthyMen * 10 >= end.Contract.StartingStrength * 9)
                    {
                        Record("timed_march", route);
                    }
                    else if (template.Type == ContractType.Transport)
                    {
                        Record("supply_run", route);
                    }
                }
            }
        }

        private void OnTournament(CharacterObject winner, MBReadOnlyList<CharacterObject> participants, Town town, ItemObject prize)
        {
            if (winner?.HeroObject == Hero.MainHero && town?.Settlement != null)
            {
                Record("tournament_victory", town.Settlement.StringId);
            }
        }

        private void OnBattle(MapEvent battle)
        {
            try
            {
                if (battle == null || !battle.HasWinner || battle.PlayerSide != battle.WinningSide
                    || !CampaignTraitCombat.Commands(battle, battle.PlayerSide))
                {
                    return;
                }

                var side = battle.GetMapEventSide(battle.PlayerSide);
                var enemy = side.OtherSide;
                var strength = enemy.HealthyTroopCountAtMapEventStart;
                if (strength < 25 || strength * 5 < side.HealthyTroopCountAtMapEventStart * 4)
                {
                    return;
                }

                var target = enemy.LeaderParty?.LeaderHero?.StringId ?? enemy.MapFaction?.StringId;
                var terrain = CampaignTraitCombat.Terrain;
                var service = LoaServices.LeveledTraitsOrNull;
                var awardedGroups = new HashSet<bool>();
                var deeds = new List<(string Deed, string Place)>();
                void Deed(string deed, string? place)
                {
                    if (place != null)
                    {
                        deeds.Add((deed, place));
                    }
                }

                if (battle.IsFieldBattle && battle.PlayerSide == BattleSideEnum.Attacker)
                {
                    Deed("attack_victory", target);
                    if (CampaignTraitCombat.IsMixed())
                    {
                        Deed("mixed_army_victory", terrain);
                        Deed("mixed_army_opponent", target);
                    }

                    if (side.MapFaction != null && enemy.MapFaction != null
                        && FactionManager.IsAtWarAgainstFaction(side.MapFaction, enemy.MapFaction))
                    {
                        Deed("wartime_field_victory", target);
                    }
                }
                else if (battle.PlayerSide == BattleSideEnum.Defender)
                {
                    Deed("defend_victory", target);
                    if (strength > side.HealthyTroopCountAtMapEventStart)
                    {
                        Deed("outnumbered_defence", target);
                    }
                }

                var settlement = battle.MapEventSettlement;
                if (terrain == "fording")
                {
                    Deed("contested_ford", target);
                    Deed("crossing_demonstration", target);
                }

                if (settlement != null && battle.PlayerSide == BattleSideEnum.Defender)
                {
                    Deed("settlement_defence", settlement.StringId);
                    if (CampaignTraitCombat.DefendsCulturalSettlement(battle))
                    {
                        Deed("cultural_defence", settlement.StringId);
                    }

                    var roster = MobileParty.MainParty.MemberRoster;
                    var recruits = roster.GetTroopRoster().Where(t => !t.Character.IsHero && t.Character.Tier <= 2).Sum(t => t.Number);
                    if (settlement.IsVillage && recruits >= 20 && recruits * 5 >= roster.TotalManCount * 3)
                    {
                        Deed("levy_defence", settlement.StringId);
                    }
                }

                foreach (var deed in deeds)
                {
                    service?.RecordDeed(deed.Deed, deed.Place, LoaServices.Clock.Now, awardedGroups: awardedGroups);
                }
            }
            catch (Exception ex)
            {
                LogFailure(ex);
            }
        }

        private void OnSiege(Settlement settlement, MobileParty attacker, bool won, MapEvent.BattleTypes type)
        {
            if (won && attacker == MobileParty.MainParty && attacker?.EffectiveEngineer == Hero.MainHero && type == MapEvent.BattleTypes.Siege)
            {
                Record("engineer_siege", settlement?.StringId);
            }
        }

        private void OnRaid(BattleSideEnum winner, RaidEventComponent raid)
        {
            if (winner == BattleSideEnum.Attacker && CampaignTraitCombat.Commands(raid?.MapEvent, winner)
                && raid?.MapEvent.AttackerSide.MapFaction is { } attacker && raid.MapEvent.DefenderSide.MapFaction is { } defender
                && FactionManager.IsAtWarAgainstFaction(attacker, defender))
            {
                Record("wartime_raid", raid?.MapEventSettlement?.StringId);
            }
        }

        private void OnSiegeEngine(SiegeEvent siege, BattleSideEnum side, SiegeEngineType engine)
        {
            if (side == BattleSideEnum.Attacker && siege?.BesiegerCamp?.LeaderParty == MobileParty.MainParty
                && MobileParty.MainParty?.EffectiveEngineer == Hero.MainHero)
            {
                Record("siege_engine", siege?.BesiegedSettlement?.StringId);
            }
        }

        private void OnPartyHour(MobileParty party)
        {
            if (party?.IsMainParty != true || !LoaServices.IsReady || CampaignTraitCombat.Terrain != "fording")
            {
                return;
            }

            var position = party.GetPosition2D;
            var crossing = FormattableString.Invariant($"{Math.Floor(position.X / 14)}:{Math.Floor(position.Y / 14)}");
            Record("ford_crossing", crossing);
            if (LoaServices.ContractState.Active.Any(c => LoaServices.Content?.Contracts.Find(c.TemplateId)?.Type == ContractType.Escort))
            {
                Record("escorted_ford", crossing);
                Record("crossing_demonstration", crossing);
            }
        }

        private void OnSettlementEntered(MobileParty party, Settlement settlement, Hero hero)
        {
            if (LoaServices.IsReady && party?.IsMainParty == true && settlement?.IsTown == true && Hero.MainHero is { } player)
            {
                LoaServices.LeveledTraitState.SetExpedition(player.StringId, 0, 0, 0);
            }
        }

        private void OnDailyTick()
        {
            Refresh();
            try
            {
                var party = MobileParty.MainParty;
                var player = Hero.MainHero;
                if (!LoaServices.IsReady || LoaServices.LeveledTraitsOrNull?.Enabled != true || party == null || player == null)
                {
                    return;
                }

                var state = LoaServices.LeveledTraitState;
                if (!LoaServices.Settings.ProvisionsEnabled || party.CurrentSettlement != null || player.IsPrisoner
                    || party.MemberRoster.TotalManCount < 30 || LoaServices.Provisions.DaysLeft < 0 || LoaServices.ProvisionStore.IsEmpty)
                {
                    state.SetExpedition(player.StringId, 0, 0, 0);
                    return;
                }

                var previous = state.Expedition(player.StringId);
                var position = party.GetPosition2D;
                var x = previous.Days == 0 ? position.X : previous.X;
                var y = previous.Days == 0 ? position.Y : previous.Y;
                var days = Math.Min(6, previous.Days + 1);
                var distanceSquared = (position.X - x) * (position.X - x) + (position.Y - y) * (position.Y - y);
                if (days >= 6 && distanceSquared >= 1600f)
                {
                    Record("provision_expedition", FormattableString.Invariant($"{Math.Floor(x / 30)}:{Math.Floor(y / 30)}"));
                    state.SetExpedition(player.StringId, 0, 0, 0);
                    return;
                }

                state.SetExpedition(player.StringId, days, x, y);
            }
            catch (Exception ex)
            {
                LogFailure(ex);
            }
        }

        internal static void Record(string deed, string? target)
        {
            if (!string.IsNullOrEmpty(target) && LoaServices.IsReady)
            {
                LoaServices.LeveledTraitsOrNull?.RecordDeed(deed, target!, LoaServices.Clock.Now);
            }
        }

        private void OnPlayerChanged(Hero previous, Hero current, MobileParty party, bool partyChanged) => Refresh();
        private void OnPlayerTraitChanged(TraitObject trait, int previousLevel) => Refresh();

        private void Refresh()
        {
            try
            {
                Reapply();
            }
            catch (Exception ex)
            {
                LogFailure(ex);
            }
        }

        private void LogFailure(Exception ex)
        {
            if (!_loggedFailure)
            {
                _loggedFailure = true;
                LoaLog.Error(SystemName, "Failed to update traits", ex);
            }
        }
    }
}
