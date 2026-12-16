using System.Collections.Generic;
using LOA.Services.Content;
using LOA.Services.Spawning;

namespace LOA.Systems.Contracts
{
    /// <summary>
    /// The game behind contracts: towns, notables, villages, relations and gold. The campaign version is
    /// Adapters/CampaignContracts. Tests use a fake. Ids are the game's string ids, without prefixes.
    /// </summary>
    public interface IContractPatronCulture
    {
        string? LordCulture(string heroId);
    }

    public interface IContractCultureRoutes
    {
        string? TownCulture(string townId);
        string? PlayerSettlementId { get; }
    }

    public interface IContractVillageRaids
    {
        bool BeginRaid(string villageId, string partyId);
        void EndRaid(string villageId, string? partyId, bool looted);
        /// <summary>The healthy militia and garrison that would stand against a raid on the village.</summary>
        int VillageDefenders(string villageId);
    }

    public interface IContractFieldTargets
    {
        bool VillaTutorialAvailable { get; }
        bool NavalContractsAvailable { get; }
        bool HasBoat { get; }
        string? PirateNear(string townId, IReadOnlyCollection<string> excluded);
        bool CanHuntPirate(string partyId);

        /// <summary>A bandit or deserter party on the map near the town for a bounty, big enough for the tier, or null. Skips the excluded ids.</summary>
        string? BountyPartyNear(string townId, int tier, IReadOnlyCollection<string> excluded);

        /// <summary>Whether the party is still on the map and still a bandit or deserter party a bounty can name.</summary>
        bool CanHuntParty(string partyId);
        IReadOnlyList<(string Keep, string Prisoner)> CaptivesNear(string originId);
        bool CaptiveHeld(string keepId, string prisonerId);
    }

    /// <summary>Which towns are holding a tournament.</summary>
    public interface IContractTournaments
    {
        bool HasTournament(string townId);
    }

    public interface IContractWorld
    {
        bool IsTown(string settlementId);

        /// <summary>The town's living notables, in a stable order.</summary>
        IReadOnlyList<string> TownNotables(string townId);

        /// <summary>The villages bound to the town that aren't raided or looted now.</summary>
        IReadOnlyList<string> TownVillages(string townId);
        IReadOnlyList<string> TownCastles(string townId);

        bool HeroAlive(string heroId);

        /// <summary>The hero's relation with the player, -100 to 100.</summary>
        int RelationWithPlayer(string heroId);

        void ChangeRelationWithPlayer(string heroId, int change);

        /// <summary>The player clan's renown.</summary>
        float PlayerRenown { get; }

        /// <summary>Everyone in the player's party, heroes and wounded included.</summary>
        int PlayerPartySize { get; }

        void GivePlayerGold(int amount);

        /// <summary>Adds clan renown to the player, with the game's own notification. Nothing for 0 or less.</summary>
        void GivePlayerRenown(int amount);

        /// <summary>The settlement's gate, or null if there is no such settlement.</summary>
        MapPoint? SettlementPosition(string settlementId);

        /// <summary>Every town on the map, in a stable order (C08).</summary>
        IReadOnlyList<string> AllTowns();

        /// <summary>
        /// The leader of the clan that owns the town, if they can give work: alive, not the player, not a
        /// prisoner and not at war with the player. Null otherwise.
        /// </summary>
        string? TownLord(string townId);

        /// <summary>
        /// Leaders of other clans whose home is the town and who can give work there, wherever they are on the map:
        /// alive, not the player, not a prisoner, in a kingdom and not at war with the player. Not the town's owner.
        /// </summary>
        IReadOnlyList<string> TownHomeLords(string townId);

        /// <summary>
        /// The other lords and ladies of the clan that owns the town, besides its leader (<see cref="TownLord"/>): alive,
        /// grown, free, not the player, and not at war with the player. Empty when the leader can't give work there.
        /// </summary>
        IReadOnlyList<string> TownOwnerClanLords(string townId);

        /// <summary>True if the hero is a lord (a clan member), not a notable.</summary>
        bool IsLord(string heroId);

        /// <summary>A notable's power, 0 or more. 0 for anyone else.</summary>
        float HeroPower(string heroId);

        /// <summary>
        /// Batch 3: true for a notable who gives criminal work: a gang leader, or a notable who is devious or cruel
        /// (Honor or Mercy below 0).
        /// </summary>
        bool IsCriminal(string heroId);

        /// <summary>Applies crime to the faction that governs the posting town.</summary>
        bool AddCrimeAtTown(string townId, float amount);

