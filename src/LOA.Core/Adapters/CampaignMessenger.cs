using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Conversation;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;

namespace LOA.Adapters
{
    /// <summary>Uses the pinned 1.5.7 native map conversation for a notable, as BettingFraudIssueBehavior does.
    /// Hero supplies the recipient and their settlement. ConversationCharacterData can open the talk without a partner party.</summary>
    internal static class CampaignMessenger
    {
        public static IReadOnlyList<(string Id, string Name, string Settlement)> Recipients()
        {
            if (Campaign.Current == null)
            {
                return Array.Empty<(string, string, string)>();
            }

            return Hero.AllAliveHeroes.Where(Eligible)
                .Select(hero => (Id: hero.StringId, Name: hero.Name.ToString(),
                    Settlement: (hero.CurrentSettlement ?? hero.HomeSettlement)?.Name?.ToString() ?? string.Empty))
                .OrderBy(hero => hero.Name, StringComparer.CurrentCulture).ThenBy(hero => hero.Settlement, StringComparer.CurrentCulture).ToList();
        }

        public static bool OpenConversation(string recipientId)
        {
            if (Campaign.Current == null || Campaign.Current.ConversationManager.IsConversationInProgress
                || !(GameStateManager.Current.ActiveState is MapState))
            {
                return false;
            }

            var recipient = CampaignContracts.FindHero(recipientId);
            var player = Hero.MainHero;
            var party = MobileParty.MainParty;
            if (player == null || !player.IsAlive || player.IsPrisoner
                || party == null || party.MapEvent != null || party.SiegeEvent != null || !Eligible(recipient))
            {
                return false;
            }

            CampaignMapConversation.OpenConversation(
                new ConversationCharacterData(player.CharacterObject, party.Party, noHorse: true, noWeapon: true),
                new ConversationCharacterData(recipient!.CharacterObject, noHorse: true, noWeapon: true, isCivilianEquipmentRequiredForLeader: true));
            return true;
        }

        private static bool Eligible(Hero? hero) => hero != null && hero != Hero.MainHero && hero.IsAlive && hero.IsActive
            && hero.IsNotable && !hero.IsChild && !hero.IsPrisoner;
    }
}
