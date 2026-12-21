using System;
using LOA.Adapters;
using LOA.Services;
using LOA.Services.Modifiers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Localization;

namespace LOA.Integration.Models
{
    /// <summary>
    /// Adds LOA's party_speed modifiers to the player party's map speed, one tooltip line per source.
    /// It wraps whichever PartySpeedModel was registered before LOA (BaseModel), so overhauls that also
    /// replace the model keep working.
    /// Checked against refs/1.5.7: ComponentInterfaces/PartySpeedModel.cs, MBGameModel.cs (BaseModel,
    /// Initialize), CampaignGameStarter.AddModel, ExplainedNumber.Add/AddFactor, MobileParty.IsMainParty,
    /// and MobileParty.SpeedExplained, which builds the tooltip through CalculateFinalSpeed.
    /// </summary>
    internal sealed class LoaPartySpeedModel : PartySpeedModel
    {
        private const string CapText = "{=loa_modifier_cap}LOA bonus cap";
        private static readonly Modifier PursuitSpeed = new Modifier(StatKeys.PartySpeed, 0.5f, ModifierKind.Percent,
            "loa:pursuit", "{=loa_speed_pursuit}Pursuing a caravan");
        private bool _loggedFailure;

        public override float BaseSpeed => BaseModel.BaseSpeed;

        public override float MinimumSpeed => BaseModel.MinimumSpeed;

        public override ExplainedNumber CalculateBaseSpeed(MobileParty party, bool includeDescriptions = false, int additionalTroopOnFootCount = 0, int additionalTroopOnHorseCount = 0)
            => BaseModel.CalculateBaseSpeed(party, includeDescriptions, additionalTroopOnFootCount, additionalTroopOnHorseCount);

#if !GAME_1_4
        public override int GetSkeletalCrewCount(MobileParty party) => BaseModel.GetSkeletalCrewCount(party);
#endif

        public override ExplainedNumber CalculateFinalSpeed(MobileParty mobileParty, ExplainedNumber finalSpeed)
        {
            var result = BaseModel.CalculateFinalSpeed(mobileParty, finalSpeed);
            if (mobileParty == null || !LoaServices.IsReady)
            {
                return result;
            }

            try
            {
                if (!mobileParty.IsMainParty)
                {
                    if (LoaServices.TryGetSpawnRegistry(out var registry)
                        && registry.Find(mobileParty.StringId) is { TargetPartyId: not null, Releasing: false })
                    {
                        LoaExplained.AddTo(ref result, ModifierService.CalculateScoped(PursuitSpeed));
                    }

                    return result;
                }

                var breakdown = LoaServices.Modifiers.Calculate(StatKeys.PartySpeed);
                if (CampaignTraitCombat.Terrain == "fording")
                {
                    LoaExplained.AddTo(ref result, LoaServices.Modifiers.Calculate(StatKeys.FordSpeed));
                }

                if (mobileParty.IsCurrentlyAtSea)
                {
                    LoaExplained.AddTo(ref result, LoaServices.Modifiers.Calculate(StatKeys.SeaSpeed));
                }

                if (mobileParty.MemberRoster.TotalManCount >= 20)
                {
                    LoaExplained.AddTo(ref result, LoaServices.Modifiers.Calculate(StatKeys.OrganizedMarchSpeed));
                }

                foreach (var modifier in breakdown.Modifiers)
                {
                    var description = new TextObject(modifier.SourceName);
                    if (modifier.Kind == ModifierKind.Flat)
                    {
                        result.Add(modifier.Value, description);
                    }
                    else
                    {
                        result.AddFactor(modifier.Value, description);
                    }
                }

                if (breakdown.CapReduction > 0f)
                {
                    result.AddFactor(-breakdown.CapReduction, new TextObject(CapText));
                }
            }
            catch (Exception ex)
            {
                // LOA never throws into the game loop. This runs every tick, so log once.
                if (!_loggedFailure)
                {
                    _loggedFailure = true;
                    LoaLog.Error("Modifiers", "Failed to add LOA bonuses to party speed", ex);
                }
            }

            return result;
        }
    }
}
