using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Party;

namespace LOA.Integration.Models
{
    /// <summary>Keeps NPC band troops in the band they were recruited for. PartyUpgraderCampaignBehavior uses this model.</summary>
    internal sealed class LoaNpcBandUpgradeModel : PartyTroopUpgradeModel
    {
        public override bool IsTroopUpgradeable(PartyBase party, CharacterObject character) =>
            !GameClans.UsesNpcBands(GameClans.ClanOf(party)) && BaseModel.IsTroopUpgradeable(party, character);

        public override bool CanPartyUpgradeTroopToTarget(PartyBase party, CharacterObject character, CharacterObject target) =>
            BaseModel.CanPartyUpgradeTroopToTarget(party, character, target);

        public override bool DoesPartyHaveRequiredItemsForUpgrade(PartyBase party, CharacterObject upgradeTarget) =>
            BaseModel.DoesPartyHaveRequiredItemsForUpgrade(party, upgradeTarget);

        public override bool DoesPartyHaveRequiredPerksForUpgrade(PartyBase party, CharacterObject character, CharacterObject upgradeTarget, out PerkObject requiredPerk) =>
            BaseModel.DoesPartyHaveRequiredPerksForUpgrade(party, character, upgradeTarget, out requiredPerk);

        public override ExplainedNumber GetGoldCostForUpgrade(PartyBase party, CharacterObject characterObject, CharacterObject upgradeTarget) =>
            BaseModel.GetGoldCostForUpgrade(party, characterObject, upgradeTarget);

        public override int GetXpCostForUpgrade(PartyBase party, CharacterObject characterObject, CharacterObject upgradeTarget) =>
            BaseModel.GetXpCostForUpgrade(party, characterObject, upgradeTarget);

        public override int GetSkillXpFromUpgradingTroops(PartyBase party, CharacterObject troop, int numberOfTroops) =>
            BaseModel.GetSkillXpFromUpgradingTroops(party, troop, numberOfTroops);

        public override float GetUpgradeChanceForTroopUpgrade(PartyBase party, CharacterObject troop, int upgradeTargetIndex) =>
            BaseModel.GetUpgradeChanceForTroopUpgrade(party, troop, upgradeTargetIndex);
    }
}
