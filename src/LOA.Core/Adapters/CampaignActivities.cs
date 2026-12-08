using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Spawning;
using LOA.Systems.Activities;
using LOA.Services.Scripting;
using LOA.Systems.Events;
using LOA.UI.Activities;
using LOA.UI.Events;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace LOA.Adapters
{
    /// <summary>
    /// The game as activities see it. Checked against refs/1.5.7: MobileParty.cs (MainParty, IsActive, Speed, Position,
    /// Army, MapEvent, SiegeEvent, BesiegerCamp, CurrentSettlement, IsCurrentlyAtSea, SetMoveModeHold,
    /// SetMoveGoToPoint(CampaignVec2, NavigationType)), Hero.cs (MainHero, IsPrisoner, IsWounded), Settlement.cs (All,
    /// IsVillage, Village, IsRaided, IsUnderRaid, Culture, Name, Position), Village.cs (VillageState),
    /// CampaignVec2.Face and IMapScene.GetFaceTerrainType. Campaign.TickMapTime advances the clock 4320 seconds per unit
    /// of campaign dt and parties move Speed × dt, so a party covers Speed × 20 map units a day.
    /// </summary>
    internal sealed class CampaignActivities : IActivityWorld
    {
        /// <summary>Map units a party covers per day for each point of speed (24 hours ÷ 1.2 hours per unit of dt).</summary>
        private const float UnitsPerSpeedPerDay = 20f;

        /// <summary>Roads wind: a straight line is stretched by this much to guess the ride.</summary>
        private const float RouteFactor = 1.2f;

        /// <summary>How far from the village the site lies, and how clear of any settlement it must be.</summary>
        private const float SiteOffset = 4f;
        private const float SiteClearance = 2.5f;
        private const int SiteTries = 8;

        private readonly CampaignParties _parties;

        public CampaignActivities(CampaignParties parties)
        {
            _parties = parties;
        }

        public MapPoint? PlayerPosition => _parties.PlayerPosition;

        public bool CanSetOut(out string reason)
        {
            var hero = Hero.MainHero;
            var party = MobileParty.MainParty;
            reason = Campaign.Current == null || hero == null || party == null || !party.IsActive
                ? "{=loa_activity_why_no_party}you have no party"
                : hero.IsPrisoner ? "{=loa_activity_why_prisoner}you are a prisoner"
                : party.Army != null ? "{=loa_activity_why_army}you ride with an army"
                : party.MapEvent != null ? "{=loa_activity_why_battle}you are in a battle"
                : party.SiegeEvent != null || party.CurrentSettlement?.SiegeEvent != null ? "{=loa_activity_why_siege}you are caught up in a siege"
                : party.IsCurrentlyAtSea ? "{=loa_activity_why_sea}you are at sea"
                : party.CurrentSettlement != null ? "{=loa_activity_why_settlement}you must leave the settlement first"
                : string.Empty;
            return reason.Length == 0;
        }

        public IReadOnlyList<ActivityGround> FindGrounds(float travelDays, IReadOnlyCollection<string> venues)
        {
            var party = MobileParty.MainParty;
            if (Campaign.Current == null || party == null || !party.IsActive || !(PlayerPosition is MapPoint from))
            {
                return Array.Empty<ActivityGround>();
            }

            var perDay = Math.Max(1f, party.Speed) * UnitsPerSpeedPerDay;
            var reach = perDay * Math.Max(0.5f, travelDays);
            var grounds = new List<ActivityGround>();
            foreach (var settlement in Settlement.All)
            {
                try
                {
                    var venue = VenueOf(settlement);
                    if (venue == null || !venues.Contains(venue))
                    {
                        continue;
                    }

                    var place = ToPoint(settlement.Position);
                    var days = from.DistanceTo(place) * RouteFactor / perDay;
                    if (days * perDay > reach || !(PlaceSite(place, from) is MapPoint site))
                    {
                        continue;
                    }

                    grounds.Add(new ActivityGround(settlement.StringId, settlement.Name?.ToString() ?? settlement.StringId,
                        settlement.Culture?.StringId ?? string.Empty, site, TerrainAt(site), days, venue));
                }
                catch (Exception ex)
                {
                    LoaLog.Warn(ActivityService.SystemName, $"Skipped {settlement?.StringId} as activity grounds: {ex.Message}");
                }
            }

            return grounds;
        }

        /// <summary>
        /// The venue a settlement can host an activity as: a village that is not raided or looted, or a town or castle
        /// not under siege. Null for anything else, such as a hideout or a settlement in trouble.
        /// </summary>
        private static string? VenueOf(Settlement? settlement)
        {
            if (settlement == null)
            {
                return null;
            }

            if (settlement.IsVillage)
            {
                return settlement.Village.VillageState == Village.VillageStates.Normal && !settlement.IsRaided && !settlement.IsUnderRaid
                    ? ActivityVenues.Village
                    : null;
            }

            if (settlement.IsUnderSiege)
            {
                return null;
            }

            return settlement.IsTown ? ActivityVenues.Town : settlement.IsCastle ? ActivityVenues.Castle : null;
        }

        public void HoldParty()
        {
            if (Campaign.Current != null && MobileParty.MainParty is MobileParty party && party.IsActive)
            {
                party.SetMoveModeHold();
            }
        }

        public bool SendPartyTo(MapPoint point)
        {
            var party = MobileParty.MainParty;
            if (Campaign.Current == null || party == null || !party.IsActive || party.MapEvent != null || party.CurrentSettlement != null)
            {
                return false;
            }

            // The site of the outing under way is a point the party rides into, as into a battle site; it opens the
            // activity window on arrival. Anything else is a plain point.
            if (ActivitiesBehavior.Current?.SitePoint is ActivitySitePoint site && site.IsAt(point))
            {
                party.SetMoveGoToInteractablePoint(site, MobileParty.NavigationType.Default);
            }
            else
            {
                party.SetMoveGoToPoint(ToVec(point), MobileParty.NavigationType.Default);
            }

            return true;
        }

        public bool IsPlayerWounded => Hero.MainHero?.IsWounded == true;

        public bool HasAttachment(string attachmentId) => LoaServices.Camp?.IsAttachmentBuilt(attachmentId) == true;

        public string? OfficerOf(string postId) => LoaServices.Camp?.OfficerOf(postId);

        /// <summary>The terrain under a point in lower case, such as "forest". Empty when the map can't say.</summary>
        internal static string TerrainAt(MapPoint point)
        {
            var scene = Campaign.Current?.MapSceneWrapper;
            if (scene == null)
            {
                return string.Empty;
            }

            var face = ToVec(point).Face;
            return face.IsValid() ? scene.GetFaceTerrainType(face).ToString().ToLowerInvariant() : string.Empty;
        }

        /// <summary>A point on land near the village, on the side facing the player, clear of every settlement.</summary>
        private MapPoint? PlaceSite(MapPoint village, MapPoint from)
        {
            var toward = Math.Atan2(from.Y - village.Y, from.X - village.X);
            for (var i = 0; i < SiteTries; i++)
            {
                // Toward the player first, then fanning out either side.
                var turn = (i + 1) / 2 * (i % 2 == 0 ? -1 : 1) * Math.PI / 4;
                var angle = toward + turn;
                var guess = new MapPoint(village.X + (float)(Math.Cos(angle) * SiteOffset), village.Y + (float)(Math.Sin(angle) * SiteOffset));
                if (!_parties.IsLand(guess))
                {
                    continue;
                }

                var site = _parties.AccessiblePoint(guess);
                if (_parties.IsLand(site) && _parties.DistanceToNearestSettlement(site) >= SiteClearance)
                {
                    return site;
                }
            }

            return null;
        }

        private static MapPoint ToPoint(CampaignVec2 position)
        {
            var vec = position.ToVec2();
            return new MapPoint(vec.x, vec.y);
        }

        private static CampaignVec2 ToVec(MapPoint point) => new CampaignVec2(new Vec2(point.X, point.Y), true);
    }

    /// <summary>
    /// How activities put their events up: prepared through EventService with the grounds village as the "grounds"
    /// settlement scope and the settlement in play, then handed to the activity window, which shows them one after another.
    /// </summary>
    internal sealed class CampaignActivityEvents : IActivityEvents
    {
        private const string GroundsScope = "grounds";

        public IEnumerable<EventTemplate> Dilemmas(string category) =>
            LoaServices.Events?.All.Where(e => e.Trigger == EventTriggers.Activity && e.Category == category)
            ?? Enumerable.Empty<EventTemplate>();

        /// <summary>
        /// Lines that are not rewards, so the conclusion page leaves them out: the chance moving (add_activity_progress)
        /// shows in the window's footer, and the pursuit choice (choose_activity_pursuit) only says what was at stake.
        /// </summary>
        private static readonly string[] NotResults = { "{=loa_fx_activity_progress}", "{=loa_fx_choose_pursuit" };

        public bool IsWindowOpen => ActivityScreenView.IsOpen;

        public bool IsWaiting(string eventId) => ActivityScreenView.IsShowingEvent || ActivityScreenView.HeldEventId == eventId;

        public bool IsBusy => ActivityScreenView.IsShowingEvent || ActivityScreenView.HeldEventId != null;

        public bool Offer(string eventId, string groundId, bool force, IReadOnlyDictionary<string, string> variables,
            Func<bool> stillAvailable, Action<IReadOnlyList<ActivityResult>> afterResolve, out string reason)
        {
            var events = LoaServices.Events;
            if (events == null || !ActivityScreenView.IsOpen)
            {
                reason = events == null ? "events are not running" : "the activity window is not open";
                return false;
            }

            var settlements = string.IsNullOrEmpty(groundId)
                ? null
                : new Dictionary<string, string>(StringComparer.Ordinal) { [GroundsScope] = groundId };
            // The grounds village is also the settlement in play, so lord_here and notable_here pick its lord and headmen.
            var here = string.IsNullOrEmpty(groundId) ? null : groundId;
            var pending = events.PrepareById(eventId, here, "activity", null, settlements, force, out reason);
            if (pending == null)
            {
                return false;
            }

            pending.TextVariables = variables.ToDictionary(v => v.Key, v => Render(v.Value), StringComparer.Ordinal);
            pending.StillAvailable = stillAvailable;
            pending.AfterResolve = outcome => afterResolve(Results(outcome, pending.Context));
            return ActivityScreenView.Offer(pending, out reason);
        }

        /// <summary>What an option gave and took, in the player's language, for the conclusion page.</summary>
        private static IReadOnlyList<ActivityResult> Results(EventOutcome outcome, ScriptContext context)
        {
            var results = new List<ActivityResult>();
            foreach (var line in outcome.Lines)
            {
                if (NotResults.Any(prefix => line.Template.StartsWith(prefix, StringComparison.Ordinal)))
                {
                    continue;
                }

                var text = ScriptLineText.Render(line, context);
                if (!string.IsNullOrWhiteSpace(text))
                {
                    results.Add(new ActivityResult(text, line.IsGood));
                }
            }

            return results;
        }

        private static string Render(string value) =>
            value.StartsWith("{=", StringComparison.Ordinal) ? new TextObject(value).ToString() : value;
    }
}
