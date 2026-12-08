using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services.Content;
using LOA.Services.Spawning;
using LOA.Systems.Events;

namespace LOA.Systems.Activities
{
    /// <summary>A place an activity can be held: a site on open ground near a settlement of the activity's venue.</summary>
    public sealed class ActivityGround
    {
        public ActivityGround(string settlementId, string name, string cultureId, MapPoint site, string terrain, float days, string venue = ActivityVenues.Village)
        {
            SettlementId = settlementId;
            Name = name;
            CultureId = cultureId;
            Site = site;
            Terrain = terrain;
            Days = days;
            Venue = venue;
        }

        /// <summary>The settlement the grounds lie by.</summary>
        public string SettlementId { get; }

        /// <summary>The settlement's name, for the planning screen.</summary>
        public string Name { get; }

        /// <summary>The settlement's culture, such as "vlandia".</summary>
        public string CultureId { get; }

        /// <summary>What kind of settlement it is: village, town or castle (<see cref="ActivityVenues"/>).</summary>
        public string Venue { get; }

        /// <summary>The site itself: a point on land, away from settlements.</summary>
        public MapPoint Site { get; }

        /// <summary>The site's terrain in lower case, such as "forest". Empty when unknown.</summary>
        public string Terrain { get; }

        /// <summary>Roughly how many days the party takes to ride there.</summary>
        public float Days { get; }

        /// <summary>True for a culture's capital (<see cref="ActivityVenues.Capital"/>).</summary>
        public bool IsCapital { get; init; }

        /// <summary>True when an activity of these venues can be held here: its kind is one of them, or it is a capital and they take capitals.</summary>
        public bool Fits(IReadOnlyCollection<string> venues) =>
            venues.Contains(Venue) || (IsCapital && venues.Contains(ActivityVenues.Capital));
    }

    /// <summary>The game as activities see it. CampaignActivities is the game's side; tests use a fake.</summary>
    public interface IActivityWorld
    {
        /// <summary>The player's party on the map, or null when it has none.</summary>
        MapPoint? PlayerPosition { get; }

        /// <summary>True when the player is free to set out: not a prisoner, in an army or a siege, and not at sea.</summary>
        bool CanSetOut(out string reason);

        /// <summary>Grounds near settlements of these venues (village, town, castle, capital) within the given number of days' ride.</summary>
        IReadOnlyList<ActivityGround> FindGrounds(float travelDays, IReadOnlyCollection<string> venues);

        /// <summary>Stops the player's party where it stands.</summary>
        void HoldParty();

        /// <summary>Sends the player's party to a point. False if it can't go there.</summary>
        bool SendPartyTo(MapPoint point);

        /// <summary>Sends the player's party into a settlement, as clicking it on the map does. False if it can't go there.</summary>
        bool SendPartyToSettlement(string settlementId);

        bool IsPlayerWounded { get; }

        /// <summary>True when the camp has this attachment built and working.</summary>
        bool HasAttachment(string attachmentId);

        /// <summary>The hero holding a camp post, or null.</summary>
        string? OfficerOf(string postId);
    }

    /// <summary>
    /// How activities put their events up. The game's side prepares them through EventService and hands them to the
    /// activity window, which shows them one at a time while the party waits at the site.
    /// </summary>
    public interface IActivityEvents
    {
        /// <summary>Events with trigger="activity" in this category: the dilemma pool.</summary>
        IEnumerable<EventTemplate> Dilemmas(string category);

        /// <summary>True while the activity window is open. Activity events are only put up then.</summary>
        bool IsWindowOpen { get; }

        /// <summary>True when this event is waiting to show in the activity window, or any event is showing there.</summary>
        bool IsWaiting(string eventId);

        /// <summary>True when an event is waiting or showing in the activity window, so a new one can't be offered yet.</summary>
        bool IsBusy { get; }

        /// <summary>
        /// Prepares an event and hands it to the activity window. Force skips its conditions. Variable values are text
        /// templates or plain text. The grounds settlement is set as the "grounds" settlement scope. After the player
        /// chooses, afterResolve gets what the option gave and took, rendered, leaving out the changes to the chance.
        /// </summary>
        bool Offer(string eventId, string groundId, bool force, IReadOnlyDictionary<string, string> variables,
            Func<bool> stillAvailable, Action<IReadOnlyList<ActivityResult>> afterResolve, out string reason);
    }
}
