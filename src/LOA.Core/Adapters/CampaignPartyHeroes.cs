using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Systems.Camp;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Extensions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace LOA.Adapters
{
    /// <summary>
    /// The game side of IPartyHeroes (U01): the heroes in the player's party who can hold camp officer posts.
    /// Checked against refs/1.5.7: Party/MobileParty.cs (MainParty, MemberRoster), Roster/TroopRoster.cs
    /// (GetTroopRoster), CharacterObject.cs (HeroObject), Hero.cs (Find, IsActive, IsPrisoner, Name,
    /// GetSkillValue, GetTraitLevel, MainHero), Extensions/Skills.cs (All), CharacterDevelopment/TraitObject.cs (All).
    /// </summary>
    internal sealed class CampaignPartyHeroes : IPartyHeroes
    {
        // A story can take a hero out of the world (the sibling who leaves is removed with ApplyByRemove), after
        // which there is no one to name. Officers are checked every tick, so their names are kept from then.
        private readonly Dictionary<string, string> _names = new Dictionary<string, string>(StringComparer.Ordinal);

        public IReadOnlyList<string> HeroIds()
        {
            var roster = Campaign.Current == null ? null : MobileParty.MainParty?.MemberRoster;
            if (roster == null)
            {
                return Array.Empty<string>();
            }

            var ids = new List<string>();
            foreach (var element in roster.GetTroopRoster())
            {
                var hero = element.Character?.HeroObject;
                if (Serves(hero))
                {
                    ids.Add(hero!.StringId);
                }
            }

            return ids;
        }

        public bool IsAvailable(string heroId)
        {
            var hero = Find(heroId);
            Remember(hero);
            return Serves(hero) && hero!.PartyBelongedTo == MobileParty.MainParty;
        }

        public string NameOf(string heroId)
        {
            Remember(Find(heroId));
            return _names.TryGetValue(heroId, out var name) ? name : new TextObject("{=loa_camp_officer_someone}A companion").ToString();
        }

        private void Remember(Hero? hero)
        {
            if (hero?.Name?.ToString() is { Length: > 0 } name)
            {
                _names[hero.StringId] = name;
            }
        }

        public int SkillOf(string heroId, string skillId)
        {
            var hero = Find(heroId);
            var skill = Skill(skillId);
            return hero == null || skill == null ? 0 : hero.GetSkillValue(skill);
        }

        public int TraitOf(string heroId, string traitId)
        {
            var hero = Find(heroId);
            var trait = Trait(traitId);
            return hero == null || trait == null ? 0 : hero.GetTraitLevel(trait);
        }

        public string SkillName(string skillId) => Skill(skillId)?.Name?.ToString() ?? skillId;

        public bool HasSkill(string skillId) => Skill(skillId) != null;

        // refs/1.5.7 Hero.AddSkillXp: applies the focus and attribute learning rate, as vanilla party roles do.
        public bool TrainSkill(string heroId, string skillId, int xp)
        {
            var hero = Find(heroId);
            var skill = Skill(skillId);
            if (hero == null || skill == null)
            {
                return false;
            }

            hero.AddSkillXp(skill, xp);
            return true;
        }

        public string TraitName(string traitId) => Trait(traitId)?.Name?.ToString() ?? traitId;

        public string SourceName(string postName, string heroId) =>
            new TextObject("{=loa_camp_officer_source}{POST}: {HERO}")
                .SetTextVariable("POST", new TextObject(postName).ToString())
                .SetTextVariable("HERO", NameOf(heroId))
                .ToString();

        /// <summary>A hero's character code for a portrait on the camp screen, or null. CharacterCode.CreateFrom in refs/1.5.7 TaleWorlds.Core.</summary>
        public static CharacterCode? CodeOf(string heroId)
        {
            var hero = Find(heroId);
            return hero?.CharacterObject == null ? null : CharacterCode.CreateFrom(hero.CharacterObject);
        }

        /// <summary>
        /// Batch 3: opens a hero's encyclopedia page over whatever screen is on top. False if there is no such hero.
        /// Checked against refs/1.5.7: Hero.EncyclopediaLink and EncyclopediaManager.GoToLink(string), as HeroVM does;
        /// EncyclopediaData puts its layer (order 310) on ScreenManager.TopScreen, above the camp screen's 203.
        /// </summary>
        public static bool OpenEncyclopedia(string heroId)
        {
            var hero = Find(heroId);
            var manager = Campaign.Current?.EncyclopediaManager;
            if (hero == null || manager == null)
            {
                return false;
            }

            manager.GoToLink(hero.EncyclopediaLink);
            return true;
        }

        /// <summary>
        /// The settlement a hero was last known to be at or near, as the encyclopedia's "last seen" line gives it, or
        /// null if the player has never seen them, they are dead or a fugitive. Checked against refs/1.5.7:
        /// Helpers/HeroHelper.cs (GetLastSeenText, GetClosestSettlement), Hero.cs (LastKnownClosestSettlement,
        /// UpdateLastKnownClosestSettlement, IsKnownToPlayer, IsFugitive). Like GetLastSeenText, it refreshes the place
        /// first for a known hero who is active or a prisoner.
        /// </summary>
        public static string? LastKnownPlaceOf(string heroId)
        {
            var hero = Find(heroId);
            if (hero == null || hero.IsDead || hero.IsFugitive || !hero.IsKnownToPlayer)
            {
                return null;
            }

            if (hero.IsActive || hero.IsPrisoner)
            {
                var closest = Helpers.HeroHelper.GetClosestSettlement(hero);
                if (closest != null)
                {
                    hero.UpdateLastKnownClosestSettlement(closest);
                }
            }

            return hero.LastKnownClosestSettlement?.Name?.ToString();
        }

        private static bool Serves(Hero? hero) =>
            hero != null && hero != Hero.MainHero && hero.IsActive && !hero.IsPrisoner;

        private static Hero? Find(string heroId) =>
            Campaign.Current == null || string.IsNullOrEmpty(heroId) ? null : Hero.Find(heroId);

        private static SkillObject? Skill(string skillId) =>
            Campaign.Current == null ? null : Skills.All.FirstOrDefault(s => s.StringId == skillId);

        private static TraitObject? Trait(string traitId) =>
            Campaign.Current == null ? null : TraitObject.All.FirstOrDefault(t => t.StringId == traitId);
    }
}
