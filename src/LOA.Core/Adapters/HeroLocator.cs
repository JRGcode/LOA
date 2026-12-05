using Helpers;
using LOA.Systems.Chains;
using TaleWorlds.CampaignSystem;

namespace LOA.Adapters
{
    /// <summary>
    /// Batch 4 note 2: where a hero is on the map, for the story tab's daily hint. Uses the game's own lookup,
    /// HeroHelper.GetClosestSettlement (the town, castle or village the hero is in, or the nearest one to their party or
    /// their captor's party), as the encyclopedia's "last seen" line does. Checked against refs/1.5.7: Helpers/HeroHelper.cs
    /// (GetClosestSettlement, GetLastSeenText) and Hero.cs (IsAlive, IsPrisoner, CurrentSettlement).
    /// </summary>
    internal static class HeroLocator
    {
        public static HeroWhereabouts Locate(string heroId)
        {
            var hero = CampaignContracts.FindHero(heroId);
            if (hero == null || !hero.IsAlive || Campaign.Current == null)
            {
                return HeroWhereabouts.Unknown;
            }

            var place = HeroHelper.GetClosestSettlement(hero);
            var name = place?.Name?.ToString() ?? string.Empty;
            if (hero.IsPrisoner)
            {
                return new HeroWhereabouts(WhereaboutsKind.Prisoner, name);
            }

            return new HeroWhereabouts(place != null && hero.CurrentSettlement == place ? WhereaboutsKind.In : WhereaboutsKind.Near, name);
        }
    }
}
