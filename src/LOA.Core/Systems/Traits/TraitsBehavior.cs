using System;
using LOA.Services;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;

namespace LOA.Systems.Traits
{
    /// <summary>
    /// Trait bonuses in game (C23). Puts the bonuses for the player's trait levels into the modifier service when a
    /// session starts (after ModifierBehavior has restored the saved modifiers, so it is registered after it), when a
    /// trait level changes, and once a day, which also picks up loa.reload and the MCM switch. Nothing is saved: the
    /// bonuses are worked out from the traits each time. Checked in refs/1.5.7: CampaignEvents.cs
    /// (OnSessionLaunchedEvent, DailyTickEvent, PlayerTraitChangedEvent as IMbEvent&lt;TraitObject, int&gt;).
    /// Nothing here throws into the game.
    /// </summary>
    internal sealed class TraitsBehavior : CampaignBehaviorBase
    {
        public const string SystemName = "Traits";

        private bool _loggedFailure;

        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, _ => Refresh());
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, Refresh);
            CampaignEvents.PlayerTraitChangedEvent.AddNonSerializedListener(this, OnPlayerTraitChanged);
        }

        public override void SyncData(IDataStore dataStore)
        {
            // Nothing saved: the bonuses come from the traits, which the game saves.
        }

        /// <summary>
        /// Puts the trait bonuses in when trait bonuses are on, or takes them out when off. Returns the number of
        /// modifiers in effect, or -1 when LOA isn't ready. Also called by the console commands.
        /// </summary>
        public static int Reapply()
        {
            var service = LoaServices.TraitBonusesOrNull;
            if (service == null)
            {
                return -1;
            }

            if (!LoaServices.Settings.TraitBonusesEnabled)
            {
                service.Clear();
                return 0;
            }

            return service.Apply();
        }

        private void OnPlayerTraitChanged(TraitObject trait, int previousLevel) => Refresh();

        private void Refresh()
        {
            try
            {
                Reapply();
            }
            catch (Exception ex)
            {
                if (!_loggedFailure)
                {
                    _loggedFailure = true;
                    LoaLog.Error(SystemName, "Failed to apply trait bonuses", ex);
                }
            }
        }
    }
}
