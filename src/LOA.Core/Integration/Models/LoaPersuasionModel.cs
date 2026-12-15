using System;
using LOA.Services;
using LOA.Services.Modifiers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Conversation.Persuasion;
using TaleWorlds.Core;

namespace LOA.Integration.Models
{
    /// <summary>
    /// Adds LOA's persuasion bonuses to the game's persuasion arguments: hero_skill_charm (flat Charm), persuasion_chance
    /// (percent on the chance to win an argument) and persuasion_critical_failure (percent on the chance it goes
    /// critically wrong). Wraps whichever model was registered before LOA, so an overhaul's own persuasion rules still run.
    /// Checked against refs/1.5.7: ComponentInterfaces/PersuasionModel.cs and GameComponents/DefaultPersuasionModel.cs.
    /// The default model makes its success and critical failure chances proportional to GetDefaultSuccessChance, which
    /// reads Hero.MainHero.GetSkillValue (no model can change that). The Charm bonus is therefore applied as the ratio
    /// of that value with and without the bonus, using the same formula, to the success chances the wrapped model
    /// returned. Critical failure only ever goes down, by persuasion_critical_failure.
    /// The game shows no tooltip for persuasion odds beyond the chances themselves, so the bonuses show on the camp
    /// screen's Artifacts tab and in loa.bonuses.
    /// </summary>
    internal sealed class LoaPersuasionModel : PersuasionModel
    {
        private bool _loggedFailure;

        public override int GetSkillXpFromPersuasion(PersuasionDifficulty difficulty, int argumentDifficultyBonusCoefficient) =>
            BaseModel.GetSkillXpFromPersuasion(difficulty, argumentDifficultyBonusCoefficient);

        public override void GetChances(PersuasionOptionArgs optionArgs, out float successChance, out float critSuccessChance, out float critFailChance, out float failChance, float difficultyMultiplier)
        {
            BaseModel.GetChances(optionArgs, out successChance, out critSuccessChance, out critFailChance, out failChance, difficultyMultiplier);
            if (optionArgs == null || !LoaServices.IsReady || Campaign.Current == null || Hero.MainHero == null)
            {
                return;
            }

            try
            {
                var charm = (float)LoaServices.Modifiers.Calculate(StatKeys.HeroSkillCharm).FlatTotal;
                if (charm != 0f && optionArgs.SkillUsed == DefaultSkills.Charm)
                {
                    var ratio = DefaultSuccess(optionArgs, difficultyMultiplier, (int)charm) / Math.Max(0.01f, DefaultSuccess(optionArgs, difficultyMultiplier, 0));
                    successChance = Clamp01(successChance * ratio);
                    critSuccessChance = Clamp01(critSuccessChance * ratio);
                    // Critical failure is left alone here: the default model ties it to the same value, so more Charm
                    // would make it more likely, which is the opposite of what a Charm bonus should do.
                }

                var persuasion = LoaServices.Modifiers.Calculate(StatKeys.PersuasionChance).PercentTotal;
                if (persuasion != 0f)
                {
                    var factor = Math.Max(0f, 1f + persuasion);
                    successChance = Clamp01(successChance * factor);
                    critSuccessChance = Clamp01(critSuccessChance * factor);
                }

                var crit = LoaServices.Modifiers.Calculate(StatKeys.PersuasionCriticalFailure).PercentTotal;
                if (crit != 0f)
                {
                    critFailChance = Clamp01(critFailChance * Math.Max(0f, 1f + crit));
                }

                // Keep the four chances adding to one: whatever is not a success or a critical result is a plain failure.
                failChance = Math.Max(0f, 1f - successChance - critSuccessChance - critFailChance);
            }
            catch (Exception ex)
            {
                if (!_loggedFailure)
                {
                    _loggedFailure = true;
                    LoaLog.Error("Artifacts", "Failed to add LOA bonuses to a persuasion argument", ex);
                }
            }
        }

        public override void GetEffectChances(PersuasionOptionArgs option, out float moveToNextStageChance, out float blockRandomOptionChance, float difficultyMultiplier) =>
            BaseModel.GetEffectChances(option, out moveToNextStageChance, out blockRandomOptionChance, difficultyMultiplier);

        public override PersuasionArgumentStrength GetArgumentStrengthBasedOnTargetTraits(CharacterObject character, Tuple<TraitObject, int>[] traitCorrelation) =>
            BaseModel.GetArgumentStrengthBasedOnTargetTraits(character, traitCorrelation);

        public override float GetDifficulty(PersuasionDifficulty difficulty) => BaseModel.GetDifficulty(difficulty);

        public override float CalculateInitialPersuasionProgress(CharacterObject character, float goalValue, float successValue) =>
            BaseModel.CalculateInitialPersuasionProgress(character, goalValue, successValue);

        public override float CalculatePersuasionGoalValue(CharacterObject oneToOneConversationCharacter, float successValue) =>
            BaseModel.CalculatePersuasionGoalValue(oneToOneConversationCharacter, successValue);

        private static float Clamp01(float value) => Math.Max(0f, Math.Min(1f, value));

        /// <summary>DefaultPersuasionModel.GetDefaultSuccessChance, with extra Charm points added to the skill.</summary>
        private static float DefaultSuccess(PersuasionOptionArgs optionArgs, float difficultyMultiplier, int extraSkill)
        {
            var skillValue = Hero.MainHero.GetSkillValue(optionArgs.SkillUsed) + extraSkill;
            float trait = optionArgs.TraitUsed == null ? 0f
                : optionArgs.TraitEffect == TraitEffect.Positive ? Hero.MainHero.GetTraitLevel(optionArgs.TraitUsed) : -Hero.MainHero.GetTraitLevel(optionArgs.TraitUsed);
            trait = Math.Max(-1f, Math.Min(2f, trait));
            var weight = trait <= 0f ? 0.2f + (trait - -1f) * 0.4f : trait <= 1f ? 0.6f + trait * 0.6f : 1.2f + (trait - 1f) * 0.4f;
            return Math.Max(0.1f, Math.Min(1f, (100f - difficultyMultiplier / (0.01f * (100f + skillValue * weight))) / 100f));
        }
    }
}