        /// <summary>The gold of the hero's clan (its leader's purse). 0 if there is none.</summary>
        int ClanGold(string heroId);

        /// <summary>True if the game has the item, by its string id without "item:".</summary>
        bool ItemExists(string itemId);

        /// <summary>How many of the item the player's party carries.</summary>
        int PlayerItemCount(string itemId);

        /// <summary>Puts that many of an item in the player's inventory. False if the game has no such item.</summary>
        bool GivePlayerItems(string itemId, int amount);

        /// <summary>Takes the items from the player's party. False, taking nothing, if they don't have that many.</summary>
        bool TakePlayerItems(string itemId, int amount);

        /// <summary>The player's party on the map, or null (C10).</summary>
        MapPoint? PlayerPosition { get; }

        /// <summary>The party's position on the map, or null if it is gone (C10).</summary>
        MapPoint? PartyPosition(string partyId);

        /// <summary>Where the hero is on the map, or null if the game doesn't know (C10).</summary>
        MapPoint? HeroPosition(string heroId);

        /// <summary>The nearest town, castle or village to the point, or null (C10).</summary>
        string? NearestSettlement(MapPoint point);

        /// <summary>True if the settlement's faction is at war with the player's (C10).</summary>
        bool HostileToPlayer(string settlementId);

        /// <summary>Distance over land between towns that can trade with each other, or null if no route is available.</summary>
        float? LandRouteDistance(string fromTownId, string toTownId);

        /// <summary>
        /// Lords a missive can go to (C10): living, free, adult leaders of noble clans that aren't the player's clan
        /// or at war with it, in a stable order.
        /// </summary>
        IReadOnlyList<string> MissiveRecipients();

        /// <summary>Hideouts with bandits in them now, by settlement id, in a stable order (clear_hideout).</summary>
        IReadOnlyList<string> InfestedHideouts();

        bool HideoutInfested(string hideoutId);

        /// <summary>Shows the hideout on the map and tracks it, as spotting it would.</summary>
        void RevealHideout(string hideoutId);

        /// <summary>
        /// Kingdoms at war with the town's faction (war contracts): not eliminated and not the player's own kingdom,
        /// in a stable order.
        /// </summary>
        IReadOnlyList<string> TownEnemies(string townId);

        /// <summary>True if the town's faction is at war with the kingdom.</summary>
        bool AtWar(string townId, string factionId);

        /// <summary>True if the player's clan is in a kingdom, as a vassal or a mercenary.</summary>
        bool PlayerInKingdom { get; }

        bool PlayerAtWarWith(string factionId);

        /// <summary>The player's clan declares war on the kingdom. Only for a clan outside any kingdom.</summary>
        void DeclarePlayerWar(string factionId);

        /// <summary>The player's clan makes peace with the kingdom.</summary>
        void MakePlayerPeace(string factionId);

        /// <summary>Other towns of the town's faction that aren't hostile to the player, in a stable order (transport, escort_person).</summary>
        IReadOnlyList<string> FactionTowns(string townId);

        /// <summary>
        /// Makes a townsperson of the town's culture who joins the player's party as a companion for an escort_person
        /// contract. Returns their hero id, or null if the game couldn't make one.
        /// </summary>
        string? CreateVip(string townId);

        /// <summary>True if the hero is alive, free and in the player's party.</summary>
        bool VipWithPlayer(string heroId);

        /// <summary>Takes the escorted person out of the player's clan and the game.</summary>
        void RemoveVip(string heroId);
    }

    /// <summary>
    /// The quest log behind contracts. The campaign version keeps one LoaContractQuest per contract. Closing
    /// an entry that is already closed, or was never opened, does nothing.
    /// </summary>
    public interface IContractJournal
    {
        void Open(ActiveContract contract, ContractTemplate? template);

        /// <summary>The contract's progress changed: a party was beaten.</summary>
        void Progress(ActiveContract contract);

        /// <summary>A scout report (C10): the contract's quarry was last seen near the settlement, or in that direction from it.</summary>
        void Sighted(ActiveContract contract, string settlementId, MapDirection? direction);

        void Close(ActiveContract contract, ContractOutcome outcome);

        /// <summary>The contract's title with its places and people filled in, as the player reads it (C11: a reward bonus's source).</summary>
        string Title(ActiveContract contract);

        /// <summary>The contract ids that have an open quest.</summary>
        IReadOnlyList<string> OpenIds();

        /// <summary>Closes a quest whose contract is gone, e.g. after a damaged save.</summary>
        void CloseOrphan(string contractId);
    }
}
