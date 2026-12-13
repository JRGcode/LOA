using System;
using System.Runtime.CompilerServices;
using LOA.Services;
using TaleWorlds.CampaignSystem;
using TaleWorlds.MountAndBlade;

namespace LOA.Adapters
{
    /// <summary>
    /// The kidnapping escape: an event asks for it, EventsBehavior opens the villa stealth scene once the window has
    /// closed, and the matching follow-up is queued when the mission ends. Nothing is saved: the request lasts a frame or two.
    /// </summary>
    internal static class StealthEscape
    {
        private const string SystemName = "Events";
        private static (string Success, string Failure)? _requested;
        private static (string Success, string Failure)? _launching;

        public static bool IsAvailable()
        {
            try
            {
                return Hero.MainHero?.IsWounded == false && HasScene();
            }
            catch (Exception)
            {
                // Without StoryMode installed the villa types don't load.
                return false;
            }
        }

        public static bool Request(string successEvent, string failureEvent)
        {
            if (!IsAvailable())
            {
                return false;
            }

            _requested = (successEvent, failureEvent);
            return true;
        }

        public static void Reset() => _requested = _launching = null;

        /// <summary>Opens the mission if one was asked for. True while it did.</summary>
        public static bool TryLaunch()
        {
            if (_requested == null)
            {
                return false;
            }

            _launching = _requested;
            _requested = null;
            try
            {
                Open();
            }
            catch (Exception ex)
            {
                _launching = null;
                LoaLog.Error(SystemName, "Could not open the escape mission", ex);
            }

            return true;
        }

        public static void Configure(Mission mission)
        {
            if (_launching is not { } ids)
            {
                return;
            }

            _launching = null;
            if (!Attach(mission, won => Finish(won ? ids.Success : ids.Failure)))
            {
                LoaLog.Warn(SystemName, "The installed villa controller was not available");
                mission.EndMission();
            }
        }

        private static void Finish(string eventId)
        {
            try
            {
                if (!LoaServices.Events.Schedule(eventId, 0, null, null, null, out var reason))
                {
                    LoaLog.Warn(SystemName, $"Could not queue {eventId}: {reason}");
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to settle the escape", ex);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool HasScene() => HostageVillaMission.Available;

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void Open() => HostageVillaMission.Open();

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool Attach(Mission mission, Action<bool> finish) => HostageVillaMission.Attach(mission, null, finish);
    }
}
