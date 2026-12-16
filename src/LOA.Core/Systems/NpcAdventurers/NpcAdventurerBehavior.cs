using System;
using System.Collections.Generic;
using LOA.Services;
using LOA.Services.Scripting;
using LOA.UI.Events;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace LOA.Systems.NpcAdventurers
{
    /// <summary>
    /// NPC adventurer companies in game (C25): the daily planner, arrivals, the end of a company whose party or leader
    /// is gone, the end of a hire when the player's contract ends, and the meet and hire lines with a company's leader.
    /// Checked in refs/1.5.7: CampaignEvents.cs (DailyTickEvent, SettlementEntered as IMbEvent&lt;MobileParty, Settlement, Hero&gt;,
    /// MobilePartyDestroyed as IMbEvent&lt;MobileParty, PartyBase&gt;, HeroKilledEvent as IMbEvent&lt;Hero, Hero,
    /// KillCharacterAction.KillCharacterActionDetail, bool&gt;, OnSessionLaunchedEvent), CampaignGameStarter.AddPlayerLine and
    /// AddDialogLine with a clickable condition, Hero.OneToOneConversationHero, and the hero_main_options and lord_pretalk
    /// tokens vanilla quest lines use. Saves its state as lines under one key (State/SaveIds.md). Nothing here throws into the game.
    /// </summary>
    internal sealed class NpcAdventurerBehavior : CampaignBehaviorBase
    {
        private const string SystemName = NpcAdventurerService.SystemName;
        private const string SaveKey = "loa_npc_adventurers";

        private List<string> _savedLines = new List<string>();
        private bool _loaded;

        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, OnDailyTick);
            CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, OnHourlyTick);
            CampaignEvents.SettlementEntered.AddNonSerializedListener(this, OnSettlementEntered);
            CampaignEvents.MobilePartyDestroyed.AddNonSerializedListener(this, OnPartyDestroyed);
            CampaignEvents.HeroKilledEvent.AddNonSerializedListener(this, OnHeroKilled);
            CampaignEvents.OnPartyDisbandStartedEvent.AddNonSerializedListener(this, OnPartyDisbandStarted);
        }

        public override void SyncData(IDataStore dataStore)
        {
            try
            {
                if (dataStore.IsSaving && _loaded)
                {
                    // Saved with the switch off too, so turning it back on picks up where it was.
                    _savedLines = LoaServices.NpcAdventurerState.Save();
                }

                // A save from before C25 has no key: no companies yet.
                dataStore.SyncData(SaveKey, ref _savedLines);
                _savedLines ??= new List<string>();
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to save or load NPC adventurers", ex);
            }
        }

        /// <summary>The message shown for NPC adventurer news, coloured as vanilla's good and bad notices.</summary>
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

        /// <summary>An offer's title as the contract board shows it, for the rival message.</summary>
        public static string OfferName(LOA.Systems.Contracts.ContractOffer offer)
        {
            var template = LoaServices.Content?.Contracts.Find(offer.TemplateId);
            return template == null ? offer.TemplateId : LOA.Systems.Contracts.ContractTexts.Title(template, offer).ToString();
        }

        private void OnSessionLaunched(CampaignGameStarter starter)
        {
            try
            {
                var state = LoaServices.NpcAdventurerState;
                var skipped = state.Load(_savedLines);
                _loaded = true;
                if (skipped > 0)
                {
                    LoaLog.Warn(SystemName, $"Skipped {skipped} damaged NPC adventurer line(s) in the save");
                }

                LoaServices.ContractState.Ended += _ => Safely("end a hire", s => s.OnPlayerContractEnded());
                Safely("start", s =>
                {
                    s.CheckCompanies();
                    s.RelockAll();
                    LoaLog.Info(SystemName, $"NPC adventurers {(s.Enabled ? "on" : "off")}: {s.Companies.Count} compan{(s.Companies.Count == 1 ? "y" : "ies")}, cap {s.Cap}");
                });
                AddDialogue(starter);
                LOA.Integration.EncyclopediaAdventurers.AddClanFilter();
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to start NPC adventurers", ex);
            }
        }

        private void OnDailyTick()
        {
            Safely("keep companies out of kingdoms", _ => LOA.Adapters.CampaignNpcAdventurers.KeepCompaniesIndependent());
            Safely("run the daily planner", s => s.DailyTick());
        }

        private void OnHourlyTick() => Safely("maintain the adventurer population", s => s.MaintainPopulation());

        private void OnSettlementEntered(MobileParty party, Settlement settlement, Hero hero)
        {
            if (party != null && settlement != null)
            {
                Safely("handle an arrival", s => s.OnSettlementEntered(party.StringId, settlement.StringId));
            }
        }

        private void OnPartyDestroyed(MobileParty party, PartyBase destroyer)
        {
            if (party != null)
            {
                Safely("handle a destroyed party", s => s.OnPartyDestroyed(party.StringId));
            }
        }

        private void OnPartyDisbandStarted(MobileParty party)
        {
            if (party != null)
            {
                Safely("hand back a disbanded sponsored company", s => s.OnPartyDisbandStarted(party.StringId));
            }
        }

        private void OnHeroKilled(Hero victim, Hero killer, KillCharacterAction.KillCharacterActionDetail detail, bool showNotification)
        {
            if (victim != null)
            {
                Safely("handle a death", s => s.OnHeroKilled(victim.StringId));
            }
        }

        private static void Safely(string what, Action<NpcAdventurerService> action)
        {
            try
            {
                var service = LoaServices.NpcAdventurersOrNull;
                if (service != null)
                {
                    action(service);
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, $"Failed to {what}", ex);
            }
        }

        // ---- Dialogue ----

        /// <summary>
        /// The company leader's lines: ask who they are (which also marks them met), then hire them, let a hired company go,
        /// or leave it there. Off hero_main_options and back to lord_pretalk.
        /// </summary>
        private void AddDialogue(CampaignGameStarter starter)
        {
            starter.AddPlayerLine("loa_npc_ask", "hero_main_options", "loa_npc_intro",
                "{=loa_npc_ask}Whose company is this, and what brings you to these roads?", IsCompanyLeader, null, 120);
            starter.AddDialogLine("loa_npc_intro", "loa_npc_intro", "loa_npc_options",
                "{=loa_npc_intro}We ride as {LOA_NPC_COMPANY}. {LOA_NPC_GOAL} {LOA_NPC_RECORD}", IntroCondition, MeetConsequence);

            starter.AddPlayerLine("loa_npc_hire", "loa_npc_options", "loa_npc_hired",
                "{=loa_npc_hire}Ride with me for a while. I'll pay {LOA_NPC_COST}{GOLD_ICON}.", HireCondition, null, 110, HireClickable);
            starter.AddDialogLine("loa_npc_hired", "loa_npc_hired", "lord_pretalk",
                "{=loa_npc_hired_reply}Agreed. We follow you until your next contract is done.", null, HireConsequence);

            starter.AddPlayerLine("loa_npc_dismiss", "loa_npc_options", "loa_npc_dismissed",
                "{=loa_npc_dismiss}Our business is done. Ride your own road.", DismissCondition, null, 105);
            starter.AddDialogLine("loa_npc_dismissed", "loa_npc_dismissed", "lord_pretalk",
                "{=loa_npc_dismissed_reply}Fair enough. Perhaps our roads cross again.", null, DismissConsequence);

            starter.AddPlayerLine("loa_npc_leave", "loa_npc_options", "lord_pretalk",
                "{=loa_npc_leave}Good luck on the road.", null, null, 100);
        }

        private static NpcCompany? ConversationCompany(NpcAdventurerService service)
        {
            var hero = Hero.OneToOneConversationHero;
            return hero == null ? null : service.State.FindByHero(hero.StringId);
        }

        private static bool IsCompanyLeader()
        {
            try
            {
                var service = LoaServices.NpcAdventurersOrNull;
                return service != null && ConversationCompany(service) != null;
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to check a company leader", ex);
                return false;
            }
        }

        private static bool IntroCondition()
        {
            try
            {
                var service = LoaServices.NpcAdventurersOrNull;
                var company = service == null ? null : ConversationCompany(service);
                if (service == null || company == null)
                {
                    return false;
                }

                var clan = Hero.OneToOneConversationHero?.Clan;
                MBTextManager.SetTextVariable("LOA_NPC_COMPANY", clan?.Name ?? new TextObject(company.Id));
                var goal = service.Goal(company);
                MBTextManager.SetTextVariable("LOA_NPC_GOAL", goal == null || string.IsNullOrEmpty(goal.Description)
                    ? new TextObject("{=loa_npc_goal_unknown}We go where the work is.")
                    : new TextObject(goal.Description));
                MBTextManager.SetTextVariable("LOA_NPC_RECORD", company.ContractsDone + company.ContractsFailed == 0
                    ? new TextObject("{=loa_npc_record_none}We have yet to make our name.")
                    : new TextObject("{=loa_npc_record}We have seen {DONE} contracts through and lost {FAILED}.")
                        .SetTextVariable("DONE", company.ContractsDone).SetTextVariable("FAILED", company.ContractsFailed));
                return true;
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to introduce a company", ex);
                return false;
            }
        }

        private static void MeetConsequence() => WithCompany("meet a company", (s, c) => s.Meet(c));

        private static bool HireCondition()
        {
            try
            {
                var service = LoaServices.NpcAdventurersOrNull;
                var company = service == null ? null : ConversationCompany(service);
                if (service == null || company == null || company.Plan == NpcPlan.Following || !service.Enabled)
                {
                    return false;
                }

                MBTextManager.SetTextVariable("LOA_NPC_COST", service.HireCost(company));
                return true;
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to check hiring", ex);
                return false;
            }
        }

        private static bool HireClickable(out TextObject explanation)
        {
            explanation = TextObject.GetEmpty();
            try
            {
                var service = LoaServices.NpcAdventurersOrNull;
                var company = service == null ? null : ConversationCompany(service);
                if (service == null || company == null)
                {
                    return false;
                }

                if (company.Plan == NpcPlan.Working)
                {
                    explanation = new TextObject("{=loa_npc_hire_busy}They are on a contract of their own.");
                    return false;
                }

                if (service.Hired != null)
                {
                    explanation = new TextObject("{=loa_npc_hire_one}You already have a company riding with you.");
                    return false;
                }

                var cost = service.HireCost(company);
                if (cost > (Hero.MainHero?.Gold ?? 0))
                {
                    explanation = new TextObject("{=loa_npc_hire_gold}You need {COST} denars.").SetTextVariable("COST", cost);
                    return false;
                }

                explanation = new TextObject("{=loa_npc_hire_hint}They follow you and join your battles until your next contract ends, or {DAYS} days pass.")
                    .SetTextVariable("DAYS", NpcAdventurerService.HireDays);
                return true;
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to check hiring", ex);
                return false;
            }
        }

        private static void HireConsequence() => WithCompany("hire a company", (s, c) =>
        {
            if (!s.Hire(c, free: false, out var reason))
            {
                LoaLog.Warn(SystemName, $"Could not hire {c.Id}: {reason}");
            }
        });

        private static bool DismissCondition()
        {
            try
            {
                var service = LoaServices.NpcAdventurersOrNull;
                var company = service == null ? null : ConversationCompany(service);
                return company != null && company.Plan == NpcPlan.Following;
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to check dismissing", ex);
                return false;
            }
        }

        private static void DismissConsequence() => WithCompany("dismiss a company", (s, c) => s.Dismiss(c, notify: true));

        private static void WithCompany(string what, Action<NpcAdventurerService, NpcCompany> action)
        {
            try
            {
                var service = LoaServices.NpcAdventurersOrNull;
                var company = service == null ? null : ConversationCompany(service);
                if (service != null && company != null)
                {
                    action(service, company);
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, $"Failed to {what}", ex);
            }
        }
    }
}
