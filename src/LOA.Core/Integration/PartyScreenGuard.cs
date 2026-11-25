using System;
using System.Reflection;
using HarmonyLib;
using LOA.Services;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using CampaignPartyState = TaleWorlds.CampaignSystem.GameState.PartyState;
using CoreGameState = TaleWorlds.Core.GameState;

namespace LOA.Integration
{
    /// <summary>
    /// Bands, not experience, decide an adventurer's troops, so troop upgrades are switched off in the party
    /// screen while bands shape the player's party. Troops still earn experience; with Bands switched off or
    /// for a non-adventurer, upgrades work as normal.
    ///
    /// No game model can do this: the party screen offers an upgrade once a troop has the experience
    /// (PartyCharacterVM.InitializeUpgrades reads PartyTroopUpgradeModel only for bandit troops). Instead it uses
    /// vanilla's own "Troop upgrades are currently disabled" mode, PartyScreenLogic.IsTroopUpgradesDisabled,
    /// which vanilla sets for some screens. Its setter is private, so this listens for the PartyState being
    /// pushed and sets it before the screen is built (GameStateManager.OnPushState calls listeners before
    /// HandleInitialize and HandleActivate). The AI upgrader skips the main party (PartyUpgraderCampaignBehavior
    /// .UpgradeReadyTroops), so the party screen is the only way the player's troops upgrade.
    /// Checked against refs/1.5.7: IGameStateManagerListener, GameStateManager.RegisterListener and OnPushState,
    /// PartyState.PartyScreenLogic, PartyScreenLogic.IsTroopUpgradesDisabled and RightOwnerParty,
    /// PartyScreenHelper (which sets the logic on the state before PushState).
    /// If the setter is missing in another game version, this logs once and upgrades stay vanilla.
    /// </summary>
    internal sealed class PartyScreenGuard : IGameStateManagerListener
    {
        private const string SystemName = "Bands";
        private static readonly MethodInfo? DisableSetter = AccessTools.PropertySetter(typeof(PartyScreenLogic), nameof(PartyScreenLogic.IsTroopUpgradesDisabled));
        private bool _loggedFailure;

        /// <summary>Starts listening to this game's state changes. Logs and does nothing if the game has changed.</summary>
        public static void Register(Game game)
        {
            if (DisableSetter == null)
            {
                LoaLog.Warn(SystemName, "PartyScreenLogic.IsTroopUpgradesDisabled has no setter in this game version; troop upgrades stay open for adventurers");
                return;
            }

            game.GameStateManager?.RegisterListener(new PartyScreenGuard());
        }

        public void OnPushState(CoreGameState gameState, bool isTopGameState)
        {
            try
            {
                if (gameState is CampaignPartyState { PartyScreenLogic: { } logic }
                    && !logic.IsTroopUpgradesDisabled
                    && logic.RightOwnerParty == PartyBase.MainParty
                    && Upkeep.BandsShapePlayer())
                {
                    DisableSetter!.Invoke(logic, new object[] { true });
                }
            }
            catch (Exception ex)
            {
                if (!_loggedFailure)
                {
                    _loggedFailure = true;
                    LoaLog.Error(SystemName, "Failed to switch off troop upgrades in the party screen", ex);
                }
            }
        }

        public void OnCreateState(CoreGameState gameState)
        {
        }

        public void OnPopState(CoreGameState gameState)
        {
        }

        public void OnCleanStates()
        {
        }

        public void OnSavedGameLoadFinished()
        {
        }
    }
}
