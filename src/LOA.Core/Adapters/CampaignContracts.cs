using System;
using System.Collections.Generic;
using System.Linq;
using Helpers;
using LOA.Services;
using LOA.Services.Spawning;
using LOA.Systems.Contracts;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.Core;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;
using TaleWorlds.ObjectSystem;

namespace LOA.Adapters
{
    /// <summary>
    /// The campaign behind contracts. Checked against refs/1.5.7: Settlement.cs (Find, IsTown, Notables,
    /// BoundVillages, IsRaided, IsUnderRaid, GatePosition), Village.cs (VillageState), Hero.cs (Find, IsAlive,
    /// GetRelationWithPlayer), Clan.cs (PlayerClan.Renown), ChangeRelationAction.ApplyPlayerRelation and
    /// GiveGoldAction.ApplyBetweenCharacters. C08 adds: Town.AllTowns, Settlement.OwnerClan, Clan.Leader and
    /// Clan.Gold (the leader's gold), Hero.IsLord, IsPrisoner, IsNotable and Power, FactionManager.IsAtWarAgainstFaction,
    /// MBObjectManager.GetObject&lt;ItemObject&gt;, and ItemRoster.GetItemNumber and AddToCounts (as Give10GrainCheat uses).
    /// C10 adds: Hero.AllAliveHeroes, GetCampaignPosition (CampaignVec2.Invalid when unknown), IsClanLeader, IsActive,
    /// IsChild, MapFaction, Clan.IsNoble, IsMinorFaction, IsEliminated, MobileParty.MainParty.Position and
    /// SettlementHelper.FindNearestSettlementToPoint.
    /// Batch 3 adds Hero.IsGangLeader (Occupation.GangLeader), GetTraitLevel and DefaultTraits.Honor and Mercy.
    /// The notes batch after C25 adds: Hideout.All, IsInfested and Settlement; Settlement.IsVisible,
    /// CampaignEventDispatcher.OnHideoutSpotted and VisualTrackerManager.RegisterObject (as HideoutCampaignBehavior and
    /// the bandit hideout issues reveal one); Kingdom.All, IsEliminated, IsAtWarWith and Name; DeclareWarAction.ApplyByQuest;
    /// MakePeaceAction.Apply; and, as FamilyFeudIssueBehavior makes its escorted person, HeroCreator.CreateSpecialHero,
    /// Hero.SetNewOccupation, ChangeState, AddCompanionAction.Apply, AddHeroToPartyAction.Apply, EndCaptivityAction.ApplyByEscape,
    /// RemoveCompanionAction.ApplyAfterQuest and KillCharacterAction.ApplyByRemove.
    /// </summary>
    internal sealed partial class CampaignContracts : IContractWorld, IContractPatronCulture, IContractCultureRoutes, IContractVillageRaids, IContractTournaments
    {
        // TournamentManager.GetTournamentGame in refs/1.5.7 returns the town's running tournament, or null.
        public bool HasTournament(string townId) =>
            FindSettlement(townId)?.Town is { } town && Campaign.Current?.TournamentManager?.GetTournamentGame(town) != null;

        public string? TownCulture(string townId) => FindSettlement(townId)?.Culture?.StringId;

        public string? PlayerSettlementId => MobileParty.MainParty?.CurrentSettlement?.StringId;

        public bool BeginRaid(string villageId, string partyId)
        {
            var settlement = FindSettlement(villageId);
            var raider = MobileParty.All.FirstOrDefault(p => p.StringId == partyId);
            if (raider == null || settlement?.Village == null || settlement.IsRaided)
            {
                return false;
            }

            if (settlement.Party.MapEvent is MapEvent existing)
            {
                return existing.IsRaid && existing.AttackerSide.LeaderParty == raider.Party;
            }

            if (raider.MapEvent != null)
            {
                return false;
            }

            raider.Position = settlement.GatePosition;
            RaidEventComponent.CreateRaidEvent(raider.Party, settlement.Party);
            return true;
        }

