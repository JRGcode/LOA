using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Localization;

namespace LOA.Adapters
{
    /// <summary>Party changes follow pinned 1.5.7 TeleportHeroAction, TroopRoster, Hero and AddHeroToPartyAction.
    /// LOA owns the return date, so departure uses the roster and traveling state without a vanilla teleport request.</summary>
    internal static class CampaignCommissionHeroes
    {
        public static int DaysInWeek => CampaignTime.DaysInWeek > 0 ? CampaignTime.DaysInWeek : 7;

        public static IEnumerable<(string HeroId, string TownId)> TavernWanderers(IEnumerable<CharacterObject> characters)
        {
            var town = Settlement.CurrentSettlement;
            if (town?.IsTown != true)
            {
                yield break;
            }

            if (CampaignMission.Current?.Location?.StringId != "tavern")
            {
                yield break;
            }

            foreach (var character in characters)
            {
                var hero = character?.HeroObject;
                if (hero != null && hero.CharacterObject == character && WandererTown(hero.StringId) == town.StringId
                    && town.LocationComplex?.GetLocationOfCharacter(hero)?.StringId == "tavern")
                {
                    yield return (hero.StringId, town.StringId);
                }
            }
        }

        public static string? WandererTown(string id)
        {
            var hero = CampaignContracts.FindHero(id);
            return hero is { IsWanderer: true, IsActive: true } && IsIndependentTraveler(hero)
                && hero.CurrentSettlement is { IsTown: true } town
                && HasName(hero)
                ? town.StringId : null;
        }

        private static bool HasName(Hero hero)
        {
            var name = hero.Name?.ToString();
            return !string.IsNullOrWhiteSpace(name) && name != hero.StringId && name != hero.CharacterObject?.StringId;
        }

        private static bool IsIndependentTraveler(Hero? hero) =>
            hero is { IsAlive: true, IsChild: false, IsPrisoner: false, PartyBelongedTo: null, CompanionOf: null }
            && hero.Occupation is Occupation.Wanderer or Occupation.Special
            && hero.Clan != Clan.PlayerClan;

        public static IEnumerable<string> Eligible()
        {
            var player = Hero.MainHero;
            var clan = Clan.PlayerClan;
            var party = MobileParty.MainParty;
            if (player == null || clan == null || party == null)
            {
                return Array.Empty<string>();
            }

            var family = player.Children.Concat(player.Siblings).Concat(new[] { player.Spouse, player.Father, player.Mother });
            return clan.Companions.Concat(family.Where(h => h?.Clan == clan))
                .Where(h => h != null && h != player && h.IsAlive && h.IsActive && !h.IsChild && !h.IsPrisoner && HasName(h) && h.PartyBelongedTo == party
                    && party.MemberRoster.FindIndexOfTroop(h.CharacterObject) >= 0)
                .Select(h => h.StringId).Distinct();
        }

        public static bool TryDepart(string id)
        {
            var party = FreeMainParty();
            var hero = CampaignContracts.FindHero(id);
            if (party == null || hero == null || hero == Hero.MainHero || !hero.IsAlive || !hero.IsActive
                || hero.PartyBelongedTo != party || party.MemberRoster.FindIndexOfTroop(hero.CharacterObject) < 0)
            {
                return false;
            }

            party.MemberRoster.RemoveTroop(hero.CharacterObject);
            hero.ChangeState(Hero.CharacterStates.Traveling);
            return true;
        }

        public static bool TryReturn(string id)
        {
            var party = FreeMainParty();
            var hero = CampaignContracts.FindHero(id);
            if (party == null || hero == null || !hero.IsAlive || hero.IsPrisoner)
            {
                return false;
            }

            if (hero.IsTraveling)
            {
                hero.ChangeState(Hero.CharacterStates.Active);
            }

            if (hero.PartyBelongedTo == null)
            {
                AddHeroToPartyAction.Apply(hero, party, showNotification: false);
            }

            return true;
        }

        public static bool TryDepartWanderer(string id, string townId)
        {
            if (FreeMainParty() == null || WandererTown(id) != townId)
            {
                return false;
            }

            var hero = CampaignContracts.FindHero(id)!;
            LeaveSettlementAction.ApplyForCharacterOnly(hero);
            // CompanionsCampaignBehavior can forcibly remove wandering heroes who have no settlement.
            // The expedition owns this hero until it restores their tavern occupation on return.
            hero.SetNewOccupation(Occupation.Special);
            hero.ChangeState(Hero.CharacterStates.Traveling);
            return true;
        }

        public static bool IsExpeditionTraveler(string id, string? returnTownId) => returnTownId == null
            ? IsStillInClan(id)
            : CampaignContracts.FindHero(id) is Hero hero && (hero.IsPrisoner || IsIndependentTraveler(hero)) && hero.IsAlive;

        public static bool TryReturnWanderer(string id, string townId)
        {
            var hero = CampaignContracts.FindHero(id);
            if (!IsIndependentTraveler(hero))
            {
                return false;
            }

            var town = CampaignContracts.FindSettlement(townId) ?? Settlement.CurrentSettlement;
            if (town?.IsTown != true)
            {
                return false;
            }

            hero!.SetNewOccupation(Occupation.Wanderer);
            hero.ChangeState(Hero.CharacterStates.Active);
            EnterSettlementAction.ApplyForCharacterOnly(hero, town);
            return true;
        }

        public static string TownName(string id) => CampaignContracts.FindSettlement(id)?.Name?.ToString()
            ?? new TextObject("{=loa_commission_unknown_traveler}Unavailable traveler").ToString();

        public static void ReleaseOutsideClan(string id, string? returnTownId)
        {
            var hero = CampaignContracts.FindHero(id);
            if (hero == null || !hero.IsAlive)
            {
                return;
            }

            if (returnTownId != null && hero.Occupation == Occupation.Special)
            {
                hero.SetNewOccupation(Occupation.Wanderer);
            }

            if (hero.IsTraveling && hero.PartyBelongedTo == null)
            {
                MakeHeroFugitiveAction.Apply(hero);
            }
        }

        private static MobileParty? FreeMainParty()
        {
            var party = MobileParty.MainParty;
            return Hero.MainHero?.IsPrisoner == false && party != null && party.IsActive && party.MapEvent == null
                && party.SiegeEvent == null ? party : null;
        }

        public static bool IsStillInClan(string id)
        {
            var hero = CampaignContracts.FindHero(id);
            return hero != null && hero.IsAlive && Clan.PlayerClan != null
                && (hero.Clan == Clan.PlayerClan || hero.CompanionOf == Clan.PlayerClan);
        }

        public static bool IsCaptive(string id) => CampaignContracts.FindHero(id)?.IsPrisoner == true;

        public static string Name(string id) => CampaignContracts.FindHero(id)?.Name?.ToString()
            ?? new TextObject("{=loa_commission_unknown_traveler}Unavailable traveler").ToString();
    }
}
