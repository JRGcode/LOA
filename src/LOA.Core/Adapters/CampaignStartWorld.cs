using System;
using System.Collections.Generic;
using System.Linq;
using Helpers;
using LOA.Services.Content;
using LOA.Systems.Starts;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Extensions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Localization;
using TaleWorlds.ObjectSystem;

namespace LOA.Adapters
{
    /// <summary>
    /// The player's hero for applying a start (Phase 6). Checked against refs/1.5.7: Hero.cs (Gold, SetBirthDay,
    /// SetName, SetTraitLevel, HeroDeveloper), HeroDeveloper.cs (SetInitialSkillLevel, AddFocus, UnspentFocusPoints,
    /// UnspentAttributePoints), CharacterObject.Find, BasicCharacterObject.FirstBattleEquipment and
    /// FirstCivilianEquipment, and Helpers/EquipmentHelper.AssignHeroEquipmentFromEquipment, which vanilla's
    /// advanced start uses to dress the hero.
    /// A start's companions are made as CampaignContracts.CreateVip and the companion search make heroes:
    /// HeroCreator.CreateSpecialHero(template, bornSettlement, null, null, age) from a wanderer template
    /// (CharacterObject.IsTemplate and Occupation.Wanderer), whose born settlement sets their culture
    /// (HeroCreator.InitializeHeroFromSettings), then Hero.SetNewOccupation, Hero.ChangeState, AddCompanionAction.Apply
    /// and AddHeroToPartyAction.Apply. A face key is read with BodyProperties.FromString into Hero.StaticBodyProperties.
    /// </summary>
    internal sealed class CampaignStartWorld : IStartWorld
    {
        private readonly bool _keepName;

        /// <param name="keepName">True when character creation named the hero (the review stage may have changed the
        /// start's name), so the start doesn't name it again.</param>
        public CampaignStartWorld(bool keepName)
        {
            _keepName = keepName;
        }

        private static Hero Hero => Hero.MainHero;

        public void SetGold(int gold) => Hero.Gold = gold;

        public bool SetSkill(string skillId, int value)
        {
            var skill = Skill(skillId);
            if (skill == null)
            {
                return false;
            }

            Hero.HeroDeveloper.SetInitialSkillLevel(skill, value);
            return true;
        }

        public bool AddFocus(string skillId, int amount)
        {
            var skill = Skill(skillId);
            if (skill == null)
            {
                return false;
            }

            Hero.HeroDeveloper.AddFocus(skill, amount, checkUnspentFocusPoints: false);
            return true;
        }

        public bool SetTrait(string traitId, int value)
        {
            var trait = CampaignHeroes.Trait(traitId);
            if (trait == null)
            {
                return false;
            }

            Hero.SetTraitLevel(trait, value);
            return true;
        }

        public void AddUnspentPoints(int focus, int attributes)
        {
            Hero.HeroDeveloper.UnspentFocusPoints += focus;
            Hero.HeroDeveloper.UnspentAttributePoints += attributes;
        }

        public void SetAge(int age) => Hero.SetBirthDay(CampaignTime.YearsFromNow(-age));

        public void SetFirstName(string name)
        {
            if (_keepName)
            {
                return;
            }

            var text = new TextObject(name);
            Hero.SetName(text, text);
        }

        public bool CopyEquipment(string troopId)
        {
            var troop = CharacterObject.Find(troopId);
            if (troop == null)
            {
                return false;
            }

            var battle = troop.FirstBattleEquipment;
            if (battle != null)
            {
                EquipmentHelper.AssignHeroEquipmentFromEquipment(Hero, battle.Clone());
            }

            var civilian = troop.FirstCivilianEquipment;
            if (civilian != null)
            {
                EquipmentHelper.AssignHeroEquipmentFromEquipment(Hero, civilian.Clone());
            }

            return battle != null || civilian != null;
        }