        // RaidEventComponent.CreateRaidEvent in refs/1.5.7 puts MilitiaPartyComponent's party on the defending side
        // beside the settlement's own party. Settlement.Militia covers a village with no militia party yet.
        public int VillageDefenders(string villageId)
        {
            var settlement = FindSettlement(villageId);
            if (settlement?.Village == null)
            {
                return 0;
            }

            var militia = settlement.MilitiaPartyComponent?.MobileParty?.MemberRoster.TotalHealthyCount ?? (int)settlement.Militia;
            return militia + settlement.Party.MemberRoster.TotalHealthyCount;
        }

        public void EndRaid(string villageId, string? partyId, bool looted)
        {
            var settlement = FindSettlement(villageId);
            if (settlement?.Village == null)
            {
                return;
            }

            var raider = partyId == null ? null : MobileParty.All.FirstOrDefault(p => p.StringId == partyId);
            if (settlement.Party.MapEvent is MapEvent raid)
            {
                if (!raid.IsRaid || raid.AttackerSide.LeaderParty?.MobileParty?.StringId != partyId)
                {
                    return;
                }

                if (looted)
                {
                    IncreaseSettlementHealthAction.Apply(settlement, -settlement.SettlementHitPoints);
                }

                // During the game's finalization callback it still owns the map event and will set the village state itself.
                if (!raid.IsFinalized && !raid.IsPlayerMapEvent)
                {
                    raid.FinalizeEvent();
                }

                return;
            }

            // Old contracts only set the village state. A failed raid can also end just after a militia battle.
            if (looted && !settlement.IsRaided)
            {
                IncreaseSettlementHealthAction.Apply(settlement, -settlement.SettlementHitPoints);
                ChangeVillageStateAction.ApplyBySettingToLooted(settlement, raider);
            }
            else if (!looted && settlement.Village.VillageState == Village.VillageStates.BeingRaided)
            {
                ChangeVillageStateAction.ApplyBySettingToNormal(settlement);
            }
        }

        public bool IsTown(string settlementId) => FindSettlement(settlementId)?.IsTown == true;

        public IReadOnlyList<string> TownNotables(string townId)
        {
            var town = FindSettlement(townId);
            return town?.Notables == null
                ? Array.Empty<string>()
                : town.Notables.Where(h => h != null && h.IsAlive).Select(h => h.StringId).OrderBy(id => id, StringComparer.Ordinal).ToList();
        }

        public IReadOnlyList<string> TownVillages(string townId)
        {
            var town = FindSettlement(townId);
            return town?.BoundVillages == null
                ? Array.Empty<string>()
                : town.BoundVillages
                    .Where(v => v?.Settlement != null && v.VillageState == Village.VillageStates.Normal && !v.Settlement.IsUnderRaid && !v.Settlement.IsRaided)
                    .Select(v => v.Settlement.StringId)
                    .OrderBy(id => id, StringComparer.Ordinal)
                    .ToList();
        }

        // Settlement.All, IsCastle, IsUnderSiege and MapFaction checked against refs/1.5.7 Settlement.cs.
        public IReadOnlyList<string> TownCastles(string townId)
        {
            var town = FindSettlement(townId);
            return town == null
                ? Array.Empty<string>()
                : Settlement.All.Where(s => s.IsCastle && s.MapFaction == town.MapFaction && !s.IsUnderSiege
                    && !HostileToPlayer(s.StringId))
                    .Select(s => s.StringId).ToList();
        }

        public bool HeroAlive(string heroId) => FindHero(heroId)?.IsAlive == true;

        public int RelationWithPlayer(string heroId)
        {
            var hero = FindHero(heroId);
            return hero == null || Hero.MainHero == null ? 0 : (int)Math.Round(hero.GetRelationWithPlayer());
        }

        public void ChangeRelationWithPlayer(string heroId, int change)
        {
            var hero = FindHero(heroId);
            if (hero != null && hero.IsAlive && change != 0 && Hero.MainHero != null)
            {
                ChangeRelationAction.ApplyPlayerRelation(hero, change, affectRelatives: false, showQuickNotification: true);
            }
        }

        public float PlayerRenown => Campaign.Current == null ? 0f : Clan.PlayerClan?.Renown ?? 0f;

