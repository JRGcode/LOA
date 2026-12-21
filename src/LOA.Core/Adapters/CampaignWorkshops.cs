using System.Linq;
using LOA.Systems.Events;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Settlements.Workshops;

namespace LOA.Adapters
{
    /// <summary>
    /// Town.Workshops, WorkshopModel.GetCostForPlayer and ChangeOwnerOfWorkshopAction from refs/1.5.7. The game's own
    /// ApplyByPlayerBuying charges full price, so this hands the workshop over free and then takes the agreed gold.
    /// </summary>
    internal static class CampaignWorkshops
    {
        public static WorkshopOffer? Offer(string townId)
        {
            var workshop = Find(townId);
            if (workshop == null || Campaign.Current == null || Hero.MainHero == null || Clan.PlayerClan == null)
            {
                return null;
            }

            var model = Campaign.Current.Models.WorkshopModel;
            return new WorkshopOffer(workshop.WorkshopType.Name.ToString(), model.GetCostForPlayer(workshop),
                Hero.MainHero.OwnedWorkshops.Count < model.GetMaxWorkshopCountForClanTier(Clan.PlayerClan.Tier));
        }

        public static bool Buy(string townId, int price)
        {
            var workshop = Find(townId);
            var player = Hero.MainHero;
            if (workshop == null || player == null || player.Gold < price)
            {
                return false;
            }

            var seller = workshop.Owner;
#if GAME_1_4
            ChangeOwnerOfWorkshopAction.ApplyByBankruptcy(workshop, player, workshop.WorkshopType, Campaign.Current.Models.WorkshopModel.InitialCapital);
#else
            ChangeOwnerOfWorkshopAction.ApplyByFree(workshop, player);
#endif
            GiveGoldAction.ApplyBetweenCharacters(player, seller, price);
            return true;
        }

        // The first real workshop the player doesn't own. The artisans' shop is hidden and never sold.
        private static Workshop? Find(string townId) => Settlement.Find(townId)?.Town?.Workshops?
            .FirstOrDefault(w => w.WorkshopType != null && !w.WorkshopType.IsHidden && w.Owner != Hero.MainHero);
    }
}
