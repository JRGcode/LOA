using System;
using LOA.Services;
using LOA.Services.Modifiers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;

namespace LOA.Integration.Models
{
    /// <summary>
    /// Adds LOA's hero_skill_xp modifiers (blades and charms) to the skill experience the player hero earns, in every
    /// skill. Wraps whichever model was registered before LOA. The game shows no tooltip for this multiplier, so the
    /// bonus shows on the camp screen's Artifacts tab and in loa.bonuses.
    /// Checked against refs/1.5.7: ComponentInterfaces/GenericXpModel.cs, GameComponents/DefaultGenericXpModel.cs and
    /// HeroDeveloper.AddSkillXp, which multiplies raw experience by GetXpMultiplier before the focus factor, so the
    /// learning limit still holds.
    /// </summary>
    internal sealed class LoaGenericXpModel : GenericXpModel
    {
        private bool _loggedFailure;

        public override float GetXpMultiplier(Hero hero)
        {
            var result = BaseModel.GetXpMultiplier(hero);
            if (hero == null || !LoaServices.IsReady)
            {
                return result;
            }

            try
            {
                var stat = hero == Hero.MainHero ? StatKeys.HeroSkillXp
                    : hero.IsPlayerCompanion ? StatKeys.CompanionSkillXp : null;
                if (stat == null)
                {
                    return result;
                }

                var breakdown = LoaServices.Modifiers.Calculate(stat);
                // Percents only: a multiplier has no sensible flat part. Never below zero.
                return breakdown.IsEmpty ? result : result * Math.Max(0f, 1f + breakdown.PercentTotal);
            }
            catch (Exception ex)
            {
                if (!_loggedFailure)
                {
                    _loggedFailure = true;
                    LoaLog.Error("Artifacts", "Failed to add LOA bonuses to the hero's skill experience", ex);
                }

                return result;
            }
        }
    }
}