        public int PlayerPartySize => Campaign.Current == null ? 0 : MobileParty.MainParty?.MemberRoster?.TotalManCount ?? 0;

        public void GivePlayerGold(int amount)
        {
            if (amount > 0 && Hero.MainHero != null)
            {
                GiveGoldAction.ApplyBetweenCharacters(null, Hero.MainHero, amount);
            }
        }

        // Checked against refs/1.5.7: Actions/GainRenownAction.Apply(Hero, float, bool doNotNotify).
        public void GivePlayerRenown(int amount)
        {
            if (amount > 0 && Hero.MainHero != null)
            {
                GainRenownAction.Apply(Hero.MainHero, amount);
            }
        }

        public MapPoint? SettlementPosition(string settlementId)
        {
            var settlement = FindSettlement(settlementId);
            return settlement == null ? (MapPoint?)null : ToPoint(settlement.GatePosition);
        }

        public IReadOnlyList<string> AllTowns() =>
            Campaign.Current == null || Town.AllTowns == null
                ? (IReadOnlyList<string>)Array.Empty<string>()
                : Town.AllTowns.Where(t => t?.Settlement != null).Select(t => t.Settlement.StringId).OrderBy(id => id, StringComparer.Ordinal).ToList();

        public string? TownLord(string townId)
        {
            var settlement = FindSettlement(townId);
            var clan = settlement?.OwnerClan;
            var lord = clan?.Leader;
            if (lord == null || clan!.IsEliminated || !lord.IsAlive || lord.IsPrisoner || lord == Hero.MainHero || clan == Clan.PlayerClan)
            {
                return null;
            }

            var playerFaction = Clan.PlayerClan?.MapFaction;
            if (playerFaction != null && settlement!.MapFaction != null && FactionManager.IsAtWarAgainstFaction(playerFaction, settlement.MapFaction))
            {
                return null;
            }

            return lord.StringId;
        }

        // Checked against refs/1.5.7: Clan.AliveLords, Hero.IsChild, Hero.IsPrisoner.
        public IReadOnlyList<string> TownOwnerClanLords(string townId)
        {
            var leader = TownLord(townId);
            var clan = FindSettlement(townId)?.OwnerClan;
            if (leader == null || clan?.AliveLords == null)
            {
                return Array.Empty<string>();
            }

            return clan.AliveLords
                .Where(h => h != null && h.StringId != leader && h != Hero.MainHero && !h.IsChild && !h.IsPrisoner && h.IsLord)
                .Select(h => h.StringId)
                .ToList();
        }

        public IReadOnlyList<string> TownHomeLords(string townId)
        {
            var settlement = FindSettlement(townId);
            if (settlement == null || Campaign.Current == null)
            {
                return Array.Empty<string>();
            }

            var playerFaction = Clan.PlayerClan?.MapFaction;
            return Clan.All
                .Where(c => c != null && !c.IsEliminated && !c.IsBanditFaction && c != Clan.PlayerClan && c != settlement.OwnerClan
                    && c.Kingdom != null && c.HomeSettlement == settlement)
                .Where(c => playerFaction == null || c.MapFaction == null || !FactionManager.IsAtWarAgainstFaction(playerFaction, c.MapFaction))
                .Select(c => c.Leader)
                .Where(h => h != null && h.IsAlive && !h.IsPrisoner && h != Hero.MainHero)
                .Select(h => h.StringId)
                .ToList();
        }

        public string? LordCulture(string heroId) => IsLord(heroId) ? FindHero(heroId)?.Culture?.StringId : null;

        public bool IsLord(string heroId) => FindHero(heroId)?.IsLord == true;

        public float HeroPower(string heroId)
        {
            var hero = FindHero(heroId);
            return hero != null && hero.IsNotable ? Math.Max(0f, hero.Power) : 0f;
        }

        public bool IsCriminal(string heroId)
        {
            var hero = FindHero(heroId);
            return hero != null && hero.IsNotable
                && (hero.IsGangLeader || hero.GetTraitLevel(DefaultTraits.Honor) < 0 || hero.GetTraitLevel(DefaultTraits.Mercy) < 0);
        }

