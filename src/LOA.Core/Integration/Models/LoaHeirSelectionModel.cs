using System;
using LOA.Services;
using LOA.Systems.Succession;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;

namespace LOA.Integration.Models
{
    /// <summary>
    /// Batch 6: the heir the player named heads the game's heir choice when the player dies, and is chosen there by
    /// default. The game's pop-up lists heirs by these points, highest first, and selects the first
    /// (HeirSelectionPopupVM in refs/1.5.7); Clan.GetHeirApparents asks this model for each family member. Only the
    /// player's death is touched; other clans keep the points the model before LOA gives. This orders a list, it is not
    /// a bonus, so nothing goes through the modifier service. Wraps BaseModel.
    /// </summary>
    internal sealed class LoaHeirSelectionModel : HeirSelectionCalculationModel
    {
        /// <summary>Far above anything vanilla gives (age, gender, skill and relation points), so the named heir is first.</summary>
        public const int NamedHeirPoints = 100000;

        private bool _loggedFailure;

        public override int HighestSkillPoint => BaseModel.HighestSkillPoint;

        public override int CalculateHeirSelectionPoint(Hero candidateHeir, Hero deadHero, ref Hero maxSkillHero)
        {
            var points = BaseModel.CalculateHeirSelectionPoint(candidateHeir, deadHero, ref maxSkillHero);
            try
            {
                if (candidateHeir != null && deadHero != null && deadHero == Hero.MainHero
                    && LoaServices.SuccessionOrNull?.IsNamedHeir(candidateHeir.StringId) == true)
                {
                    points += NamedHeirPoints;
                }
            }
            catch (Exception ex)
            {
                if (!_loggedFailure)
                {
                    _loggedFailure = true;
                    LoaLog.Error(SuccessionService.SystemName, "Failed to put the named heir first; the game's order applies", ex);
                }
            }

            return points;
        }
    }
}
