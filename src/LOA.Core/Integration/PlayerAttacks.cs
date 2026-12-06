using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Systems.Events;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.Party;

namespace LOA.Integration
{
    /// <summary>
    /// Spawned parties that must fall on the player at once (a failed travel dilemma), so they can't be outrun on the
    /// map. A dilemma's effects run while its window is open, so the attack waits for the map to be free and the player
    /// to be on open ground, then starts through EncounterManager.StartPartyEncounter, as vanilla issues do (for example
    /// LesserNobleRevoltIssueBehavior; checked in refs/1.5.7 EncounterManager.cs and PlayerEncounter.cs). An attack that
    /// can't start within <see cref="MaxWaitDays"/> is dropped; the party still hunts the player.
    /// </summary>
    internal static class PlayerAttacks
    {
        private const double MaxWaitDays = 2d;
        private const float CheckSeconds = 0.5f;

        private static readonly List<(string PartyId, double Day)> Queue = new List<(string, double)>();
        private static Campaign? _campaign;
        private static float _sinceCheck;

        /// <summary>Queues an attack by the party on the player. False when there is no campaign.</summary>
        public static bool Add(string partyId)
        {
            if (Campaign.Current == null || string.IsNullOrEmpty(partyId))
            {
                return false;
            }

            Reset();
            Queue.Add((partyId, CampaignTime.Now.ToDays));
            return true;
        }

        public static void Tick(float dt)
        {
            _sinceCheck += dt;
            if (Queue.Count == 0 || _sinceCheck < CheckSeconds)
            {
                return;
            }

            _sinceCheck = 0f;
            try
            {
                Reset();
                TryStart();
            }
            catch (Exception ex)
            {
                Queue.Clear();
                LoaLog.Error("Spawning", "Failed to start a dilemma attack; dropped the waiting attacks", ex);
            }
        }

        // A new or loaded campaign drops attacks queued in another one.
        private static void Reset()
        {
            if (!ReferenceEquals(_campaign, Campaign.Current))
            {
                Queue.Clear();
                _campaign = Campaign.Current;
            }
        }

        private static void TryStart()
        {
            if (Queue.Count == 0 || Campaign.Current == null)
            {
                return;
            }

            var now = CampaignTime.Now.ToDays;
            Queue.RemoveAll(q => now - q.Day > MaxWaitDays);
            var main = MobileParty.MainParty;
            if (Queue.Count == 0 || main == null || main.CurrentSettlement != null || PlayerEncounter.Current != null
                || !EventsBehavior.CanShow(out _))
            {
                return;
            }

            var (partyId, _) = Queue[0];
            Queue.RemoveAt(0);
            var enemy = MobileParty.All.FirstOrDefault(p => p != null && p.IsActive && p.StringId == partyId);
            if (enemy == null || enemy.MapEvent != null || enemy.CurrentSettlement != null)
            {
                LoaLog.Info("Spawning", $"Dilemma attack by {partyId} dropped: the party is gone or busy");
                return;
            }

            LoaLog.Info("Spawning", $"{partyId} falls on the player");
            EncounterManager.StartPartyEncounter(enemy.Party, main.Party);
        }
    }
}