        // Pinned 1.5.7 Settlement.MapFaction and ChangeCrimeRatingAction.Apply use the town's jurisdiction and native crime rules.
        public bool AddCrimeAtTown(string townId, float amount)
        {
            var faction = FindSettlement(townId)?.MapFaction;
            if (faction == null)
            {
                return false;
            }

            ChangeCrimeRatingAction.Apply(faction, amount, showNotification: true);
            return true;
        }

        public int ClanGold(string heroId) => Math.Max(0, FindHero(heroId)?.Clan?.Gold ?? 0);

        public bool ItemExists(string itemId) => FindItem(itemId) != null;

        public int PlayerItemCount(string itemId)
        {
            var item = FindItem(itemId);
            var roster = MobileParty.MainParty?.ItemRoster;
            return item == null || roster == null ? 0 : roster.GetItemNumber(item);
        }

        public bool GivePlayerItems(string itemId, int amount)
        {
            var item = FindItem(itemId);
            var roster = MobileParty.MainParty?.ItemRoster;
            if (item == null || roster == null || amount <= 0)
            {
                return false;
            }

            roster.AddToCounts(item, amount);
            return true;
        }

        public bool TakePlayerItems(string itemId, int amount)
        {
            var item = FindItem(itemId);
            var roster = MobileParty.MainParty?.ItemRoster;
            if (item == null || roster == null || amount <= 0 || roster.GetItemNumber(item) < amount)
            {
                return false;
            }

            roster.AddToCounts(item, -amount);
            return true;
        }

        public MapPoint? PlayerPosition =>
            Campaign.Current == null || MobileParty.MainParty == null ? (MapPoint?)null : ToPoint(MobileParty.MainParty.Position);

        public MapPoint? PartyPosition(string partyId)
        {
            try
            {
                return LoaServices.Parties.PartyPosition(partyId);
            }
            catch (InvalidOperationException)
            {
                return null;
            }
        }

        public MapPoint? HeroPosition(string heroId)
        {
            var hero = FindHero(heroId);
            if (hero == null || !hero.IsAlive)
            {
                return null;
            }

            var position = hero.GetCampaignPosition();
            return position.IsValid() ? ToPoint(position) : (MapPoint?)null;
        }

        public string? NearestSettlement(MapPoint point)
        {
            if (Campaign.Current == null)
            {
                return null;
            }

            var position = new CampaignVec2(new Vec2(point.X, point.Y), true);
            return SettlementHelper.FindNearestSettlementToPoint(in position, s => s.IsTown || s.IsCastle || s.IsVillage)?.StringId;
        }

        public bool HostileToPlayer(string settlementId)
        {
            var settlement = FindSettlement(settlementId);
            var playerFaction = Clan.PlayerClan?.MapFaction;
            return settlement?.MapFaction != null && playerFaction != null && FactionManager.IsAtWarAgainstFaction(playerFaction, settlement.MapFaction);
        }

        public float? LandRouteDistance(string fromTownId, string toTownId)
        {
            var origin = FindSettlement(fromTownId);
            var destination = FindSettlement(toTownId);
            if (origin?.MapFaction == null || destination?.MapFaction == null
                || FactionManager.IsAtWarAgainstFaction(origin.MapFaction, destination.MapFaction))
            {
                return null;
            }

            var distance = Campaign.Current.Models.MapDistanceModel.GetDistance(origin, destination, false, false, MobileParty.NavigationType.Default);
            return distance >= 0f && distance < float.MaxValue ? distance : (float?)null;
        }

        public IReadOnlyList<string> MissiveRecipients()
        {
            if (Campaign.Current == null || Hero.AllAliveHeroes == null)
            {
                return Array.Empty<string>();
            }

            var playerFaction = Clan.PlayerClan?.MapFaction;
            return Hero.AllAliveHeroes
                .Where(h => h != null && h != Hero.MainHero && h.IsLord && h.IsClanLeader && h.IsActive && !h.IsPrisoner && !h.IsChild
                    && h.Clan != null && h.Clan != Clan.PlayerClan && h.Clan.IsNoble && !h.Clan.IsMinorFaction && !h.Clan.IsEliminated
                    && (playerFaction == null || h.MapFaction == null || !FactionManager.IsAtWarAgainstFaction(playerFaction, h.MapFaction)))
                .Select(h => h.StringId)
                .OrderBy(id => id, StringComparer.Ordinal)
                .ToList();
        }

