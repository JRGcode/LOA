using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Systems.Rewards;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Extensions;

namespace LOA.Adapters
{
    /// <summary>
    /// The player's development for reward picks (C11). Checked in refs/1.5.7:
    /// TaleWorlds.CampaignSystem.CharacterDevelopment/HeroDeveloper.cs (ChangeSkillLevel, which adds the xp
    /// for whole levels; UnspentAttributePoints and UnspentFocusPoints, public setters), Hero.cs (MainHero,
    /// HeroDeveloper) and Extensions/Skills.cs (Skills.All).
    /// </summary>
    internal sealed class CampaignRewards : IRewardWorld
    {
        public IReadOnlyList<string> SkillIds() => Skills.All.Select(s => s.StringId).ToList();

        public bool RaiseSkill(string skillId, int levels)
        {
            var developer = Developer();
            var skill = Skills.All.FirstOrDefault(s => string.Equals(s.StringId, skillId, StringComparison.OrdinalIgnoreCase));
            if (developer == null || skill == null || levels <= 0)
            {
                return false;
            }

            developer.ChangeSkillLevel(skill, levels, true);
            return true;
        }

        public bool AddAttributePoints(int points)
        {
            var developer = Developer();
            if (developer == null || points <= 0)
            {
                return false;
            }

            developer.UnspentAttributePoints += points;
            return true;
        }

        public bool AddFocusPoints(int points)
        {
            var developer = Developer();
            if (developer == null || points <= 0)
            {
                return false;
            }

            developer.UnspentFocusPoints += points;
            return true;
        }

        private static TaleWorlds.CampaignSystem.CharacterDevelopment.HeroDeveloper? Developer() =>
            Campaign.Current == null ? null : Hero.MainHero?.HeroDeveloper;
    }
}
