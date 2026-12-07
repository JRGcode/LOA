using System;
using LOA.Services;
using LOA.Services.Spawning;
using LOA.Systems.Activities;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Map;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Library;

namespace LOA.Adapters
{
    /// <summary>
    /// The site of the outing under way as a point the party can ride into, as it rides into a battle site. Checked in
    /// refs/1.5.7: IInteractablePoint, BattleWreckage (CanPartyInteract, GetInteractionPosition, OnPartyInteraction),
    /// EncounterManager (calls OnPartyInteraction once CanPartyInteract holds for the main party going to the point),
    /// MobileParty.SetMoveGoToInteractablePoint and MobilePartyAi.AiBehaviorInteractable.
    /// MobilePartyAi saves its interactable, so ActivitiesBehavior takes this point off the party before a save and puts
    /// it back after: a save never holds an LOA type here, and stays loadable without LOA.
    /// </summary>
    internal sealed class ActivitySitePoint : IInteractablePoint
    {
        /// <summary>How near the point's site and the run's must be to count as the same site.</summary>
        private const float SameSite = 0.01f;

        public ActivitySitePoint(string activityId, MapPoint site)
        {
            ActivityId = activityId;
            Site = site;
        }

        public string ActivityId { get; }

        public MapPoint Site { get; }

        public CampaignVec2 Position => new CampaignVec2(new Vec2(Site.X, Site.Y), true);

        /// <summary>True when this point is the site of the run under way.</summary>
        public bool Matches(ActivityRun? run) => run != null && run.ActivityId == ActivityId && IsAt(run.Site);

        public bool IsAt(MapPoint point) => Math.Abs(point.X - Site.X) < SameSite && Math.Abs(point.Y - Site.Y) < SameSite;

        public CampaignVec2 GetInteractionPosition(MobileParty interactingParty) => Position;

        public bool CanPartyInteract(MobileParty mobileParty, float dt)
        {
            try
            {
                if (mobileParty == null || !mobileParty.IsMainParty || mobileParty.IsCurrentlyAtSea || Campaign.Current == null
                    || !Matches(LoaServices.IsReady ? LoaServices.ActivityState.Run : null))
                {
                    return false;
                }

                return mobileParty.Position.Distance(Position) < Campaign.Current.Models.EncounterModel.NeededMaximumLandDistanceForEncounteringMobileParty;
            }
            catch (Exception ex)
            {
                LoaLog.Warn(ActivityService.SystemName, $"Could not check the party against the site: {ex.Message}");
                return false;
            }
        }

        public void OnPartyInteraction(MobileParty mobileParty)
        {
            try
            {
                // As AnchorPoint does: the point is reached, so the party no longer heads for it.
                mobileParty.Ai.AiBehaviorInteractable = null;
                mobileParty.SetMoveModeHold();
                ActivitiesBehavior.Current?.OnSiteReached();
            }
            catch (Exception ex)
            {
                LoaLog.Error(ActivityService.SystemName, "Failed to begin the outing at the site", ex);
            }
        }
    }
}
