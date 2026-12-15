using System;
using LOA.Services;
using LOA.Services.Modifiers;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Naval;
using TaleWorlds.CampaignSystem.Party;

namespace LOA.Integration.Models
{
    /// <summary>
    /// Scales the damage the player's ships take by ship_damage_taken (a sailing master's post): the hourly wear of
    /// the open sea and the damage a ram or a blow does to the hull. Other parties' ships are untouched. Wraps
    /// whichever CampaignShipDamageModel was registered before LOA (War Sails', or an overhaul's).
    /// Checked against refs/1.5.7: ComponentInterfaces/CampaignShipDamageModel.cs, NavalDLC.GameComponents/
    /// NavalDLCCampaignShipDamageModel.cs (hourly damage is an int; GetShipDamage reads the owner's skill effects
    /// first), Naval/Ship.cs (Owner).
    /// </summary>
    internal sealed class LoaCampaignShipDamageModel : CampaignShipDamageModel
    {
        private bool _loggedFailure;

        public override int GetHourlyShipDamage(MobileParty owner, Ship ship)
        {
            var damage = BaseModel.GetHourlyShipDamage(owner, ship);
            return damage > 0 && owner == MobileParty.MainParty
                ? (int)Math.Round(Scaled(damage), MidpointRounding.AwayFromZero)
                : damage;
        }

        public override float GetEstimatedSafeSailDuration(MobileParty mobileParty)
        {
            var hours = BaseModel.GetEstimatedSafeSailDuration(mobileParty);
            if (mobileParty != MobileParty.MainParty)
            {
                return hours;
            }

            // The base figure is hull points over hourly damage, so less damage means proportionally more hours.
            var taken = Scaled(1f);
            return taken > 0f ? hours / taken : hours;
        }

        public override float GetShipDamage(Ship ship, Ship rammingShip, float rawDamage)
        {
            var damage = BaseModel.GetShipDamage(ship, rammingShip, rawDamage);
            return ship?.Owner != null && ship.Owner == PartyBase.MainParty ? Scaled(damage) : damage;
        }

        private float Scaled(float damage)
        {
            if (!LoaServices.IsReady)
            {
                return damage;
            }

            try
            {
                return Math.Max(0f, LoaServices.Modifiers.Calculate(StatKeys.ShipDamageTaken).ApplyTo(damage));
            }
            catch (Exception ex)
            {
                if (!_loggedFailure)
                {
                    _loggedFailure = true;
                    LoaLog.Error("Camp", "Failed to add LOA bonuses to ship damage", ex);
                }

                return damage;
            }
        }
    }
}
