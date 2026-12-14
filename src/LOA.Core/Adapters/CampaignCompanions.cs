using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;

namespace LOA.Adapters
{
    /// <summary>A companion checked for and sent away, with RemoveCompanionAction.ApplyByFire (refs/1.5.7).</summary>
    internal static class CampaignCompanions
    {
        public static bool IsCompanion(string heroId)
        {
            var hero = CampaignContracts.FindHero(heroId);
            return hero is { IsAlive: true } && Clan.PlayerClan != null && hero.CompanionOf == Clan.PlayerClan;
        }

        public static bool Dismiss(string heroId)
        {
            if (!IsCompanion(heroId))
            {
                return false;
            }

            RemoveCompanionAction.ApplyByFire(Clan.PlayerClan, CampaignContracts.FindHero(heroId));
            return true;
        }
    }
}
