using System;
using LOA.Services;
using SandBox;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.Settlements;

namespace LOA.Adapters
{
    /// <summary>
    /// A contract's duel: the game's arena duel mission (refs/1.5.7 SandBoxMissions.OpenArenaDuelMission, as
    /// TheSpyPartyIssueQuestBehavior calls it) against the best trained troop of the town's culture. Asked for by an
    /// event and opened by EventsBehavior once the window has closed. Nothing is saved.
    /// </summary>
    internal static class DuelChallenge
    {
        private const string SystemName = "Events";
        private static (string Success, string Failure, string? Owner)? _requested;

        public static bool IsAvailable() => Hero.MainHero?.IsWounded == false && Champion() != null
            && PlayerEncounter.LocationEncounter != null
            && Settlement.CurrentSettlement is { IsTown: true, IsUnderSiege: false } town
            && town.LocationComplex?.GetLocationWithId("arena") != null;

        public static bool Request(string successEvent, string failureEvent, string? owner)
        {
            if (!IsAvailable())
            {
                return false;
            }

            _requested = (successEvent, failureEvent, owner);
            return true;
        }

        /// <summary>Opens the duel if one was asked for. True while it did.</summary>
        public static bool TryLaunch()
        {
            if (_requested is not { } request)
            {
                return false;
            }

            _requested = null;
            try
            {
                var town = Settlement.CurrentSettlement;
                var champion = Champion();
                var arena = town?.LocationComplex?.GetLocationWithId("arena");
                if (town?.Town == null || champion == null || arena == null)
                {
                    return false;
                }

                SandBoxMissions.OpenArenaDuelMission(arena.GetSceneName(town.Town.GetWallLevel()), arena, champion,
                    false, false, winner => Finish(winner == CharacterObject.PlayerCharacter, request.Success, request.Failure, request.Owner),
                    Hero.MainHero!.CharacterObject.MaxHitPoints());
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Could not open the duel", ex);
            }

            return true;
        }

        private static CharacterObject? Champion()
        {
            var troop = Settlement.CurrentSettlement?.Culture?.EliteBasicTroop;
            // Follow the elite line to its top.
            for (var step = 0; step < 6 && troop?.UpgradeTargets is { Length: > 0 } upgrades; step++)
            {
                troop = upgrades[0];
            }

            return troop;
        }

        private static void Finish(bool won, string successEvent, string failureEvent, string? owner)
        {
            var eventId = won ? successEvent : failureEvent;
            try
            {
                if (!won && Hero.MainHero is { } hero)
                {
                    // Beaten on the sand: they come to badly hurt.
                    hero.HitPoints = Math.Min(hero.HitPoints, Math.Max(1, hero.MaxHitPoints / 10));
                }

                if (!LoaServices.Events.Schedule(eventId, 0, owner, null, null, out var reason))
                {
                    LoaLog.Warn(SystemName, $"Could not queue {eventId}: {reason}");
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to settle the duel", ex);
            }
        }
    }
}
