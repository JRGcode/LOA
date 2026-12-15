using System;
using LOA.Services;

namespace LOA.Integration.Settings
{
    /// <summary>
    /// Reads the live MCM values each time, so changes in Mod Options apply at once. If MCM can't be read
    /// (not loaded yet, or broken), it logs once and uses the defaults, so LOA never throws into the game.
    /// </summary>
    internal sealed class McmSettingsSource : ILoaSettings
    {
        private static readonly DefaultLoaSettings Defaults = new DefaultLoaSettings();
        private bool _loggedFailure;

        public bool RecruitmentLockdown => Current.RecruitmentLockdown;

        public bool LockdownIncludesPrisoners => Current.LockdownIncludesPrisoners;

        public bool LoadContentPacks => Current.LoadContentPacks;

        public bool CalradiaContent => Current.CalradiaContent;

        public bool BandsEnabled => Current.BandsEnabled;

        public bool CampScreenEnabled => Current.CampScreenEnabled;

        public bool OfficersEnabled => Current.OfficersEnabled;

        public bool CampMapButtonEnabled => Current.CampMapButtonEnabled;

        public bool ProvisionsEnabled => Current.ProvisionsEnabled;

        public bool AdventurerWagesOff => Current.AdventurerWagesOff;

        public bool CampEnabled => Current.CampEnabled;

        public bool SpawnerEnabled => Current.SpawnerEnabled;

        public bool ContractsEnabled => Current.ContractsEnabled;

        public bool ContractMapIcons => Current.ContractMapIcons;

        /// <summary>
        /// Always on. LOA's own contracts name no reward table, so the pick pop-up only comes for a content pack's
        /// contract that names one; the Mod Options switch for it was removed in batch 5.
        /// </summary>
        public bool RewardPicksEnabled => true;

        public bool ArtifactsEnabled => Current.ArtifactsEnabled;
        public bool ArtifactCommissionsEnabled => Current.ArtifactCommissionsEnabled;

        public bool TraitBonusesEnabled => Current.TraitBonusesEnabled;

        public bool EventsEnabled => Current.EventsEnabled;

        public bool VanillaIncidentsInLoa => Current.VanillaIncidentsInLoa;

        public float EventFrequency => Current.EventFrequency;

        public bool DecisionsEnabled => Current.DecisionsEnabled;

        public bool ChainsEnabled => Current.ChainsEnabled;

        public bool IntrigueEnabled => Current.IntrigueEnabled;

        public bool StartsEnabled => Current.StartsEnabled;

        public bool LandingEnabled => Current.LandingEnabled;

        public bool HeirsEnabled => Current.HeirsEnabled;

        public bool RestorationEnabled => Current.RestorationEnabled;

        public bool NpcAdventurersEnabled => Current.NpcAdventurersEnabled;

        public int NpcAdventurerCap => Current.NpcAdventurerCap;

        public float ContractStrength => Current.ContractStrength;

        public int ContractVisitDays => Current.ContractVisitDays;

        public bool ActivitiesEnabled => Current.ActivitiesEnabled;

        public bool HuntEnabled => Current.HuntEnabled;

        public int ActivityDilemmas => Current.ActivityDilemmas;


        public bool ContractPartyColours => Current.ContractPartyColours;

        private ILoaSettings Current
        {
            get
            {
                try
                {
                    return (ILoaSettings?)LoaMcmSettings.Instance ?? Defaults;
                }
                catch (Exception ex)
                {
                    if (!_loggedFailure)
                    {
                        _loggedFailure = true;
                        LoaLog.Warn("Settings", $"Could not read MCM settings, using defaults: {ex.Message}");
                    }

                    return Defaults;
                }
            }
        }
    }
}
