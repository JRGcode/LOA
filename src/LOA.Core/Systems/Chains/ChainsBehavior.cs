using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Adapters;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Scripting;
using LOA.Services.Spawning;
using LOA.Systems.Decisions;
using LOA.Systems.Events;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace LOA.Systems.Chains
{
    /// <summary>
    /// Chains in game (C17). Saves the chains under loa_chains (State/SaveIds.md), passes answered events, taken
    /// decisions, settlements entered and parties lost to the chain service, ticks it hourly, adds the talk_to line
    /// to hero conversations, and tells the player when a story starts, moves on or ends. Checked in refs/1.5.7:
    /// CampaignEvents (HourlyTickEvent, SettlementEntered), CampaignGameStarter.AddPlayerLine and AddDialogLine with
    /// "hero_main_options" and "close_window" (as in BarberCampaignBehavior), Hero.OneToOneConversationHero,
    /// InformationManager.ShowInquiry and InquiryData. Nothing here throws into the game.
    /// </summary>
    internal sealed class ChainsBehavior : CampaignBehaviorBase
    {
        private const string SystemName = ChainService.SystemName;
        private const string SaveKey = "loa_chains";

        private List<string>? _saved = new List<string>();
        private ChainTalk? _talk;

        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
            CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, OnHourlyTick);
            CampaignEvents.SettlementEntered.AddNonSerializedListener(this, OnSettlementEntered);
        }

        public override void SyncData(IDataStore dataStore)
        {
            try
            {
                if (dataStore.IsSaving)
                {
                    // Saved with the switch off too: running chains go on.
                    _saved = LoaServices.ChainState.Save();
                }

                // A save from before C17 has no key: no chain has run.
                dataStore.SyncData(SaveKey, ref _saved);
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to save or load chains", ex);
            }
        }

        private void OnSessionLaunched(CampaignGameStarter starter)
        {
            try
            {
                var skipped = LoaServices.ChainState.Load(_saved);
                if (skipped > 0)
                {
                    LoaLog.Warn(SystemName, $"Skipped {skipped} damaged chain line(s) in the save");
                }

                // The service events are static and outlive a campaign, so the handlers are static and added once.
                EventService.Resolved -= OnEventResolved;
                EventService.Resolved += OnEventResolved;
                DecisionService.Taken -= OnDecisionTaken;
                DecisionService.Taken += OnDecisionTaken;
                ChainService.Noticed -= OnNoticed;
                ChainService.Noticed += OnNoticed;
                LoaServices.SpawnRegistry.Ended += OnSpawnEnded;
                AddTalkLines(starter);

                var service = LoaServices.Chains;
                var broken = service.EndBroken();
                LoaLog.Info(SystemName, $"Loaded {service.All.Count()} chain(s), {LoaServices.ChainState.Runs.Count} running{(broken > 0 ? $", {broken} ended as broken" : string.Empty)}; chains {LoaServices.Settings.ChainsEnabled}");
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to start chains", ex);
            }
        }

        private static void OnEventResolved(EventOutcome outcome) => Guard("an answered event", () => LoaServices.Chains.OnEventResolved(outcome));

        private static void OnDecisionTaken(DecisionTemplate decision, ScriptContext context) =>
            Guard("a taken decision", () => LoaServices.Chains.OnDecisionTaken(decision, context));

        private static void OnSpawnEnded(SpawnRecord record, SpawnEndReason reason) => Guard("a lost party", () => LoaServices.Chains.OnPartyEnded(record, reason));

        private void OnHourlyTick() => Guard("the hourly tick", () => LoaServices.Chains.Tick());

        private void OnSettlementEntered(MobileParty party, Settlement settlement, Hero hero)
        {
            if (party != null && party == MobileParty.MainParty && settlement != null)
            {
                Guard("a settlement entered", () => LoaServices.Chains.OnSettlementEntered(settlement.StringId));
            }
        }

        private static void Guard(string what, Action action)
        {
            try
            {
                if (LoaServices.IsReady && Campaign.Current != null)
                {
                    action();
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, $"Chains failed on {what}", ex);
            }
        }

        /// <summary>A player line for a hero a talk_to objective waits on, off hero_main_options; the event shows when the talk ends.</summary>
        private void AddTalkLines(CampaignGameStarter starter)
        {
            starter.AddPlayerLine("loa_chain_talk", "hero_main_options", "loa_chain_talk_reply", ChainTexts.TalkLine, TalkCondition, null, 120);
            starter.AddDialogLine("loa_chain_talk_reply", "loa_chain_talk_reply", "close_window", ChainTexts.TalkReply, null, TalkConsequence);
        }

        private bool TalkCondition()
        {
            try
            {
                _talk = null;
                var hero = Hero.OneToOneConversationHero;
                if (hero == null || !LoaServices.IsReady)
                {
                    return false;
                }

                var service = LoaServices.Chains;
                _talk = service.TalksWith(hero.StringId).FirstOrDefault();
                if (_talk == null)
                {
                    return false;
                }

                var chain = service.Find(_talk.ChainId);
                MBTextManager.SetTextVariable("LOA_CHAIN_TITLE", chain == null ? string.Empty : ChainTexts.Render(chain.JournalTitle, null, null));
                return true;
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "The talk line check failed", ex);
                return false;
            }
        }

        private void TalkConsequence()
        {
            try
            {
                if (_talk != null && !LoaServices.Chains.Talk(_talk, out var reason))
                {
                    LoaLog.Warn(SystemName, $"Talking about {_talk.ChainId} did nothing: {reason}");
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "The talk line failed", ex);
            }
            finally
            {
                _talk = null;
            }
        }

        private static void OnNoticed(ChainNotice notice)
        {
            try
            {
                if (Campaign.Current == null)
                {
                    return;
                }

                var title = ChainTexts.Render(notice.Chain.JournalTitle, notice.Heroes, notice.Settlements);
                switch (notice.Kind)
                {
                    case ChainNoticeKind.Started:
                        Message(ChainTexts.Started(title), Colors.Yellow);
                        break;
                    case ChainNoticeKind.StageChanged:
                        Message(ChainTexts.Updated(title), Colors.Yellow);
                        break;
                    case ChainNoticeKind.Ended:
                        if (notice.Result == ChainService.Stopped)
                        {
                            Message(ChainTexts.Stopped(title), Colors.Gray);
                            break;
                        }

                        var text = notice.Text != null ? ChainTexts.Render(notice.Text, notice.Heroes, notice.Settlements)
                            : notice.Result == ChainService.Expired ? ChainTexts.ExpiredText() : notice.Result == ChainService.Failed ? ChainTexts.FailedText() : null;
                        if (text == null)
                        {
                            Message(ChainTexts.Ended(title), Colors.Yellow);
                            break;
                        }

                        InformationManager.ShowInquiry(new InquiryData(title, text, true, false, ChainTexts.Continue(), string.Empty, null, null));
                        break;
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, $"Could not tell the player about {notice.Chain.Id}", ex);
            }
        }

        private static void Message(string text, Color color) => InformationManager.DisplayMessage(new InformationMessage(text, color));
    }

    /// <summary>Chain text for the player, with hero and settlement scopes filled in by name.</summary>
    internal static class ChainTexts
    {
        public const string TalkLine = "{=loa_chain_talk_line}May I have a word with you? ({LOA_CHAIN_TITLE})";
        public const string TalkReply = "{=loa_chain_talk_reply}Of course. What is it?";

        public static string Started(string title) => new TextObject("{=loa_chain_started}New story: {TITLE}").SetTextVariable("TITLE", title).ToString();

        public static string Updated(string title) => new TextObject("{=loa_chain_updated}Story updated: {TITLE}").SetTextVariable("TITLE", title).ToString();

        public static string Ended(string title) => new TextObject("{=loa_chain_ended}Story ended: {TITLE}").SetTextVariable("TITLE", title).ToString();

        public static string Stopped(string title) => new TextObject("{=loa_chain_stopped}Story abandoned: {TITLE}").SetTextVariable("TITLE", title).ToString();

        public static string ExpiredText() => new TextObject("{=loa_chain_expired_text}By the time you return to the matter, the opportunity has passed. You have only the story of how it began.").ToString();

        public static string FailedText() => new TextObject("{=loa_chain_failed_text}The trail has ended here. There is no further chance to finish what you began.").ToString();

        public static string Continue() => new TextObject("{=loa_chain_continue}Continue").ToString();

        /// <summary>
        /// An objective's journal line: its own text, else a plain line for its type ("Travel to Tyal"). Hidden
        /// objectives such as a bare event or condition with no text give an empty line.
        /// </summary>
        public static string Objective(ChainObjectiveTemplate objective, ChainRun run)
        {
            if (objective.Text != null)
            {
                return Render(objective.Text, run.Heroes, run.Settlements);
            }

            try
            {
                switch (objective.Type)
                {
                    case ChainObjectiveTypes.TravelTo:
                        var settlementId = objective.SettlementId
                            ?? (objective.Scope != null && run.Settlements.TryGetValue(objective.Scope, out var scoped) ? scoped : null);
                        var settlement = settlementId == null ? null : CampaignContracts.FindSettlement(ChainService.NormalizeSettlementId(settlementId));
                        return settlement?.Name == null ? string.Empty
                            : new TextObject("{=loa_chain_objective_travel}Travel to {SETTLEMENT}").SetTextVariable("SETTLEMENT", settlement.Name.ToString()).ToString();
                    case ChainObjectiveTypes.TalkTo:
                        var hero = objective.Scope != null && run.Heroes.TryGetValue(objective.Scope, out var heroId) ? CampaignContracts.FindHero(heroId) : null;
                        return hero?.Name == null ? string.Empty
                            : new TextObject("{=loa_chain_objective_talk}Speak with {HERO}").SetTextVariable("HERO", hero.Name.ToString()).ToString();
                    case ChainObjectiveTypes.Wait:
                        return new TextObject("{=loa_chain_objective_wait}Wait {DAYS} day(s)").SetTextVariable("DAYS", objective.Days).ToString();
                    case ChainObjectiveTypes.DefeatParty:
                        return new TextObject("{=loa_chain_objective_defeat}Defeat the enemy party").ToString();
                    default:
                        return string.Empty;
                }
            }
            catch (Exception ex)
            {
                LoaLog.Warn(ChainService.SystemName, $"Could not show an objective of {run.ChainId}: {ex.Message}");
                return string.Empty;
            }
        }

        /// <summary>
        /// Batch 4 note 2: the daily word of where a talk_to objective's hero is, for the story tab ("Word is Varek is
        /// near Epicrotea"), or empty when the objective isn't talk_to, its hero isn't known, or there is no trace.
        /// </summary>
        public static string Whereabouts(ChainObjectiveTemplate objective, ChainRun run)
        {
            try
            {
                if (objective.Type != ChainObjectiveTypes.TalkTo || objective.Scope == null || !run.Heroes.TryGetValue(objective.Scope, out var heroId))
                {
                    return string.Empty;
                }

                var hero = CampaignContracts.FindHero(heroId);
                if (hero?.Name == null)
                {
                    return string.Empty;
                }

                var where = LoaServices.Whereabouts.Get(heroId, LoaServices.Clock.Now, HeroLocator.Locate);
                TextObject text;
                switch (where.Kind)
                {
                    case WhereaboutsKind.In:
                        text = new TextObject("{=loa_chain_whereabouts_in}Word today: {HERO} is in {PLACE}.");
                        break;
                    case WhereaboutsKind.Near:
                        text = new TextObject("{=loa_chain_whereabouts_near}Word today: {HERO} was seen near {PLACE}.");
                        break;
                    case WhereaboutsKind.Prisoner:
                        text = new TextObject("{=loa_chain_whereabouts_prisoner}Word today: {HERO} is held prisoner near {PLACE}.");
                        break;
                    default:
                        text = new TextObject("{=loa_chain_whereabouts_unknown}No word today of where {HERO} is.");
                        break;
                }

                return text.SetTextVariable("HERO", hero.Name.ToString()).SetTextVariable("PLACE", where.Place).ToString();
            }
            catch (Exception ex)
            {
                LoaLog.Warn(ChainService.SystemName, $"Could not find a hero's whereabouts for {run.ChainId}: {ex.Message}");
                return string.Empty;
            }
        }

        /// <summary>Renders a chain's text, setting PLAYER and each scope by its name in capitals, e.g. {OATHBREAKER}.</summary>
        public static string Render(string? template, IReadOnlyDictionary<string, string>? heroes, IReadOnlyDictionary<string, string>? settlements)
        {
            if (string.IsNullOrEmpty(template))
            {
                return string.Empty;
            }

            try
            {
                var text = new TextObject(template);
                text.SetTextVariable("PLAYER", Hero.MainHero?.Name?.ToString() ?? string.Empty);
                foreach (var pair in heroes ?? new Dictionary<string, string>())
                {
                    var hero = CampaignContracts.FindHero(pair.Value);
                    if (hero?.Name != null)
                    {
                        text.SetTextVariable(pair.Key.ToUpperInvariant(), hero.Name.ToString());
                    }
                }

                foreach (var pair in settlements ?? new Dictionary<string, string>())
                {
                    var settlement = CampaignContracts.FindSettlement(pair.Value);
                    if (settlement?.Name != null)
                    {
                        text.SetTextVariable(pair.Key.ToUpperInvariant(), settlement.Name.ToString());
                    }
                }

                return text.ToString();
            }
            catch (Exception ex)
            {
                LoaLog.Warn(ChainService.SystemName, $"Could not show chain text: {ex.Message}");
                return template!;
            }
        }
    }
}
