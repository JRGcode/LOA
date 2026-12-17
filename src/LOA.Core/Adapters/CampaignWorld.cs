using System;
using System.Linq;
using LOA.Services.Scripting;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Extensions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;

namespace LOA.Adapters
{
    /// <summary>
    /// The game behind conditions and effects. Checked against refs/1.5.7:
    /// Hero.cs (MainHero, Find, Gold, Clan, Culture, GetSkillValue, HeroDeveloper), Extensions/Skills.cs (Skills.All),
    /// HeroDeveloper.cs (AddSkillXp with isAffectedByFocusFactor false for direct training awards),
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

        // Clan.Tier (refs/1.5.7 Clan.cs): the player clan's tier, 0 before a campaign.
        public static int PlayerClanTier() => Campaign.Current == null ? 0 : Hero.MainHero?.Clan?.Tier ?? 0;

        // HeroHelper.GetClosestSettlement (refs/1.5.7 Helpers/HeroHelper.cs) checks the current settlement and the
        // party's map position, as CampaignArtifacts.LocalCultureId does.
        public static string? LocalCulture() => Campaign.Current == null || Hero.MainHero == null
            ? null
            : Helpers.HeroHelper.GetClosestSettlement(Hero.MainHero)?.Culture?.StringId;

        // Hero.Spouse and Clan.Tier (refs/1.5.7) are the campaign's current marriage and progression.
        public static string? MarriageRecruitmentCulture()
        {
            var hero = Campaign.Current == null ? null : Hero.MainHero;
            return hero?.Clan?.Tier >= 3 && hero.Spouse is { IsAlive: true } spouse ? spouse.Culture?.StringId : null;
        }

        public bool TryGetSkill(string heroId, string skillId, out int value)
        {
            var hero = Find(heroId);
            var skill = FindSkill(skillId);
            if (hero == null || skill == null)
            {
                value = 0;
                return false;
            }

            value = hero.GetSkillValue(skill);
            return true;
        }

        public bool TryAddSkillXp(string heroId, string skillId, int amount)
        {
            var hero = Find(heroId);
            var skill = FindSkill(skillId);
            if (hero?.IsAlive != true || skill == null || amount <= 0)
            {
                return false;
            }

            hero.HeroDeveloper.AddSkillXp(skill, amount, isAffectedByFocusFactor: false);
            return true;
        }

        public bool TryAddFocusPoints(string heroId, int points)
        {
            // HeroDeveloper.UnspentFocusPoints has a public setter (refs/1.5.7 HeroDeveloper.cs), as CampaignRewards uses.
            var hero = Find(heroId);
            if (hero?.IsAlive != true || hero.HeroDeveloper == null || points <= 0)
            {
                return false;
            }

            hero.HeroDeveloper.UnspentFocusPoints += points;
            return true;
        }

        // Hero.GetAttributeValue, HeroDeveloper.AddAttribute/AddFocus/GetFocus and CharacterDevelopmentModel's
        // MaxAttribute (10) and MaxFocusPerSkill (5) in refs/1.5.7.
        public bool TryAddAttributePoints(string heroId, int points)
        {
            var hero = Find(heroId);
            if (hero?.IsAlive != true || hero.HeroDeveloper == null || points <= 0)
            {
                return false;
            }

            hero.HeroDeveloper.UnspentAttributePoints += points;
            return true;
        }

        public bool TryGetAttribute(string heroId, string attributeId, out int value)
        {
            var hero = Find(heroId);
            var attribute = FindAttribute(attributeId);
            if (hero == null || attribute == null)
            {
                value = 0;
                return false;
            }

            value = hero.GetAttributeValue(attribute);
            return true;
        }

        public bool TryAddAttribute(string heroId, string attributeId, int amount)
        {
            var hero = Find(heroId);
            var attribute = FindAttribute(attributeId);
            if (hero?.IsAlive != true || hero.HeroDeveloper == null || attribute == null || amount <= 0)
            {
                return false;
            }

            var room = Campaign.Current.Models.CharacterDevelopmentModel.MaxAttribute - hero.GetAttributeValue(attribute);
            if (room <= 0)
            {
                return false;
            }

            hero.HeroDeveloper.AddAttribute(attribute, Math.Min(amount, room), checkUnspentPoints: false);
            return true;
        }

        public bool TryGetFocus(string heroId, string skillId, out int value)
        {
            var hero = Find(heroId);
            var skill = FindSkill(skillId);
            if (hero?.HeroDeveloper == null || skill == null)
            {
                value = 0;
                return false;
            }

            value = hero.HeroDeveloper.GetFocus(skill);
            return true;
        }

        public bool TryAddFocus(string heroId, string skillId, int amount)
        {
            var hero = Find(heroId);
            var skill = FindSkill(skillId);
            if (hero?.IsAlive != true || hero.HeroDeveloper == null || skill == null || amount <= 0)
            {
                return false;
            }

            var room = Campaign.Current.Models.CharacterDevelopmentModel.MaxFocusPerSkill - hero.HeroDeveloper.GetFocus(skill);
            if (room <= 0)
            {
                return false;
            }

            hero.HeroDeveloper.AddFocus(skill, Math.Min(amount, room), checkUnspentFocusPoints: false);
            return true;
        }

        private static CharacterAttribute? FindAttribute(string id) =>
            Attributes.All.FirstOrDefault(a => string.Equals(a.StringId, id, StringComparison.OrdinalIgnoreCase));

        private static SkillObject? FindSkill(string id) =>
            Skills.All.FirstOrDefault(skill => string.Equals(skill.StringId, id, StringComparison.OrdinalIgnoreCase));

        private static Hero? Find(string heroId) => Campaign.Current == null || string.IsNullOrEmpty(heroId) ? null : Hero.Find(heroId);
    }
}