        public IReadOnlyList<string> InfestedHideouts() =>
            Campaign.Current == null || Hideout.All == null
                ? (IReadOnlyList<string>)Array.Empty<string>()
                : Hideout.All.Where(h => h?.Settlement != null && h.IsInfested).Select(h => h.Settlement.StringId)
                    .OrderBy(id => id, StringComparer.Ordinal).ToList();

        public bool HideoutInfested(string hideoutId) => FindSettlement(hideoutId)?.Hideout?.IsInfested == true;

        public void RevealHideout(string hideoutId)
        {
            var settlement = FindSettlement(hideoutId);
            if (settlement?.Hideout == null || MobileParty.MainParty == null)
            {
                return;
            }

            if (!settlement.IsVisible)
            {
                settlement.IsVisible = true;
                CampaignEventDispatcher.Instance.OnHideoutSpotted(MobileParty.MainParty.Party, settlement.Party);
            }

            Campaign.Current.VisualTrackerManager?.RegisterObject(settlement);
        }

        public IReadOnlyList<string> TownEnemies(string townId)
        {
            var faction = FindSettlement(townId)?.MapFaction;
            if (faction == null || Kingdom.All == null)
            {
                return Array.Empty<string>();
            }

            var own = Clan.PlayerClan?.Kingdom;
            return Kingdom.All
                .Where(k => k != null && !k.IsEliminated && k != own && k != faction && k.IsAtWarWith(faction))
                .Select(k => k.StringId)
                .OrderBy(id => id, StringComparer.Ordinal)
                .ToList();
        }

        public bool AtWar(string townId, string factionId)
        {
            var faction = FindSettlement(townId)?.MapFaction;
            var kingdom = FindKingdom(factionId);
            return faction != null && kingdom != null && !kingdom.IsEliminated && kingdom.IsAtWarWith(faction);
        }

        public bool PlayerInKingdom => Campaign.Current != null && Clan.PlayerClan?.Kingdom != null;

        public bool PlayerAtWarWith(string factionId)
        {
            var kingdom = FindKingdom(factionId);
            var player = Clan.PlayerClan?.MapFaction;
            return kingdom != null && player != null && FactionManager.IsAtWarAgainstFaction(player, kingdom);
        }

        public void DeclarePlayerWar(string factionId)
        {
            var kingdom = FindKingdom(factionId);
            if (kingdom != null && Clan.PlayerClan != null && Clan.PlayerClan.Kingdom == null && !Clan.PlayerClan.IsAtWarWith(kingdom))
            {
#if GAME_1_4
                DeclareWarAction.ApplyByDefault(Clan.PlayerClan, kingdom);
#else
                DeclareWarAction.ApplyByQuest(Clan.PlayerClan, kingdom);
#endif
            }
        }

        public void MakePlayerPeace(string factionId)
        {
            var kingdom = FindKingdom(factionId);
            if (kingdom != null && Clan.PlayerClan != null && Clan.PlayerClan.Kingdom == null && Clan.PlayerClan.IsAtWarWith(kingdom))
            {
                MakePeaceAction.Apply(Clan.PlayerClan, kingdom);
            }
        }

        public IReadOnlyList<string> FactionTowns(string townId)
        {
            var settlement = FindSettlement(townId);
            var faction = settlement?.MapFaction;
            if (faction == null || Town.AllTowns == null)
            {
                return Array.Empty<string>();
            }

            var playerFaction = Clan.PlayerClan?.MapFaction;
            return Town.AllTowns
                .Where(t => t?.Settlement != null && t.Settlement != settlement && t.Settlement.MapFaction == faction)
                .Where(t => playerFaction == null || !FactionManager.IsAtWarAgainstFaction(playerFaction, faction))
                .Select(t => t.Settlement.StringId)
                .OrderBy(id => id, StringComparer.Ordinal)
                .ToList();
        }

