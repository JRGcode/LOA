using System;
using System.Reflection;
using HarmonyLib;
using LOA.Services;
using SandBox;
using SandBox.Missions;
using SandBox.Objects;
using Storymode.Missions;
using StoryMode.Missions;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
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
        private Vec3 _captiveSpot;
        private FallRecovery? _fall;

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
                SandBoxHelpers.MissionHelper.SpawnPlayer(civilianEquipment: false, noHorses: true);
                var outfit = MBObjectManager.Instance.GetObject<MBEquipmentRoster>("stealth_tutorial_set_player");
                Agent.Main.UpdateSpawnEquipmentAndRefreshVisuals(outfit?.DefaultEquipment ?? Hero.MainHero.StealthEquipment);
                SpawnGuards.Invoke(this, null);
                InitializeTriggers.Invoke(this, null);
                var marker = Mission.Scene.FindEntityWithTag("sp_captive");
                _captiveSpot = marker.GlobalPosition;
                _fall = new FallRecovery(_captiveSpot.z);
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

            // The villa has no way back up from the ground outside, so the mission would never end.
            var player = Agent.Main;
            if (player != null && player.IsActive() && _fall?.Tick(player.Position.z, dt) == true)
            {
                LoaLog.Info("Events", $"The player fell off the villa route at {player.Position}; moving them back");
                player.TeleportToPosition(_captiveSpot);
                MBInformationManager.AddQuickInformation(new TextObject("{=loa_villa_fall_back}You find a handhold and scramble back up."));
            }
        }

        /// <summary>Drops the player to the ground below the walls, for testing the way back.</summary>
        internal static bool ForceFall()
        {
            if (Mission.Current?.GetMissionBehavior<HostageVillaMission>() == null || Agent.Main == null)
            {
                return false;
            }

            // Open ground east of the walls: the scene's end_trigger_darkness box.
            Agent.Main.TeleportToPosition(new Vec3(340.9f, 375.8f, 21.5f));
            return true;
        }

        /// <summary>The running rescue whose captive is the one being spoken to, or null.</summary>
        private static HostageVillaMission? Talking =>
            Mission.Current?.GetMissionBehavior<HostageVillaMission>() is { _captive: not null } rescue
            && Campaign.Current?.ConversationManager.OneToOneConversationAgent == rescue.HeadmanAgent ? rescue : null;

        // As VillagersInNeed talks to the headman (refs/1.5.7): the captive stays put, and the talk's consequence
        // calls OnAfterTalkingToPrisoner, which opens the last stretch of the villa and the way over the wall.
        // Making them follow instead fails here: the scene has no location for companion AI (WalkingBehavior).
        internal static void AddDialogue(CampaignGameStarter starter)
        {
            starter.AddDialogLine("loa_hostage_start", "start", "loa_hostage_answer",
                "{=loa_hostage_talk}You! Wait, keep your voice down. Are you here to get me out?",
                () => Talking is { _freed: false }, null, 1000010);
            starter.AddPlayerLine("loa_hostage_follow", "loa_hostage_answer", "close_window",
                "{=loa_hostage_talk_follow}Stay close. I'll get us through the far exit when it's clear.", null, () => Talking?.Free());
            starter.AddPlayerLine("loa_hostage_wait", "loa_hostage_answer", "close_window",
                "{=loa_hostage_talk_wait}Keep your head down. Wait here until I come back.", null, null);
            starter.AddDialogLine("loa_hostage_again", "start", "close_window",
                "{=loa_hostage_talk_again}Go! I'll follow you.",
                () => Talking is { _freed: true }, null, 1000010);
        }

        private void Free()
        {
            try
            {
                OnAfterTalkingToPrisoner();
                _freed = true;
                MBInformationManager.AddQuickInformation(new TextObject("{=loa_hostage_freed}The way out is open. Reach it before the guards raise the alarm."));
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
