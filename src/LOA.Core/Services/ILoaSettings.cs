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

        /// <summary>Bands and the mercenary market. Off hides the market and LOA's band bookkeeping, and reopens tavern mercenaries.</summary>
        bool BandsEnabled { get; }
    }

    /// <summary>The design's defaults: full lockdown.</summary>
    public sealed class DefaultLoaSettings : ILoaSettings
    {
        public bool RecruitmentLockdown { get; set; } = true;

        public bool LockdownIncludesPrisoners { get; set; } = true;

        public bool LoadContentPacks { get; set; } = true;

        public bool BandsEnabled { get; set; } = true;
    }
}
