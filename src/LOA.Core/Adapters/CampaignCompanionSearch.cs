using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Systems.Bands;
using LOA.UI.Camp;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Extensions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Core.ImageIdentifiers;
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
            var elements = new List<InquiryElement>();
            foreach (var id in candidates)
            {
                var hero = RecruitableWanderer(id);
                var price = WandererHirePrice(id);
                if (hero == null || price == null)
                {
                    continue;
                }

                var skills = Skills.All.Select(skill => (skill, value: hero.GetSkillValue(skill)))
                    .Where(entry => entry.value > BaseApplicantSkill).OrderByDescending(entry => entry.value)
                    .Select(entry => new TextObject("{=loa_companion_search_skill}{SKILL} {LEVEL}")
                        .SetTextVariable("SKILL", entry.skill.Name).SetTextVariable("LEVEL", entry.value).ToString()).ToList();
                var detail = new TextObject("{=loa_companion_search_profile}{SKILLS}\nHiring fee {PRICE} denars")
                    .SetTextVariable("SKILLS", string.Join("\n", skills)).SetTextVariable("PRICE", price.Value).ToString();
                var name = skills.Count == 0 ? hero.Name.ToString() : new TextObject("{=loa_companion_search_candidate}{HERO} · {SKILL}")
                    .SetTextVariable("HERO", hero.Name).SetTextVariable("SKILL", skills[0]).ToString();
                elements.Add(new InquiryElement(id, name,
                    new CharacterImageIdentifier(CharacterCode.CreateFrom(hero.CharacterObject)), Hero.MainHero.Gold >= price.Value, detail));
            }

            if (elements.Count == 0)
            {
                return false;
            }

            var inquiry = new MultiSelectionInquiryData(new TextObject("{=loa_companion_search_title}Invite companions").ToString(),
                new TextObject("{=loa_companion_search_picker}Inspect the candidates' skills and hiring fees. Any candidates you leave behind remain wanderers.").ToString(),
                elements, true, 1, 1, new TextObject("{=loa_companion_search_hire}Hire").ToString(),
                new TextObject("{=loa_companion_search_later}Decide later").ToString(), choices => CampMenu.Guard(() =>
                {
                    if (choices.FirstOrDefault()?.Identifier is string id)
                    {
                        CampMenu.Message(hire(id)
                            ? new TextObject("{=loa_companion_search_hired}{HERO} joined your company.")
                                .SetTextVariable("HERO", CampaignContracts.FindHero(id)?.Name ?? new TextObject("{=loa_companion_search_new_member}A companion"))
                            : new TextObject("{=loa_companion_search_hire_failed}This applicant is no longer available to hire here."));
                        CampScreenView.RefreshOpen();
                    }
                }), null);
            MBInformationManager.ShowMultiSelectionInquiry(inquiry, pauseGameActiveState: true);
            return true;
        }

        private static bool IsWandererTemplate(CharacterObject template) => template.IsTemplate && template.Occupation == Occupation.Wanderer;
    }
}
