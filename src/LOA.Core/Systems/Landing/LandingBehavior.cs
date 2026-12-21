using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Adapters;
using LOA.Integration;
using LOA.Services;
using LOA.Services.Scripting;
using LOA.UI.Events;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;
using TaleWorlds.Localization;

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
    /// Batch 4 note 1: swearing fealty lands the clan (OnClanChangedKingdomEvent as IMbEvent&lt;Clan, Kingdom, Kingdom,
    /// ChangeKingdomAction.ChangeKingdomActionDetail, bool&gt;, JoinKingdom or JoinKingdomByDefection). Before the oath,
    /// an adventurer is warned: every vassal oath in LordConversationsCampaignBehavior and
    /// VassalAndMercenaryOfferCampaignBehavior goes through the lord's "lord_give_oath_2" line, so an LOA line at a higher
    /// priority speaks first and the player confirms or backs out to "lord_give_oath_give_up". The lord dialogue's
    /// mercenary lines ("player_is_offering_mercenary", "lord_request_mission_ask") are hidden from an adventurer, and
    /// a landed lord's camp key opens <see cref="LordCampMenu"/>.
    /// </summary>
    internal sealed class LandingBehavior : CampaignBehaviorBase
    {
        private const string SystemName = LandingService.SystemName;

        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
            CampaignEvents.OnAfterSessionLaunchedEvent.AddNonSerializedListener(this, OnAfterSessionLaunched);
            CampaignEvents.OnClanChangedKingdomEvent.AddNonSerializedListener(this, OnClanChangedKingdom);
            CampaignEvents.ConversationEnded.AddNonSerializedListener(this, _ => _oathWarned = false);
            CampaignEvents.KingdomCreatedEvent.AddNonSerializedListener(this, OnKingdomCreated);
            CampaignEvents.OnSettlementOwnerChangedEvent.AddNonSerializedListener(this, OnSettlementOwnerChanged);
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, OnDailyTick);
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

        /// <summary>
        /// The vanilla lord lines that offer mercenary service (batch 4 note 1) or vassalage (batch 7 note 3), hidden from
        /// an adventurer. Checked in refs/1.5.7 LordConversationsCampaignBehavior.AddLordLines: player_is_offering_vassalage
        /// and player_is_offering_vassalage_while_mercenary both lead to lord_ask_enter_service_vassalage.
        /// </summary>
        internal static readonly string[] MercenaryLines =
        {
            "player_is_offering_mercenary", "lord_request_mission_ask", "player_is_offering_vassalage", "player_is_offering_vassalage_while_mercenary",
        };

        /// <summary>
        /// Batch 7 note 3: a ruler sends a qualified adventurer company the loa:vassal_offer dilemma, at
        /// <see cref="VassalOffers.DailyChance"/> a day. With <paramref name="force"/> (the console) the requirements,
        /// the roll and the cooldown are skipped. False, with a reason, when no offer is sent.
        /// </summary>
        public static bool OfferVassalage(bool force, out string reason)
        {
            var landing = LoaServices.LandingOrNull;
            var events = LoaServices.EventsOrNull;
            if (landing == null || events == null)
            {
                reason = "landing or events are not set up";
                return false;
            }

            var block = landing.CanFound();
            if (block != LandingBlock.None)
            {
                reason = LandingService.Explain(block);
                return false;
            }

            if (LoaServices.EventState.Queue.Any(q => q.EventId == VassalOffers.EventId))
            {
                reason = "an offer is already on its way";
                return false;
            }

            if (!force)
            {
                var template = events.Find(VassalOffers.EventId);
                if (template == null || !events.IsOffCooldown(template, LoaServices.Clock.Now))
                {
                    reason = "the offer is on its cooldown";
                    return false;
                }

                if (!VassalOffers.Qualified(landing.Realm.ClanTier, LoaServices.ContractState.Succeeded, LoaServices.Prestige.Amount))
                {
                    reason = "the company doesn't qualify yet";
                    return false;
                }

                if (LoaServices.Random.NextFloat() >= VassalOffers.DailyChance)
                {
                    reason = "no offer today";
                    return false;
                }
            }

            var employer = landing.Realm.Standing == RealmStanding.Mercenary ? landing.Realm.KingdomId : null;
            var kingdom = VassalOffers.Pick(landing.Realm.Kingdoms, employer, LoaServices.Random);
            if (kingdom == null)
            {
                reason = "no kingdom at peace with the player has a ruler who would take the oath";
                return false;
            }

            var context = LoaServices.NewScriptContext(VassalOffers.EventId);
            context.SetScope(VassalOffers.RulerScope, kingdom.RulerId);
            if (!events.Schedule(VassalOffers.EventId, 0, context, out reason))
            {
                return false;
            }

            LoaLog.Info(SystemName, $"{kingdom.KingdomId} ({kingdom.RulerId}) offers vassalage");
            reason = $"{kingdom.KingdomId} offers vassalage";
            return true;
        }

        private void OnDailyTick()
        {
            try
            {
                if (AdventurerAndLandingOn)
                {
                    // A vassal or ruler still flagged as an adventurer is landed first; only a free company gets an offer.
                    if (LoaServices.LandingOrNull?.Settle(false) != LandingReaction.Landed)
                    {
                        OfferVassalage(false, out _);
                    }
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "The daily vassal offer check failed", ex);
            }
        }

        // Set once the player has heard the oath warning in this conversation, so the vanilla oath line runs next.
        private bool _oathWarned;

        private static bool LandingOn => LoaServices.IsReady && LoaServices.Settings.LandingEnabled;

        private static bool AdventurerAndLandingOn => LandingOn && GameClans.IsAdventurer(Clan.PlayerClan);

        private void AddConversations(CampaignGameStarter starter)
        {
            // Before the oath: the lord says what swearing means for a free company. Priority 110 runs before vanilla's
            // lord_give_oath_2 (100), which runs once the player has confirmed.
            starter.AddDialogLine("loa_oath_warning", "lord_give_oath_2", "loa_oath_warning_answer",
                "{=loa_landing_oath_warning}Hear me first. A sworn vassal is no free captain. Your company would be done with selling its swords from town to town: you would hold land, raise levies from your villages and ride when I summon you, as every lord of this realm does.",
                () => Safe(() => !_oathWarned && AdventurerAndLandingOn), null, 110);
            starter.AddPlayerLine("loa_oath_warning_accept", "loa_oath_warning_answer", "lord_give_oath_2",
                "{=loa_landing_oath_accept}I understand. I am ready to swear.",
                null, () => _oathWarned = true, 100, OathAcceptHint);
            starter.AddPlayerLine("loa_oath_warning_back", "loa_oath_warning_answer", "lord_give_oath_give_up",
                "{=loa_landing_oath_back}Then I must think on it longer.",
                null, null);
        }

        private static bool OathAcceptHint(out TextObject explanation)
        {
            explanation = new TextObject(
                "{=loa_landing_oath_accept_hint}Swearing fealty ends the adventure company. The contract board's adventurer work and the recruitment rules end, the camp is kept while its bonuses ease to a quarter over a month, and you play as a vassal lord the vanilla way. You keep your bands, companions, artifacts and gold. To take to the road again, give up your holdings from the camp menu (the camp key).");
            return true;
        }

        private static bool Safe(Func<bool> check)
        {
            try
            {
                return check();
            }
            catch (Exception ex)
            {
                LoaLog.Warn(SystemName, $"A conversation check failed: {ex.Message}");
                return false;
            }
        }

        private void OnAfterSessionLaunched(CampaignGameStarter starter)
        {
            try
            {
                var hidden = ConversationLines.HideWhile(new HashSet<string>(MercenaryLines, StringComparer.Ordinal), () => AdventurerAndLandingOn);
                LoaLog.Info(SystemName, $"Hid {hidden} vanilla mercenary and vassalage line(s) from adventurers");
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to hide the lords' mercenary lines; they stay as vanilla has them", ex);
            }
        }

        private void OnClanChangedKingdom(Clan clan, Kingdom oldKingdom, Kingdom newKingdom, ChangeKingdomAction.ChangeKingdomActionDetail detail, bool showNotification)
        {
            try
            {
                if (clan == null || clan != Clan.PlayerClan || newKingdom == null)
                {
                    return;
                }

                if (detail == ChangeKingdomAction.ChangeKingdomActionDetail.JoinKingdom || detail == ChangeKingdomAction.ChangeKingdomActionDetail.JoinKingdomByDefection)
                {
                    LoaServices.LandingOrNull?.OnSworeFealty(newKingdom.Name?.ToString() ?? newKingdom.StringId);
                }
                else if (detail == ChangeKingdomAction.ChangeKingdomActionDetail.CreateKingdom)
                {
                    LoaServices.LandingOrNull?.Settle(false);
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to follow the player's oath to a kingdom", ex);
            }
        }

        private void OnSessionLaunched(CampaignGameStarter starter)
        {
            try
            {
                _oathWarned = false;
                AddConversations(starter);
                LordCampMenu.Add(starter);
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to add the oath warning and the lord's camp", ex);
            }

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
