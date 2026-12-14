using System;
using System.Reflection;
using HarmonyLib;
using LOA.Services;
using SandBox;
using SandBox.Conversation.MissionLogics;
using SandBox.Missions;
using SandBox.Missions.AgentBehaviors;
using SandBox.Objects;
using Storymode.Missions;
using StoryMode.Missions;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ObjectSystem;

namespace LOA.Adapters
{
    /// <summary>Runs the installed StoryMode villa scene with a contract outcome in place of its campaign tutorial quest.
    /// With no captive it is an escape: the player starts where the captive would be and only has to reach the exit.</summary>
    internal sealed class HostageVillaMission : SneakIntoTheVillaMissionController
    {
        private const string Scene = "villa_singular_c";
        internal const string CaptiveId = "tutorial_npc_captive_headman";
        private static readonly MethodInfo SpawnGuards = AccessTools.Method(typeof(SneakIntoTheVillaMissionController), "SpawnStealthAgents");
        private static readonly MethodInfo SpawnCharacter = AccessTools.Method(typeof(SneakIntoTheVillaMissionController), "SpawnAgent",
            new[] { typeof(CharacterObject), typeof(GameEntity), typeof(Team) });
        private static readonly MethodInfo InitializeTriggers = AccessTools.Method(typeof(SneakIntoTheVillaMissionController), "InitializeVolumeBoxes");
        private static readonly MethodInfo SetHeadman = AccessTools.PropertySetter(typeof(SneakIntoTheVillaMissionController), nameof(HeadmanAgent));

        private readonly Action<bool> _finish;
        private readonly CharacterObject? _captive;
        private bool _freed;
        private bool _escaped;
        private bool _failed;

        private HostageVillaMission(CharacterObject? captive, Action<bool> finish)
        {
            _captive = captive;
            _finish = finish;
        }

        internal static bool Available => SpawnGuards != null && SpawnCharacter != null && InitializeTriggers != null && SetHeadman != null;

        internal static void Open() => StoryModeMissions.OpenSneakIntoTheVillaMission(Scene, CampaignTime.Now);

        internal static bool Attach(Mission mission, CharacterObject? villageCaptive, Action<bool> finish)
        {
            var tutorial = mission.GetMissionBehavior<SneakIntoTheVillaMissionController>();
            if (tutorial == null)
            {
                return false;
            }

            mission.RemoveMissionBehavior(tutorial);
            if (!Available)
            {
                return false;
            }

            // The StoryMode tutorial NPC is only registered in campaigns that load the tutorial objects.
            var captive = villageCaptive == null ? null : MBObjectManager.Instance.GetObject<CharacterObject>(CaptiveId) ?? villageCaptive;
            mission.AddMissionBehavior(new HostageVillaMission(captive, finish));
            return true;
        }

        public override void AfterStart()
        {
            try
            {
                Mission.SetMissionMode(MissionMode.Stealth, atStart: true);
                Mission.IsInventoryAccessible = false;
                Mission.IsQuestScreenAccessible = false;
                // There is no dialogue for anyone here. Left on, "Talk" on the captive also opens an ordinary
                // village chat beside the rescue and crashes the game (MissionConversationLogic, refs/1.5.7).
                Mission.GetMissionBehavior<MissionConversationLogic>()?.DisableStartConversation(true);
                SandBoxHelpers.MissionHelper.SpawnPlayer(civilianEquipment: false, noHorses: true);
                var outfit = MBObjectManager.Instance.GetObject<MBEquipmentRoster>("stealth_tutorial_set_player");
                Agent.Main.UpdateSpawnEquipmentAndRefreshVisuals(outfit?.DefaultEquipment ?? Hero.MainHero.StealthEquipment);
                SpawnGuards.Invoke(this, null);
                InitializeTriggers.Invoke(this, null);
                var marker = Mission.Scene.FindEntityWithTag("sp_captive");
                if (_captive == null)
                {
                    Agent.Main.TeleportToPosition(marker.GlobalPosition);
                    // The tutorial's name markers read HeadmanAgent without checking it, so it can't stay empty.
                    SetHeadman.Invoke(this, new object[] { Agent.Main });
                    // Opens the same doors and exit that freeing the captive does.
                    OnAfterTalkingToPrisoner();
                    _freed = true;
                    Mission.GetMissionBehavior<StealthFailCounterMissionLogic>().SetFailTexts(null,
                        new TextObject("{=loa_escape_detected}A shout goes up, and they are on you before you reach the fence."));
                    MBInformationManager.AddQuickInformation(new TextObject("{=loa_escape_start}Slip past your captors and reach the way out."));
                    return;
                }

                var agent = (Agent)SpawnCharacter.Invoke(this, new object[] { _captive, marker, Team.Invalid });
                SetHeadman.Invoke(this, new object[] { agent });
                Mission.GetMissionBehavior<StealthFailCounterMissionLogic>().SetFailTexts(null,
                    new TextObject("{=loa_hostage_detected}The guards raise the alarm and seal the villa. The hostage is still inside."));
                MBInformationManager.AddQuickInformation(new TextObject("{=loa_hostage_find}Find the hostage, free them and reach the exit."));
            }
            catch (Exception ex)
            {
                LoaLog.Error("Contracts", "Could not initialize the villa rescue", ex);
                _failed = true;
            }
        }

        public override void OnMissionTick(float dt)
        {
            if (_failed)
            {
                Mission.EndMission();
                return;
            }

            base.OnMissionTick(dt);
        }

        public override bool IsThereAgentAction(Agent userAgent, Agent otherAgent) =>
            !_freed && userAgent.IsMainAgent && otherAgent == HeadmanAgent && otherAgent.IsActive();

        public override void OnAgentInteraction(Agent userAgent, Agent agent, sbyte agentBoneIndex)
        {
            if (!IsThereAgentAction(userAgent, agent))
            {
                return;
            }

            try
            {
                OnAfterTalkingToPrisoner();
                _freed = true;
                var navigator = agent.GetComponent<CampaignAgentComponent>().CreateAgentNavigator();
                SandBoxManager.Instance.AgentBehaviorManager.AddCompanionBehaviors(agent);
                var behavior = navigator.GetBehaviorGroup<DailyBehaviorGroup>();
                behavior.RemoveBehavior<WalkingBehavior>();
                behavior.AddBehavior<FollowAgentBehavior>().SetTargetAgent(userAgent);
                behavior.SetScriptedBehavior<FollowAgentBehavior>();
                agent.SetTeam(Mission.PlayerTeam, sync: true);
                MBInformationManager.AddQuickInformation(new TextObject("{=loa_hostage_freed}The hostage is free. Reach the exit before the guards raise the alarm."));
            }
            catch (Exception ex)
            {
                LoaLog.Error("Contracts", "Could not free the hostage", ex);
                _failed = true;
            }
        }

        public override void OnObjectUsed(Agent userAgent, UsableMissionObject usedObject)
        {
            if (userAgent.IsMainAgent && usedObject is PassageUsePoint { IsMissionExit: true })
            {
                _escaped = _freed && (_captive == null || HeadmanAgent?.IsActive() == true);
            }
        }

        public override void OnAgentRemoved(Agent affectedAgent, Agent affectorAgent, AgentState agentState, KillingBlow blow)
        {
            if (!_escaped && (affectedAgent.IsMainAgent || affectedAgent == HeadmanAgent))
            {
                _failed = true;
            }
        }

        protected override void OnEndMission() => _finish(_escaped && !_failed);
    }
}
