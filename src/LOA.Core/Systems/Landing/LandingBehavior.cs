using System;
using LOA.Services;
using LOA.Services.Scripting;
using LOA.UI.Events;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace LOA.Systems.Landing
{
    /// <summary>
    /// Landing in game (C24). Follows the game's kingdoms and fiefs: a kingdom the player founds through vanilla's
    /// governor makes the clan landed, a town or castle granted to an adventurer vassal does too, one an independent
    /// company takes points it at Found a realm, and a landed clan that loses its last town or castle is offered the
    /// road (the loa:realm_lost event). On load, a clan flagged as an adventurer that already rules or holds land as a
    /// vassal is landed. Founding and abandoning themselves are the found_realm and abandon_realm effects, run by the
    /// realm decisions. Checked in refs/1.5.7: CampaignEvents.cs (KingdomCreatedEvent as IMbEvent&lt;Kingdom&gt;,
    /// OnSettlementOwnerChangedEvent as IMbEvent&lt;Settlement, bool, Hero, Hero, Hero,
    /// ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail&gt;: settlement, openToClaim, new owner, old owner,
    /// capturer, detail) and Settlement.IsFortification. The adventurer flag is saved by AdventurerBehavior, so this has
    /// nothing of its own to save. Nothing here throws into the game.
    /// </summary>
    internal sealed class LandingBehavior : CampaignBehaviorBase
    {
        private const string SystemName = LandingService.SystemName;

        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
            CampaignEvents.KingdomCreatedEvent.AddNonSerializedListener(this, OnKingdomCreated);
            CampaignEvents.OnSettlementOwnerChangedEvent.AddNonSerializedListener(this, OnSettlementOwnerChanged);
        }

        public override void SyncData(IDataStore dataStore)
        {
        }

        /// <summary>The message shown for landing news, coloured as vanilla's good and bad notices.</summary>
        public static void Notify(ScriptLine line)
        {
            try
            {
                var colour = line.IsGood ? Color.FromUint(0xFF8CDBB5) : Color.FromUint(0xFFE07A6A);
                InformationManager.DisplayMessage(new InformationMessage(ScriptLineText.Render(line, null), colour));
            }
            catch (Exception ex)
            {
                LoaLog.Warn(SystemName, $"Could not show {line.Template}: {ex.Message}");
            }
        }

        /// <summary>Offers the realm_lost event as soon as it is safe. False, with a reason, if it can't.</summary>
        public static bool OfferRealmLost(out string reason)
        {
            var events = LoaServices.EventsOrNull;
            if (events == null)
            {
                reason = "events are not set up";
                return false;
            }

            return events.Schedule(LandingService.RealmLostEventId, 0, LoaServices.NewScriptContext(LandingService.RealmLostEventId), out reason);
        }

        private void OnSessionLaunched(CampaignGameStarter starter)
        {
            try
            {
                var landing = LoaServices.LandingOrNull;
                if (landing == null)
                {
                    return;
                }

                landing.SettleOnLoad();
                LoaLog.Info(SystemName, $"Landing {(landing.Enabled ? "on" : "off")}: the player's clan is {(landing.IsAdventurer ? "an adventurer company" : "landed")}, "
                    + $"{landing.Realm.Standing.ToString().ToLowerInvariant()}, {landing.Realm.FiefCount} fief(s)");
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to start landing", ex);
            }
        }

        private void OnKingdomCreated(Kingdom kingdom)
        {
            try
            {
                if (kingdom == null || Clan.PlayerClan == null)
                {
                    return;
                }

                LoaServices.LandingOrNull?.OnKingdomCreated(kingdom.RulingClan == Clan.PlayerClan, kingdom.Name?.ToString() ?? kingdom.StringId);
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to follow a new kingdom", ex);
            }
        }

        private void OnSettlementOwnerChanged(Settlement settlement, bool openToClaim, Hero newOwner, Hero oldOwner, Hero capturer,
            ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail detail)
        {
            try
            {
                var player = Clan.PlayerClan;
                if (settlement == null || !settlement.IsFortification || player == null)
                {
                    return;
                }

                var landing = LoaServices.LandingOrNull;
                if (landing == null)
                {
                    return;
                }

                if (newOwner?.Clan == player && oldOwner?.Clan != player)
                {
                    landing.OnFiefGained(GainOf(detail), settlement.Name?.ToString() ?? settlement.StringId);
                }
                else if (oldOwner?.Clan == player && newOwner?.Clan != player && landing.OnFiefLost() == LandingReaction.RealmLost)
                {
                    if (!OfferRealmLost(out var why))
                    {
                        LoaLog.Warn(SystemName, $"Could not offer {LandingService.RealmLostEventId}: {why}");
                    }
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to follow a change of fief", ex);
            }
        }

        private static FiefGain GainOf(ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail detail)
        {
            switch (detail)
            {
                case ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.BySiege:
                    return FiefGain.Captured;
                case ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.ByKingDecision:
                case ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.ByGift:
                case ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.ByBarter:
                case ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.Default:
                    return FiefGain.Granted;
                default:
                    return FiefGain.Other;
            }
        }
    }
}
