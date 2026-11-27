using System;
using LOA.Services;
using LOA.Systems.Provisions;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Localization;

namespace LOA.Integration.Models
{
    /// <summary>
    /// Morale tracks provisions instead of food for the adventurer's party. While supplied, one line cancels
    /// vanilla's food-variety penalty (the party carries no food items); at zero, one line matches vanilla's
    /// starvation penalty. Wraps BaseModel.
    /// Checked against refs/1.5.7: ComponentInterfaces/PartyMoraleModel.cs, DefaultPartyMoraleModel
    /// (CalculateFoodVarietyMoraleBonus, starvation -30 while Party.IsStarving), ItemRoster.FoodVariety,
    /// Hero.GetPerkValue, DefaultPerks.Steward.WarriorsDiet.
    /// </summary>
    internal sealed class LoaPartyMoraleModel : PartyMoraleModel
    {
        private const string SuppliedText = "{=loa_provisions_morale_supplied}Provisions";
        private const string StarvingText = "{=loa_provisions_morale_starving}Out of provisions";
        private bool _loggedFailure;

        public override float HighMoraleValue => BaseModel.HighMoraleValue;

        public override int GetDailyStarvationMoralePenalty(PartyBase party) => BaseModel.GetDailyStarvationMoralePenalty(party);

        public override int GetDailyNoWageMoralePenalty(MobileParty party) => BaseModel.GetDailyNoWageMoralePenalty(party);

        public override float GetStandardBaseMorale(PartyBase party) => BaseModel.GetStandardBaseMorale(party);

        public override float GetVictoryMoraleChange(PartyBase party) => BaseModel.GetVictoryMoraleChange(party);

        public override float GetDefeatMoraleChange(PartyBase party) => BaseModel.GetDefeatMoraleChange(party);

        public override ExplainedNumber GetEffectivePartyMorale(MobileParty party, bool includeDescription = false)
        {
            var result = BaseModel.GetEffectivePartyMorale(party, includeDescription);
            try
            {
                // U01: the camp's party_morale modifiers (Guard posts, Captain of the guard), whether or not provisions apply.
                if (party.IsMainParty && LoaServices.IsReady)
                {
                    var camp = LoaServices.Modifiers.Calculate(LOA.Services.Modifiers.StatKeys.PartyMorale);
                    if (!camp.IsEmpty)
                    {
                        LoaExplained.AddTo(ref result, camp);
                    }
                }

                if (!Upkeep.ProvisionsApply(party))
                {
                    return result;
                }

                if (LoaServices.ProvisionStore.IsEmpty)
                {
                    result.Add(ProvisionRules.StarvingMorale, new TextObject(StarvingText));
                }
                else if (!party.Party.IsStarving)
                {
                    var warriorsDiet = party.LeaderHero != null && party.LeaderHero.GetPerkValue(DefaultPerks.Steward.WarriorsDiet);
                    var line = ProvisionRules.SuppliedMoraleFor(party.ItemRoster.FoodVariety, warriorsDiet);
                    if (line != 0f)
                    {
                        result.Add(line, new TextObject(SuppliedText));
                    }
                }
            }
            catch (Exception ex)
            {
                if (!_loggedFailure)
                {
                    _loggedFailure = true;
                    LoaLog.Error("Provisions", "Failed to add provisions to morale", ex);
                }
            }

            return result;
        }
    }
}
