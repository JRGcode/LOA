using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Systems.Bands;
using LOA.UI.Camp;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Extensions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using LOA.UI.Events;
using TaleWorlds.Localization;
using TaleWorlds.ObjectSystem;

namespace LOA.Adapters
{
    internal sealed partial class CampaignHeroes
    {
        private const int BaseApplicantSkill = 20;

        public string? SearchTownId => Hero.MainHero?.IsPrisoner == false && MobileParty.MainParty?.CurrentSettlement?.IsTown == true
            ? MobileParty.MainParty.CurrentSettlement.StringId : null;

        public bool HasCompanionSlot => Clan.PlayerClan is Clan clan && clan.Companions.Count < clan.CompanionLimit;

        public IReadOnlyList<string> UnusedWandererTemplates()
        {
            var used = new HashSet<CharacterObject>(Hero.AllAliveHeroes.Select(hero => hero.Template));
            return MBObjectManager.Instance.GetObjectTypeList<CharacterObject>()
                .Where(template => IsWandererTemplate(template) && !used.Contains(template)).Select(template => template.StringId).ToList();
        }

        public string? CreateProspect(string templateId, string archetypeName, IReadOnlyDictionary<string, int> skills, int age)
        {
            var template = MBObjectManager.Instance.GetObject<CharacterObject>(templateId);
            var town = MobileParty.MainParty?.CurrentSettlement;
            if (template == null || !IsWandererTemplate(template) || town?.IsTown != true || SearchTownId == null)
            {
                return null;
            }

            var minimumAge = Campaign.Current.Models.AgeModel.HeroComesOfAge;
            var hero = HeroCreator.CreateSpecialHero(template, town, null, null, Math.Max(age, minimumAge + 1));
            foreach (var skill in Skills.All)
            {
                hero.HeroDeveloper.SetInitialSkillLevel(skill,
                    skills.TryGetValue(skill.StringId, out var value) ? value : BaseApplicantSkill);
            }

            var firstName = hero.FirstName;
            hero.SetName(new TextObject("{=loa_companion_search_full_name}{FIRST}, {ROLE}")
                .SetTextVariable("FIRST", firstName).SetTextVariable("ROLE", new TextObject(archetypeName)), firstName);
            hero.ChangeState(Hero.CharacterStates.Active);
            EnterSettlementAction.ApplyForCharacterOnly(hero, town);
            return hero.StringId;
        }

        public bool ProspectHere(string heroId) => RecruitableWanderer(heroId) != null;

        public bool PickProspect(IReadOnlyList<string> candidates, Func<string, bool> hire)
        {
            var choices = new List<(string Id, string Text, string? Hint, bool Enabled)>();
            var lineup = new List<(Hero Hero, TextObject Hint)>();
            foreach (var id in candidates)
            {
                var hero = RecruitableWanderer(id);
                var price = WandererHirePrice(id);
                if (hero == null || price == null)
                {
                    continue;
                }

                var skills = Skills.All.Select(skill => (skill, value: hero.GetSkillValue(skill)))
                    .OrderByDescending(entry => entry.value)
                    .Select(entry => new TextObject("{=loa_companion_search_skill}{SKILL} {LEVEL}")
                        .SetTextVariable("SKILL", entry.skill.Name).SetTextVariable("LEVEL", entry.value).ToString());
                var detail = new TextObject("{=loa_companion_search_profile}{SKILLS}\nHiring fee {PRICE} denars")
                    .SetTextVariable("SKILLS", string.Join("\n", skills)).SetTextVariable("PRICE", price.Value);
                var label = new TextObject("{=loa_companion_search_hire_named}Hire {HERO} ({PRICE} denars)")
                    .SetTextVariable("HERO", hero.Name).SetTextVariable("PRICE", price.Value);
                lineup.Add((hero, detail));
                var affordable = Hero.MainHero.Gold >= price.Value;
                var tooltip = affordable ? detail.ToString()
                    : new TextObject("{=loa_companion_search_cannot_pay}You cannot afford the hiring fee.\n{DETAIL}")
                        .SetTextVariable("DETAIL", detail).ToString();
                choices.Add((id, label.ToString(), tooltip, affordable));
            }

            if (lineup.Count == 0)
            {
                return false;
            }

            choices.Add(("later", "{=loa_companion_search_later}Decide later", null, true));
            var page = ChoiceDilemma.Page(LoaServices.NewScriptContext("loa:invite_companions"),
                "{=loa_companion_search_title}Invite companions",
                "{=loa_companion_search_picker}Word of your search has brought these travelers to meet you. Review their skills and hiring fees. Anyone you leave behind remains a wanderer.",
                "LOA/LoaArt/decision/shared/companions", choices, id =>
                {
                    if (id == "later")
                    {
                        return;
                    }

                    CampMenu.Guard(() => CampMenu.Message(hire(id)
                        ? new TextObject("{=loa_companion_search_hired}{HERO} joined your company.")
                            .SetTextVariable("HERO", CampaignContracts.FindHero(id)?.Name ?? new TextObject("{=loa_companion_search_new_member}A companion"))
                        : new TextObject("{=loa_companion_search_hire_failed}This applicant is no longer available to hire here.")));
                }, lineup);
            return EventScreenView.TryOpen(new EventWindowRequest(page.Pending, page.Options, page.Choose, CampScreenView.RefreshOpen));
        }

        private static bool IsWandererTemplate(CharacterObject template) => template.IsTemplate && template.Occupation == Occupation.Wanderer;
    }
}
