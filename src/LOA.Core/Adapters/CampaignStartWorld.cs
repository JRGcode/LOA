using System.Linq;
using Helpers;
using LOA.Systems.Starts;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Extensions;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace LOA.Adapters
{
    /// <summary>
    /// The player's hero for applying a start (Phase 6). Checked against refs/1.5.7: Hero.cs (Gold, SetBirthDay,
    /// SetName, SetTraitLevel, HeroDeveloper), HeroDeveloper.cs (SetInitialSkillLevel, AddFocus, UnspentFocusPoints,
    /// UnspentAttributePoints), CharacterObject.Find, BasicCharacterObject.FirstBattleEquipment and
    /// FirstCivilianEquipment, and Helpers/EquipmentHelper.AssignHeroEquipmentFromEquipment, which vanilla's
    /// advanced start uses to dress the hero.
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

        private static SkillObject? Skill(string skillId) => Skills.All.FirstOrDefault(s => s.StringId == skillId);
    }
}
