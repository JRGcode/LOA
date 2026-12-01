using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Systems.Intrigue;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;

namespace LOA.Adapters
{
    /// <summary>
    /// The game as intrigue sees it (C21). Checked against refs/1.5.7: Hero.cs (IsAlive, IsLord, IsNotable, IsChild,
    /// HasMet, Clan, MapFaction, AllAliveHeroes), Clan.cs (Renown with a public setter, PlayerClan),
    /// ChangeCrimeRatingAction.Apply(faction, delta, showNotification) and GainRenownAction.Apply(hero, value,
    /// doNotNotify), which ignores values at or under 0, so a loss sets Clan.Renown directly.
    /// </summary>
    internal sealed class CampaignIntrigue : IIntrigueWorld
    {
        public bool IsAlive(string heroId) => CampaignContracts.FindHero(heroId)?.IsAlive == true;

        public bool IsLord(string heroId) => CampaignContracts.FindHero(heroId) is Hero hero && hero.IsLord && !hero.IsChild;

        public bool IsNotable(string heroId) => CampaignContracts.FindHero(heroId)?.IsNotable == true;

        public IReadOnlyList<string> MetHeroes()
        {
            if (Campaign.Current == null || Hero.MainHero == null)
            {
                return Array.Empty<string>();
            }

            return Hero.AllAliveHeroes
                .Where(h => h != Hero.MainHero && h.HasMet && !h.IsChild && (h.IsLord || h.IsNotable) && h.Clan != Clan.PlayerClan)
                .Select(h => h.StringId)
                .ToList();
        }

        public bool AddCrime(string heroId, float amount, out string reason)
        {
            var faction = CampaignContracts.FindHero(heroId)?.MapFaction;
            if (faction == null)
            {
                reason = "the hero has no faction";
                return false;
            }

            ChangeCrimeRatingAction.Apply(faction, amount, showNotification: true);
            reason = string.Empty;
            return true;
        }

        public bool TryGetCrime(string heroId, out float crime, out string reason)
        {
            var faction = CampaignContracts.FindHero(heroId)?.MapFaction;
            if (faction == null)
            {
                crime = 0;
                reason = "the hero has no faction";
                return false;
            }

            crime = faction.MainHeroCrimeRating;
            reason = string.Empty;
            return true;
        }

        public bool AddRenown(string heroId, float amount, out string reason)
        {
            var hero = CampaignContracts.FindHero(heroId);
            var clan = hero?.Clan;
            if (hero == null || clan == null)
            {
                reason = "the hero has no clan";
                return false;
            }

            if (amount > 0)
            {
                GainRenownAction.Apply(hero, amount);
            }
            else
            {
                clan.Renown = Math.Max(0f, clan.Renown + amount);
            }

            reason = string.Empty;
            return true;
        }
    }
}
