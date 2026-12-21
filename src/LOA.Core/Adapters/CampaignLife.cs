using System;
using System.Linq;
using Helpers;
using LOA.Systems.Events;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Naval;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.ObjectSystem;

namespace LOA.Adapters
{
    /// <summary>
    /// Checked against refs/1.5.7: MapWeatherModel, CaravanModel, CaravanHelper, CaravanPartyComponent and the steps of
    /// CaravanConversationsCampaignBehavior, MarriageAction and MarriageModel, and the ship steps of NavalDLCCheats.
    /// </summary>
    internal sealed class CampaignLife : ILifeWorld
    {
        public string? Weather
        {
            get
            {
                if (Campaign.Current == null || MobileParty.MainParty == null)
                {
                    return null;
                }

                switch (Campaign.Current.Models.MapWeatherModel.GetWeatherEventInPosition(MobileParty.MainParty.Position.ToVec2()))
                {
                    case MapWeatherModel.WeatherEvent.Clear: return "clear";
                    case MapWeatherModel.WeatherEvent.LightRain: return "light_rain";
                    case MapWeatherModel.WeatherEvent.HeavyRain: return "heavy_rain";
                    case MapWeatherModel.WeatherEvent.Snowy: return "snow";
                    case MapWeatherModel.WeatherEvent.Blizzard: return "blizzard";
                    case MapWeatherModel.WeatherEvent.Storm: return "storm";
                    default: return null;
                }
            }
        }

        public int? CaravanPrice(string townId)
        {
            var town = Settlement.Find(townId);
            return town?.IsTown == true && Leader() != null
                ? Campaign.Current.Models.CaravanModel.GetCaravanFormingCost(eliteCaravan: false, navalCaravan: town.HasPort)
                : (int?)null;
        }

        public bool FormCaravan(string townId, int price)
        {
            var town = Settlement.Find(townId);
            var leader = Leader();
            if (town == null || leader == null || Hero.MainHero.Gold < price)
            {
                return false;
            }

            var template = CaravanHelper.GetRandomCaravanTemplate(town.Culture, isElite: false, isLand: !town.HasPort)
                ?? CaravanHelper.GetRandomCaravanTemplate(town.Culture, isElite: false, isLand: true);
            if (template == null)
            {
                return false;
            }

            LeaveSettlementAction.ApplyForCharacterOnly(leader);
            CaravanPartyComponent.CreateCaravanParty(Hero.MainHero, town, template, isInitialSpawn: false, leader);
            GiveGoldAction.ApplyForCharacterToSettlement(Hero.MainHero, town, price);
            return true;
        }

        public bool CanCourt => Hero.MainHero != null && Hero.MainHero.Spouse == null && Hero.MainHero.CanMarry();

        // Opposite sexes, as the game's couples are; a companion riding with you, or a noble who is nobody's clan head.
        public string? SuitorKind(string heroId)
        {
            var player = Hero.MainHero;
            var hero = Hero.Find(heroId);
            if (player == null || hero == null || hero == player || !hero.IsAlive || hero.IsPrisoner || hero.Spouse != null
                || hero.IsFemale == player.IsFemale || hero.Age < 18)
            {
                return null;
            }

            if (hero.IsPlayerCompanion)
            {
                return hero.PartyBelongedTo == MobileParty.MainParty ? "companion" : null;
            }

            return hero.IsLord && hero.Clan != null && hero.Clan != Clan.PlayerClan && hero.Clan.Leader != hero
                && !hero.IsMinorFactionHero && Campaign.Current.Models.MarriageModel.IsCoupleSuitableForMarriage(player, hero)
                ? "noble" : null;
        }

        public int BridePrice(string heroId)
        {
            var hero = Hero.Find(heroId);
            return SuitorKind(heroId) == "noble" && hero?.Clan is { } clan
                ? NobleDowry.For(clan.Tier, clan.Kingdom?.RulingClan == clan)
                : 0;
        }

        public bool Marry(string heroId, bool elope)
        {
            var player = Hero.MainHero;
            var hero = Hero.Find(heroId);
            var kind = SuitorKind(heroId);
            if (kind == null || !CanCourt || hero == null || MobileParty.MainParty == null || Clan.PlayerClan == null)
            {
                return false;
            }

            var family = hero.Clan;
            var price = BridePrice(heroId);
            if (player.Gold < price)
            {
                return false;
            }

            if (kind == "companion")
            {
                // A companion becomes family: they stay in the party but stop counting as a hired hand.
                CampaignHeirs.TurnToLord(Clan.PlayerClan, hero);
                hero.SetNewOccupation(Occupation.Lord);
                hero.Clan = Clan.PlayerClan;
            }

            MarriageAction.Apply(player, hero);
            if (player.Spouse != hero)
            {
                return false;
            }

            if (hero.PartyBelongedTo != MobileParty.MainParty)
            {
                // The marriage takes a lady out of any party of her own and leaves her a fugitive.
                hero.ChangeState(Hero.CharacterStates.Active);
                TeleportHeroAction.ApplyImmediateTeleportToParty(hero, MobileParty.MainParty);
            }

            if (kind == "noble" && family?.Leader is { } head)
            {
                if (elope)
                {
                    ChangeRelationAction.ApplyPlayerRelation(head, NobleDowry.ElopementRelation);
                }
                else
                {
                    GiveGoldAction.ApplyBetweenCharacters(player, head, price);
                }
            }

            return true;
        }

        public bool CanReceiveShip(string townId) => WarSails.Active && Settlement.Find(townId) is { IsTown: true, HasPort: true };

        public bool GiveShip(string townId, string hullId)
        {
            var town = Settlement.Find(townId);
            var hull = MBObjectManager.Instance?.GetObject<ShipHull>(hullId);
            if (!CanReceiveShip(townId) || hull == null || MobileParty.MainParty == null)
            {
                return false;
            }

            ChangeShipOwnerAction.ApplyByLooting(PartyBase.MainParty, new Ship(hull));
            if (!MobileParty.MainParty.IsCurrentlyAtSea && !MobileParty.MainParty.Anchor.IsValid)
            {
#if GAME_1_4
                MobileParty.MainParty.Anchor.SetSettlement(town);
#else
                MobileParty.MainParty.Anchor.Settlement = town;
#endif
            }

            return true;
        }

        // The companion best at trade who is free to lead a party, as the game's caravan dialogue filters them.
        private static Hero? Leader() => MobileParty.MainParty?.MemberRoster.GetTroopRoster()
            .Select(element => element.Character.HeroObject)
            .Where(hero => hero != null && hero != Hero.MainHero && hero.Clan == Clan.PlayerClan && hero.GovernorOf == null
                && hero.CanLeadParty())
            .OrderByDescending(hero => hero.GetSkillValue(DefaultSkills.Trade))
            .FirstOrDefault();
    }
}
