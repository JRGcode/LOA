namespace LOA.Services.Scripting
{
    /// <summary>
    /// Queues an event to fire later with the scopes of the script that asked (C15), for start_event. The events
    /// system provides it.
    /// </summary>
    public interface IEventScheduler
    {
        /// <summary>Whether an event with this id is loaded.</summary>
        bool Exists(string eventId);

        /// <summary>Queues the event <paramref name="days"/> days from now (0 for as soon as it is safe). False, with a reason, if it can't.</summary>
        bool Schedule(string eventId, double days, ScriptContext context, out string reason);

        /// <summary>Whether this event is still waiting in the queue for this owner.</summary>
        bool IsQueued(string eventId, string? owner);
    }

    /// <summary>The player's party on the map, as events and their scripts see it (C15). Adapters/CampaignPlayerParty in game.</summary>
    public interface IPlayerPartyWorld
    {
        /// <summary>The terrain under the party in lower case, e.g. "forest" or "mountain" (refs/1.5.7 TaleWorlds.Core.TerrainType), or null at sea.</summary>
        string? Terrain { get; }

        /// <summary>The settlement the party is in, or null.</summary>
        string? SettlementId { get; }

        /// <summary>"town", "castle", "village" or "hideout" for the settlement the party is in, or null.</summary>
        string? SettlementKind { get; }

        /// <summary>Healthy men in the party, heroes included.</summary>
        int HealthyMen { get; }

        /// <summary>The party's morale, 0 to 100.</summary>
        float Morale { get; }

        /// <summary>Wounds about this share of the healthy regular troops. Returns how many were wounded.</summary>
        int WoundTroops(float share);
    }

    public interface ISeaPartyWorld
    {
        bool IsAtSea { get; }
        bool IsWarSailsActive { get; }
    }
}
