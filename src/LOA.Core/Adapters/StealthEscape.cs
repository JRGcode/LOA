using System;
using System.Runtime.CompilerServices;
using LOA.Services;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.MountAndBlade;

namespace LOA.Adapters
{
    /// <summary>
    /// The kidnapping escape: an event asks for it, EventsBehavior opens the villa stealth scene once the window has
    /// closed, and the matching follow-up is queued when the mission ends. Nothing is saved: the request lasts a frame or two.
    /// The scene reads Settlement.CurrentSettlement without checking it (MissionAgentHandler.EarlyStart in refs/1.5.7),
    /// so from the road the nearest village stands in until the mission is over.
    /// </summary>
    internal static class StealthEscape
    {
        private const string SystemName = "Events";
        private static (string Success, string Failure)? _requested;
        private static (string Success, string Failure)? _launching;

        // Where the party stood before a village was lent to it, and whether it is time to hand the village back.
        private static CampaignVec2? _roadPosition;
        private static bool _returnToRoad;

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

        public static void Reset()
        {
            _requested = _launching = null;
            _roadPosition = null;
            _returnToRoad = false;
        }

        /// <summary>Opens the mission if one was asked for. True while it did.</summary>
        public static bool TryLaunch()
        {
            // Called only on a free map, so a finished escape hands the village back here, not while it is closing.
            if (_returnToRoad)
            {
                ReturnToRoad();
            }

            if (_requested == null)
            {
                return false;
            }

            _launching = _requested;
            _requested = null;
            try
            {
                BorrowVillage();
                Open();
            }
            catch (Exception ex)
            {
                _launching = null;
                ReturnToRoad();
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
                _returnToRoad = true;
                mission.EndMission();
            }
        }

        private static void BorrowVillage()
        {
            var party = MobileParty.MainParty;
            if (party == null || Settlement.CurrentSettlement != null)
            {
                return;
            }

            var here = party.Position.ToVec2();
            Settlement? nearest = null;
            var best = float.MaxValue;
            foreach (var village in Settlement.All)
            {
                var distance = village.Position.ToVec2().DistanceSquared(here);
                if (village.IsVillage && !village.IsUnderRaid && distance < best)
                {
                    nearest = village;
                    best = distance;
                }
            }

            if (nearest == null)
            {
                throw new InvalidOperationException("there is no village to stage the escape in");
            }

            // Setting the settlement also moves the party to its gate, so remember where it was.
            _roadPosition = party.Position;
            party.CurrentSettlement = nearest;
        }

        private static void ReturnToRoad()
        {
            _returnToRoad = false;
            if (_roadPosition is { } position && MobileParty.MainParty is { } party)
            {
                party.CurrentSettlement = null;
                party.Position = position;
            }

            _roadPosition = null;
        }

        private static void Finish(string eventId)
        {
            _returnToRoad = true;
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