        public string? AddCompanion(StartCompanion companion, string? cultureId, out string? reason)
        {
            reason = null;
            var party = MobileParty.MainParty;
            if (party == null || Clan.PlayerClan == null)
            {
                reason = "the player has no party yet";
                return null;
            }

            var culture = cultureId == null ? null : MBObjectManager.Instance.GetObject<CultureObject>(cultureId);
            var template = WandererTemplate(companion, culture);
            if (template == null)
            {
                reason = companion.Template != null ? $"there is no wanderer \"{companion.Template}\"" : "the game has no wanderer templates";
                return null;
            }

            var town = culture == null ? null : Settlement.All.FirstOrDefault(s => s.IsTown && s.Culture == culture);
            var minimumAge = Campaign.Current.Models.AgeModel.HeroComesOfAge;
            var hero = HeroCreator.CreateSpecialHero(template, town, null, null, companion.Age is int age ? Math.Max(age, minimumAge + 1) : -1);
            if (culture != null)
            {
                hero.Culture = culture;
            }

            if (companion.Female is bool female)
            {
                hero.IsFemale = female;
            }

            if (companion.Face != null)
            {
                if (BodyProperties.FromString(companion.Face, out var face))
                {
                    hero.StaticBodyProperties = face.StaticProperties;
                }
                else
                {
                    LOA.Services.LoaLog.Warn("Starts", $"Companion {companion.Scope}: its face key can't be read; the template's face is kept");
                }
            }

            var name = new TextObject(companion.Name);
            hero.SetName(name, name);
            foreach (var skill in companion.Skills)
            {
                if (Skill(skill.Id) is SkillObject skillObject)
                {
                    hero.HeroDeveloper.SetInitialSkillLevel(skillObject, skill.Value);
                    if (skill.Focus > 0)
                    {
                        hero.HeroDeveloper.AddFocus(skillObject, skill.Focus, checkUnspentFocusPoints: false);
                    }
                }
            }

            foreach (var trait in companion.Traits)
            {
                if (CampaignHeroes.Trait(trait.Id) is TraitObject traitObject)
                {
                    hero.SetTraitLevel(traitObject, trait.Value);
                }
            }

            if (companion.Equipment != null && CharacterObject.Find(companion.Equipment) is CharacterObject troop)
            {
                if (troop.FirstBattleEquipment != null)
                {
                    EquipmentHelper.AssignHeroEquipmentFromEquipment(hero, troop.FirstBattleEquipment.Clone());
                }

                if (troop.FirstCivilianEquipment != null)
                {
                    EquipmentHelper.AssignHeroEquipmentFromEquipment(hero, troop.FirstCivilianEquipment.Clone());
                }
            }

            hero.SetNewOccupation(Occupation.Wanderer);
            hero.ChangeState(Hero.CharacterStates.Active);
            AddCompanionAction.Apply(Clan.PlayerClan, hero);
            AddHeroToPartyAction.Apply(hero, party, showNotification: false);
            return hero.StringId;
        }

        /// <summary>
        /// The named wanderer template, or one of the culture and sex, else one of the culture, else any wanderer.
        /// An unused template is preferred, so the start doesn't copy a wanderer already in the world.
        /// </summary>
        private static CharacterObject? WandererTemplate(StartCompanion companion, CultureObject? culture)
        {
            if (companion.Template != null)
            {
                var named = MBObjectManager.Instance.GetObject<CharacterObject>(companion.Template);
                return named != null && named.IsTemplate && named.Occupation == Occupation.Wanderer ? named : null;
            }

            var used = new HashSet<CharacterObject>(Hero.AllAliveHeroes.Select(h => h.Template).Where(t => t != null));
            var all = MBObjectManager.Instance.GetObjectTypeList<CharacterObject>()
                .Where(c => c.IsTemplate && c.Occupation == Occupation.Wanderer)
                .OrderBy(c => used.Contains(c)).ThenBy(c => c.StringId, StringComparer.Ordinal).ToList();
            return all.FirstOrDefault(c => c.Culture == culture && (companion.Female == null || c.IsFemale == companion.Female))
                ?? all.FirstOrDefault(c => c.Culture == culture)
                ?? all.FirstOrDefault();
        }

        private static SkillObject? Skill(string skillId) => Skills.All.FirstOrDefault(s => s.StringId == skillId);
    }
}
