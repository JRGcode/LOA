using System;
using System.Collections.Generic;

namespace LOA.Systems.Landing
{
    /// <summary>Where the player's clan stands with the kingdoms (C24).</summary>
    public enum RealmStanding
    {
        /// <summary>In no kingdom.</summary>
        Independent,

        /// <summary>Serving a kingdom as a mercenary.</summary>
        Mercenary,

        /// <summary>A vassal of another clan's kingdom.</summary>
        Vassal,

        /// <summary>The ruling clan of a kingdom.</summary>
        Ruler,
    }

    /// <summary>How a town or castle came into the player's hands, as landing cares about it (C24).</summary>
    public enum FiefGain
    {
        /// <summary>Taken in a siege.</summary>
        Captured,

        /// <summary>Granted by a ruler or a vote, given, traded or handed over by the game.</summary>
        Granted,

        /// <summary>Any other way, such as a clan leaving a kingdom.</summary>
        Other,
    }

    /// <summary>Who may take the realm when the player gives it up.</summary>
    public enum SuccessorKind
    {
        /// <summary>One of the player's companions: sworn into a new house of their own.</summary>
        Companion,

        /// <summary>A grown member of the player's family: leaves the clan to found a house of their own.</summary>
        Family,

        /// <summary>The leader of a clan that once ruled a kingdom which has since fallen.</summary>
        FormerRuler,

        /// <summary>A new house, a lord generated from the player's own culture.</summary>
        NewHouse,
    }

    /// <summary>One answer to "who gets the realm?": a hero's string id (or <see cref="NewHouseId"/>), their name and who they are.</summary>
    public sealed class RealmSuccessor
    {
        public const string NewHouseId = "new_house";

        public RealmSuccessor(string id, string name, SuccessorKind kind)
        {
            Id = id;
            Name = name;
            Kind = kind;
        }

        public string Id { get; }

        public string Name { get; }

        public SuccessorKind Kind { get; }
    }

    /// <summary>
    /// The player's clan and its kingdom, as landing sees them (C24). Adapters/CampaignRealm in game; a fake in tests.
    /// Kingdom creation differs between Bannerlord versions, so every game call for it sits behind this interface.
    /// </summary>
    public interface IRealmWorld
    {
        /// <summary>The player clan's string id, or null outside a campaign.</summary>
        string? PlayerClanId { get; }

        /// <summary>How many towns and castles the player's clan holds. Villages don't count.</summary>
        int FiefCount { get; }

        /// <summary>The player clan's tier.</summary>
        int ClanTier { get; }

        RealmStanding Standing { get; }

        /// <summary>The name of the player's kingdom, or null when the clan is in none.</summary>
        string? RealmName { get; }

        /// <summary>True while the player's party is in a battle or a siege.</summary>
        bool InEncounter { get; }

        /// <summary>True while the player is held prisoner.</summary>
        bool IsPrisoner { get; }

        /// <summary>True when the player rules a kingdom that has votes waiting to be resolved.</summary>
        bool HasPendingRealmDecisions { get; }

        /// <summary>Creates a kingdom with the player's clan as its ruler, under a default name. False, with a reason, if it can't.</summary>
        bool FoundRealm(out string realmName, out string reason);

        /// <summary>Asks the player to name the realm they just founded. Does nothing where there is no game.</summary>
        void AskRealmName();

        /// <summary>
        /// Gives up the throne if the player has one, leaves the kingdom, and gives away any town or castle still held:
        /// to <paramref name="successorId"/> (who takes the throne too) or, with none, to the realm's lords.
        /// <paramref name="fiefsGiven"/> counts the towns and castles given away after leaving. False, with a reason, if it can't.
        /// </summary>
        bool LeaveRealm(string? successorId, out int fiefsGiven, out string reason);

        /// <summary>Who could take the realm: companions, grown family, former rulers of fallen kingdoms and a new house.</summary>
        IReadOnlyList<RealmSuccessor> Successors();

        /// <summary>
        /// Puts the "Who takes the realm?" dilemma up for the player (<see cref="RealmHeirEvent"/>). Each of its options
        /// abandons the realm itself, so nothing comes back here. False, with a reason, if it can't be shown; does nothing
        /// where there is no game.
        /// </summary>
        bool AskSuccessor(IReadOnlyList<RealmSuccessor> options, out string reason);

        /// <summary>The kingdom the player's clan is in (as a mercenary, a vassal or a ruler), or null.</summary>
        string? KingdomId { get; }

        /// <summary>Every kingdom that still stands and isn't the player's own realm, with its ruler.</summary>
        IReadOnlyList<KingdomOption> Kingdoms { get; }

        /// <summary>
        /// Swears the player's clan to the kingdom this hero rules, as a vassal: ends any mercenary service, leaves any
        /// other kingdom, and gives the game's vassal rewards (influence, relation with the ruler, troops and equipment).
        /// <paramref name="realmName"/> is the kingdom's name. False, with a reason, if it can't.
        /// </summary>
        bool SwearFealty(string rulerId, out string realmName, out string reason);
    }
}
