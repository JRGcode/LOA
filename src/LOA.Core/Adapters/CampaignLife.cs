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

        public bool MarryCommoner(string townId)
        {
            var town = Settlement.Find(townId);
            var player = Hero.MainHero;
            var culture = town?.Culture;
            if (culture == null || !CanCourt || MobileParty.MainParty == null || Clan.PlayerClan == null)
            {
                return false;
            }

            // The game's couples are a man and a woman.
            var template = (player.IsFemale ? culture.Townsman : culture.Townswoman);
            if (template == null)
            {
                return false;
            }

            var age = MBMath.ClampInt((int)player.Age + MBRandom.RandomInt(-5, 4), 20, 45);
            var spouse = HeroCreator.CreateSpecialHero(template, town, null, null, age);
            spouse.SetNewOccupation(Occupation.Lord);
            spouse.Clan = Clan.PlayerClan;
            spouse.ChangeState(Hero.CharacterStates.Active);
            if (!Campaign.Current.Models.MarriageModel.IsCoupleSuitableForMarriage(player, spouse))
            {
                KillCharacterAction.ApplyByRemove(spouse);
                return false;
            }

            AddHeroToPartyAction.Apply(spouse, MobileParty.MainParty);
            MarriageAction.Apply(player, spouse);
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
                MobileParty.MainParty.Anchor.Settlement = town;
            }

            return true;
        }

        // The companion best at trade who is free to lead a party, as the game's caravan dialogue filters them.
        private static Hero? Leader() => MobileParty.MainParty?.MemberRoster.GetTroopRoster()
            .Select(element => element.Character.HeroObject)
            .Where(hero => hero != null && hero != Hero.MainHero && hero.Clan == Clan.PlayerClan && hero.GovernorOf == null
                && hero != Hero.MainHero.Spouse && hero.CanLeadParty())
            .OrderByDescending(hero => hero.GetSkillValue(DefaultSkills.Trade))
            .FirstOrDefault();
    }
}
