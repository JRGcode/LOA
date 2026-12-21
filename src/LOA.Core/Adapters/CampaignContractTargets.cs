using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using LOA.Services.Spawning;
using LOA.Systems.Contracts;
using SandBox.Missions.MissionLogics.Towns;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.ModuleManager;
using TaleWorlds.Core;
using System.Runtime.CompilerServices;
using TaleWorlds.MountAndBlade;

namespace LOA.Adapters
{
    internal static class WarSails
    {
        public static bool Active => ModuleHelper.IsModuleActive("NavalDLC");
    }

    internal sealed partial class CampaignContracts : IContractFieldTargets
    {
        private const float PirateRange = 80f;
#if GAME_1_4
        // 1.4.x has no IsTalkedWithPrisoner; it is the opposite of the private first-phase flag.
        private static readonly System.Reflection.FieldInfo FirstPhase =
            AccessTools.Field(typeof(PrisonBreakMissionController), "_isFirstPhase");
#endif
        private static readonly System.Reflection.FieldInfo PrisonerCharacter =
            AccessTools.Field(typeof(PrisonBreakMissionController), "_prisonerCharacter");

        public bool VillaTutorialAvailable => HasVillaContent();

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool HasVillaContent() => HostageVillaMission.Available;

        public bool NavalContractsAvailable => WarSails.Active;

        public bool HasBoat => WarSails.Active && MobileParty.MainParty?.Ships.Count > 0;

        public string? PirateNear(string townId, IReadOnlyCollection<string> excluded)
        {
            var port = FindSettlement(townId);
            if (!WarSails.Active || port?.HasPort != true)
            {
                return null;
            }

            var coast = ToPoint(port.PortPosition);
            return MobileParty.All.Where(IsPirate).Where(p => p.MapEvent == null && !excluded.Contains(p.StringId))
                .Select(p => (Party: p, Distance: ToPoint(p.Position).DistanceTo(coast)))
                .Where(p => p.Distance <= PirateRange).OrderBy(p => p.Distance)
                .ThenBy(p => p.Party.StringId, StringComparer.Ordinal).FirstOrDefault().Party?.StringId;
        }

        public bool CanHuntPirate(string partyId) => WarSails.Active && MobileParty.All.Any(p => p.StringId == partyId && IsPirate(p));

        // A bounty names a party that is already on the map: a bandit or deserter party out on the road, not one holed up in
        // a hideout or at sea. The party has to be big enough for the contract's tier and not far larger than the player's own,
        // and deserters come first because the game spawns many of them and their men are a mix of cultures and tiers.
        private const float BountyRange = 100f;

        public string? BountyPartyNear(string townId, int tier, IReadOnlyCollection<string> excluded)
        {
            var town = FindSettlement(townId);
            if (town == null)
            {
                return null;
            }

            var origin = ToPoint(town.GatePosition);
            var smallest = 5 * Math.Max(1, tier);
            var largest = Math.Max(30, (MobileParty.MainParty?.MemberRoster?.TotalManCount ?? 0) * 2);
            return MobileParty.All.Where(IsBountyParty)
                .Where(p => p.MapEvent == null && !excluded.Contains(p.StringId)
                    && p.MemberRoster.TotalManCount >= smallest && p.MemberRoster.TotalManCount <= largest)
                .Select(p => (Party: p, Distance: ToPoint(p.Position).DistanceTo(origin)))
                .Where(p => p.Distance <= BountyRange)
                .OrderBy(p => p.Party.ActualClan?.StringId == "deserters" ? 0 : 1)
                .ThenBy(p => p.Distance).ThenBy(p => p.Party.StringId, StringComparer.Ordinal).FirstOrDefault().Party?.StringId;
        }

        public bool CanHuntParty(string partyId) => MobileParty.All.Any(p => p.StringId == partyId && IsBountyParty(p));

        private static bool IsBountyParty(MobileParty p) => p.IsActive && p.IsBandit && !p.IsBanditBossParty
            && p.Ships.Count == 0 && p.CurrentSettlement == null && p.MemberRoster.TotalManCount > 0;

        internal static MobileParty? FindFieldParty(string id) => MobileParty.All.FirstOrDefault(p => p.StringId == id);

        private static bool IsPirate(MobileParty p) => p.IsActive && p.IsBandit && p.Ships.Count > 0;

        public IReadOnlyList<(string Keep, string Prisoner)> CaptivesNear(string originId)
        {
            var origin = FindSettlement(originId);
            if (origin == null || PrisonerCharacter == null)
            {
                return Array.Empty<(string Keep, string Prisoner)>();
            }

            return Settlement.All.Where(s => s.IsFortification && !s.IsUnderSiege && s != origin
                    && Campaign.Current.Models.PrisonBreakModel.CanPlayerStagePrisonBreak(s))
                .OrderBy(s => ToPoint(s.GatePosition).DistanceTo(ToPoint(origin.GatePosition)))
                .Take(8).SelectMany(s => Hero.AllAliveHeroes.Where(h => h.IsPrisoner && !h.IsChild && h.CurrentSettlement == s
                    && HeldInKeep(h, s)).Select(h => (s.StringId, h.StringId))).ToList();
        }

        public bool CaptiveHeld(string keepId, string prisonerId) =>
            FindSettlement(keepId) is Settlement keep && FindHero(prisonerId) is Hero prisoner && HeldInKeep(prisoner, keep);

        private static bool HeldInKeep(Hero prisoner, Settlement keep)
        {
            var captor = prisoner.PartyBelongedToAsPrisoner;
            return prisoner.IsAlive && prisoner.IsPrisoner && captor != null
                && (captor == keep.Party || captor.MobileParty == keep.Town?.GarrisonParty && captor.IsMobile);
        }

        internal static (string? Prisoner, bool Contacted) PrisonBreak(IMission mission)
        {
            var controller = (mission as Mission)?.GetMissionBehavior<PrisonBreakMissionController>();
            return controller == null ? (null, false) : ((PrisonerCharacter?.GetValue(controller) as CharacterObject)?.HeroObject?.StringId,
#if GAME_1_4
                !((FirstPhase?.GetValue(controller) as bool?) ?? true));
#else
                controller.IsTalkedWithPrisoner);
#endif
        }
    }
}
