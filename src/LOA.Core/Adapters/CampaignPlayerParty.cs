using System;
using System.Linq;
using LOA.Services.Scripting;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace LOA.Adapters
{
    /// <summary>
    /// The player's party for events (C15). Checked against refs/1.5.7: MobileParty.cs (MainParty, CurrentSettlement,
    /// CurrentNavigationFace, IsCurrentlyAtSea, MemberRoster), IMapScene.GetFaceTerrainType, TaleWorlds.Core.TerrainType,
    /// Settlement.cs (IsTown, IsCastle, IsVillage, IsHideout) and TroopRoster.cs (TotalHealthyCount,
    /// GetCharacterAtIndex, GetElementNumber, GetElementWoundedNumber, WoundTroop).
    /// </summary>
    internal sealed class CampaignPlayerParty : IPlayerPartyWorld, ISeaPartyWorld
    {
        private static MobileParty? Party => Campaign.Current == null ? null : MobileParty.MainParty;
        public bool IsWarSailsActive => WarSails.Active;
        public bool IsAtSea => Party?.IsCurrentlyAtSea == true;

        public string? Terrain
        {
            get
            {
                var party = Party;
                if (party == null || party.IsCurrentlyAtSea || Campaign.Current?.MapSceneWrapper == null)
                {
                    return null;
                }

                return Campaign.Current.MapSceneWrapper.GetFaceTerrainType(party.CurrentNavigationFace).ToString().ToLowerInvariant();
            }
        }

        public string? SettlementId => Party?.CurrentSettlement?.StringId;

        public string? SettlementKind
        {
            get
            {
                var settlement = Party?.CurrentSettlement;
                return settlement == null ? null
                    : settlement.IsTown ? "town"
                    : settlement.IsCastle ? "castle"
                    : settlement.IsVillage ? "village"
                    : settlement.IsHideout ? "hideout"
                    : null;
            }
        }

        public float Morale => Party?.Morale ?? 50f;

        public int HealthyMen => Party?.MemberRoster?.TotalHealthyCount ?? 0;

        public int WoundTroops(float share)
        {
            var roster = Party?.MemberRoster;
            if (roster == null || share <= 0)
            {
                return 0;
            }

            var wounded = 0;
            for (var i = 0; i < roster.Count; i++)
            {
                var troop = roster.GetCharacterAtIndex(i);
                if (troop == null || troop.IsHero)
                {
                    continue;
                }

                var healthy = roster.GetElementNumber(i) - roster.GetElementWoundedNumber(i);
                var count = (int)Math.Round(healthy * Math.Min(1f, share));
                if (count > 0)
                {
                    roster.WoundTroop(troop, count);
                    wounded += count;
                }
            }

            return wounded;
        }
    }
}
