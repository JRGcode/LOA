namespace LOA.Services
{
    /// <summary>
    /// The user-facing switches, as LOA's logic reads them. The MCM settings class sits behind this in game;
    /// tests and a missing MCM use <see cref="DefaultLoaSettings"/>.
    /// </summary>
    public interface ILoaSettings
    {
        /// <summary>Close free troop sources for adventurer clans. Off restores vanilla recruitment.</summary>
        bool RecruitmentLockdown { get; }

        /// <summary>With the lockdown on, also stop adventurers recruiting prisoners. Off is the "volunteers only" mode.</summary>
        bool LockdownIncludesPrisoners { get; }

        /// <summary>Load LOA content packs from other modules. Off loads only LOA's own content.</summary>
        bool LoadContentPacks { get; }

        /// <summary>Content tagged setting="calradia". Off drops it, for a total conversion with its own world.</summary>
        bool CalradiaContent { get; }

        /// <summary>Bands and camp recruitment. Off closes the camp, hides LOA's band bookkeeping and reopens tavern mercenaries.</summary>
        bool BandsEnabled { get; }

        /// <summary>U01: the camp menu offers the Gauntlet camp and bands screen. Off leaves only the menu's own lists.</summary>
        bool CampScreenEnabled { get; }

        /// <summary>Batch 5: a Camp button just before the last map bar button, with an alert. Off, it isn't added when the map next opens.</summary>
        bool CampMapButtonEnabled { get; }

        /// <summary>U01: camp officer posts give their bonuses. Off keeps who holds each post but stops the bonuses.</summary>
        bool OfficersEnabled { get; }

        /// <summary>Provisions replace food for the adventurer's party. Off brings vanilla food back; the stockpile is kept.</summary>
        bool ProvisionsEnabled { get; }

        /// <summary>The adventurer's party pays no daily troop wages. Off restores vanilla wages.</summary>
        bool AdventurerWagesOff { get; }

        /// <summary>Camp upgrades and the company purpose. Off removes their bonuses and hides them from the camp; what was built is kept.</summary>
        bool CampEnabled { get; }

        /// <summary>The PartySpawner puts contract and event parties on the map. Off removes every spawned party and spawns no more.</summary>
        bool SpawnerEnabled { get; }

        /// <summary>The town contract board and contracts. Off cancels every contract with no penalty and hides the board; Prestige earned is kept.</summary>
        bool ContractsEnabled { get; }

        /// <summary>C09: big icons above towns that have contract work on offer. Off hides them; the boards still work.</summary>
        bool ContractMapIcons { get; }

        /// <summary>C11: a finished contract offers a pick of three rewards. Off pays only the base gold and Prestige; picks already offered wait.</summary>
        bool RewardPicksEnabled { get; }

        /// <summary>Parties LOA spawned get their own nameplate colour on the map: gold when friendly, violet when hostile. Off keeps the game's colours.</summary>
        bool ContractPartyColours { get; }

        /// <summary>C12: artifacts, their slots, wear and repairs. Off takes their bonuses and fame away; artifacts held are kept.</summary>
        bool ArtifactsEnabled { get; }
        bool ArtifactCommissionsEnabled { get; }

        /// <summary>C23: bonuses from the player's personality traits. Off takes them away; the traits are kept.</summary>
        bool TraitBonusesEnabled { get; }

        /// <summary>C15: random events on the map. Off stops new random events; chain events and follow-ups still come.</summary>
        bool EventsEnabled { get; }

        /// <summary>Show the game's own map incidents (the popups on leaving a town, after a battle, at sea) in LOA's event window instead. Off leaves the game's popup.</summary>
        bool VanillaIncidentsInLoa { get; }

        /// <summary>C15: how often random events try to fire, 0 to 3 times the normal rate.</summary>
        float EventFrequency { get; }

        /// <summary>C16: the Decisions tab in the camp screen. Off hides it.</summary>
        bool DecisionsEnabled { get; }

        /// <summary>C17: story chains. Off stops new chains from starting; chains under way pause until it is back on.</summary>
        bool ChainsEnabled { get; }

        /// <summary>C21: secrets and favours, and LOA's dialogues. Off hides the Intrigue tab; favours already owed wait.</summary>
        bool IntrigueEnabled { get; }

        /// <summary>Phase 6: LOA's start screen on the main menu. Off hides the menu entry.</summary>
        bool StartsEnabled { get; }

        /// <summary>C24: founding and abandoning a realm. Off hides the realm decisions and stops landing following fiefs; the clan stays as it is.</summary>
        bool LandingEnabled { get; }

        /// <summary>Batch 6: naming an heir from the camp, who inherits the camp when the player dies. Off hides the decision and leaves the game's own heir choice as it is.</summary>
        bool HeirsEnabled { get; }

        /// <summary>Batch 6: each culture's decisions to take up its fallen realm's cause and restore it. Off hides them.</summary>
        bool RestorationEnabled { get; }

        /// <summary>C25: NPC adventurer companies that take contracts, travel and can be hired. Off stops new companies and freezes the ones there are.</summary>
        bool NpcAdventurersEnabled { get; }

        /// <summary>C25: the most NPC adventurer companies on the map at once.</summary>
        int NpcAdventurerCap { get; }

        /// <summary>How many times more men contract enemies bring. 1 is the content's own numbers.</summary>
        float ContractStrength { get; }

        /// <summary>Days away from a town before entering it posts new contracts there and nearby. 0 posts on every visit.</summary>
        int ContractVisitDays { get; }

        /// <summary>Activities: outings planned from the camp's Decisions tab. Off hides them and ends a run under way.</summary>
        bool ActivitiesEnabled { get; }

        /// <summary>Activities: the hunt. Off hides it and ends a hunt under way.</summary>
        bool HuntEnabled { get; }

        /// <summary>Activities: how many dilemmas a run draws, 5 to 8. The extra ones go to the activity's stretch phases.</summary>
        int ActivityDilemmas { get; }
    }

    /// <summary>The design's defaults: full lockdown.</summary>
    public sealed class DefaultLoaSettings : ILoaSettings
    {
        public bool RecruitmentLockdown { get; set; } = true;

        public bool LockdownIncludesPrisoners { get; set; } = true;

        public bool LoadContentPacks { get; set; } = true;

        public bool CalradiaContent { get; set; } = true;

        public bool BandsEnabled { get; set; } = true;

        public bool CampScreenEnabled { get; set; } = true;

        public bool CampMapButtonEnabled { get; set; } = true;

        public bool OfficersEnabled { get; set; } = true;

        public bool ProvisionsEnabled { get; set; } = true;

        public bool AdventurerWagesOff { get; set; } = true;

        public bool CampEnabled { get; set; } = true;

        public bool SpawnerEnabled { get; set; } = true;

        public bool ContractsEnabled { get; set; } = true;

        public bool ContractMapIcons { get; set; } = true;

        public bool RewardPicksEnabled { get; set; } = true;

        public bool ContractPartyColours { get; set; } = true;

        public bool ArtifactsEnabled { get; set; } = true;
        public bool ArtifactCommissionsEnabled { get; set; } = true;

        public bool TraitBonusesEnabled { get; set; } = true;

        public bool EventsEnabled { get; set; } = true;

        public bool VanillaIncidentsInLoa { get; set; }

        public float EventFrequency { get; set; } = 1f;

        public bool DecisionsEnabled { get; set; } = true;

        public bool ChainsEnabled { get; set; } = true;

        public bool IntrigueEnabled { get; set; } = true;

        public bool StartsEnabled { get; set; } = true;

        public bool LandingEnabled { get; set; } = true;

        public bool HeirsEnabled { get; set; } = true;

        public bool RestorationEnabled { get; set; } = true;

        public bool NpcAdventurersEnabled { get; set; } = true;

        public int NpcAdventurerCap { get; set; } = 15;

        public float ContractStrength { get; set; } = 1.75f;

        public int ContractVisitDays { get; set; } = 15;

        public bool ActivitiesEnabled { get; set; } = true;

        public bool HuntEnabled { get; set; } = true;

        public int ActivityDilemmas { get; set; } = 5;
    }
}