        public string? CreateVip(string townId)
        {
            var settlement = FindSettlement(townId);
            var culture = settlement?.Culture;
            if (culture == null || MobileParty.MainParty == null || Clan.PlayerClan == null)
            {
                return null;
            }

            var template = MBObjectManager.Instance?.GetObject<CharacterObject>("townsman_" + culture.StringId) ?? culture.Merchant ?? culture.Townsman;
            if (template == null)
            {
                return null;
            }

            var hero = HeroCreator.CreateSpecialHero(template, settlement);
            hero.SetNewOccupation(Occupation.Wanderer);
            hero.ChangeState(Hero.CharacterStates.Active);
            AddCompanionAction.Apply(Clan.PlayerClan, hero);
            AddHeroToPartyAction.Apply(hero, MobileParty.MainParty);
            return hero.StringId;
        }

        public bool VipWithPlayer(string heroId)
        {
            var hero = FindHero(heroId);
            return hero != null && hero.IsAlive && !hero.IsPrisoner && hero.PartyBelongedTo == MobileParty.MainParty;
        }

        public void RemoveVip(string heroId)
        {
            var hero = FindHero(heroId);
            if (hero == null)
            {
                return;
            }

            if (hero.IsPlayerCompanion)
            {
                if (hero.IsPrisoner)
                {
                    EndCaptivityAction.ApplyByEscape(hero, null, showNotification: false);
                }

                RemoveCompanionAction.ApplyAfterQuest(Clan.PlayerClan, hero);
            }

            if (hero.IsAlive)
            {
                hero.Clan = null;
                KillCharacterAction.ApplyByRemove(hero);
            }
        }

        /// <summary>Restores an escorted person's health after a battle, so they can't fall.</summary>
        internal static void HealHero(string heroId)
        {
            var hero = FindHero(heroId);
            if (hero != null && hero.IsAlive)
            {
                hero.HitPoints = hero.MaxHitPoints;
            }
        }

        /// <summary>The kingdom's name, for contract texts. Null if there is no such kingdom.</summary>
        internal static TaleWorlds.Localization.TextObject? FactionName(string? factionId) => factionId == null ? null : FindKingdom(factionId)?.Name;

        internal static Kingdom? FindKingdom(string id) =>
            Campaign.Current == null || string.IsNullOrEmpty(id) || Kingdom.All == null ? null : Kingdom.All.FirstOrDefault(k => k?.StringId == id);

        /// <summary>The item's name, for contract texts. Null if the game has no such item.</summary>
        internal static TaleWorlds.Localization.TextObject? ItemName(string? itemId) => itemId == null ? null : FindItem(itemId)?.Name;

        private static ItemObject? FindItem(string itemId) =>
            Campaign.Current == null || string.IsNullOrEmpty(itemId) || MBObjectManager.Instance == null
                ? null
                : MBObjectManager.Instance.GetObject<ItemObject>(itemId);

        private static MapPoint ToPoint(CampaignVec2 position)
        {
            var vec = position.ToVec2();
            return new MapPoint(vec.x, vec.y);
        }

        /// <summary>The town the player is in, else the nearest town to the player's party (Town.AllTowns), for the console.</summary>
        internal static string? PlayerTownId()
        {
            if (Campaign.Current == null || MobileParty.MainParty == null)
            {
                return null;
            }

            var here = Settlement.CurrentSettlement;
            if (here != null && here.IsTown)
            {
                return here.StringId;
            }

            var position = MobileParty.MainParty.Position;
            return Town.AllTowns?
                .Where(t => t?.Settlement != null)
                .OrderBy(t => t.Settlement.GatePosition.Distance(position))
                .Select(t => t.Settlement.StringId)
                .FirstOrDefault();
        }

        internal static Settlement? FindSettlement(string id) =>
            Campaign.Current == null || string.IsNullOrEmpty(id) ? null : Settlement.Find(id);

        internal static Hero? FindHero(string id) =>
            Campaign.Current == null || string.IsNullOrEmpty(id) ? null : Hero.Find(id);
    }
}
