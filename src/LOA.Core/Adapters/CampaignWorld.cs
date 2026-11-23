using System;
using LOA.Services.Scripting;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Extensions;

namespace LOA.Adapters
{
    /// <summary>
    /// The game behind conditions and effects. Checked against refs/1.5.7:
    /// Hero.cs (MainHero, Find, Gold, Clan, Culture, GetSkillValue), Extensions/Skills.cs (Skills.All),
    /// Actions/GiveGoldAction.cs (ApplyBetweenCharacters: a null giver creates gold, a null recipient
    /// destroys it, and the giver's amount is capped at what they have).
    /// </summary>
    internal sealed class CampaignWorld : IGameWorld
    {
        public string? MainHeroId => Campaign.Current == null ? null : Hero.MainHero?.StringId;

        public bool HeroExists(string heroId) => Find(heroId) != null;

        public int GetGold(string heroId) => Find(heroId)?.Gold ?? 0;

        public void ChangeGold(string heroId, int amount)
        {
            var hero = Find(heroId);
            if (hero == null || amount == 0)
            {
                return;
            }

            // GiveGoldAction rather than ChangeHeroGold, so the game shows its gold message and raises its event.
            if (amount > 0)
            {
                GiveGoldAction.ApplyBetweenCharacters(null, hero, amount);
            }
            else
            {
                GiveGoldAction.ApplyBetweenCharacters(hero, null, amount == int.MinValue ? int.MaxValue : -amount);
            }
        }

        public string? GetClanId(string heroId) => Find(heroId)?.Clan?.StringId;

        public string? GetCultureId(string heroId) => Find(heroId)?.Culture?.StringId;

        public bool TryGetSkill(string heroId, string skillId, out int value)
        {
            value = 0;
            var hero = Find(heroId);
            if (hero == null)
            {
                return false;
            }

            foreach (var skill in Skills.All)
            {
                if (string.Equals(skill.StringId, skillId, StringComparison.OrdinalIgnoreCase))
                {
                    value = hero.GetSkillValue(skill);
                    return true;
                }
            }

            return false;
        }

        private static Hero? Find(string heroId) => Campaign.Current == null || string.IsNullOrEmpty(heroId) ? null : Hero.Find(heroId);
    }
}
