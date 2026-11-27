using System;
using LOA.Services;
using LOA.Services.Modifiers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;

namespace LOA.Integration.Models
{
    /// <summary>
    /// U01: adds LOA's ransom_value modifiers (the Ransom cages attachment, the Man-haggler officer) to what the
    /// player gets for prisoners they sell. The game's ransom value is a plain int with no tooltip, so the
    /// sources show on the camp screen and in loa.bonuses instead. Wraps whichever model was registered before LOA.
    /// Checked against refs/1.5.7: ComponentInterfaces/RansomValueCalculationModel.cs and
    /// Actions/SellPrisonersAction.cs and CampaignBehaviors/PlayerTownVisitCampaignBehavior.cs, which pass the
    /// seller's hero (Hero.MainHero when the player sells).
    /// </summary>
    internal sealed class LoaRansomValueModel : RansomValueCalculationModel
    {
        private bool _loggedFailure;

        public override int PrisonerRansomValue(CharacterObject prisoner, Hero? sellerHero = null)
        {
            var value = BaseModel.PrisonerRansomValue(prisoner, sellerHero);
            if (sellerHero == null || sellerHero != Hero.MainHero || value <= 0 || !LoaServices.IsReady)
            {
                return value;
            }

            try
            {
                var breakdown = LoaServices.Modifiers.Calculate(StatKeys.RansomValue);
                return breakdown.IsEmpty ? value : Math.Max(0, (int)Math.Round(breakdown.ApplyTo(value)));
            }
            catch (Exception ex)
            {
                if (!_loggedFailure)
                {
                    _loggedFailure = true;
                    LoaLog.Error("Camp", "Failed to add LOA bonuses to ransom value", ex);
                }

                return value;
            }
        }
    }
}
