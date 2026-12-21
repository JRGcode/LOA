using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Extensions;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;

namespace LOA.Adapters
{
    /// <summary>
    /// Where a start begins (Phase 6): the towns the player can pick from and moving the party to one. Checked
    /// against refs/1.5.7 CampaignAdvancedStartingPlayerOptionsCampaignBehavior, whose starts set
    /// MobileParty.MainParty.Position to the town's Settlement.GatePosition, then reset the map camera
    /// (MapState.Handler.ResetCamera and TeleportCameraToMainParty) and call MemberRoster.UpdateVersion; Town.AllTowns,
    /// Settlement.Find and Campaign.AdvancedStartData with GetStartType (AdvancedStartOptionsExtensions).
    /// </summary>
    internal static class CampaignStartTowns
    {
        /// <summary>Vanilla's start scenarios that place the party themselves (SandBoxStartOptionsProvider).</summary>
        private static readonly HashSet<string> PlacingStarts = new HashSet<string> { "king", "mercenary", "vassal", "trader", "outlaw", "beggar" };

        /// <summary>The vanilla scenario chosen on the starting options screen when it placed the party, or null.</summary>
        public static string? VanillaPlacement()
        {
#if GAME_1_4
            string? type = null; // 1.4.x has no starting options screen that places the party
#else
            var type = Campaign.Current?.AdvancedStartData?.GetStartType();
#endif
            return type != null && PlacingStarts.Contains(type) ? type : null;
        }

        /// <summary>A town from an LOA id such as "town:town_S5", or null.</summary>
        public static Settlement? Find(string? townId)
        {
            if (townId == null || !townId.StartsWith("town:", System.StringComparison.Ordinal))
            {
                return null;
            }

            var settlement = Settlement.Find(townId.Substring("town:".Length));
            return settlement?.IsTown == true ? settlement : null;
        }

        /// <summary>Every town, or only those of the hero's culture, by name.</summary>
        public static IReadOnlyList<Settlement> Towns(bool heroCultureOnly)
        {
            var culture = Hero.MainHero?.Culture;
            return Town.AllTowns
                .Where(t => t?.Settlement != null && (!heroCultureOnly || t.Culture == culture))
                .Select(t => t.Settlement)
                .OrderBy(s => s.Name.ToString())
                .ToList();
        }

        public static string? HeroCultureName() => Hero.MainHero?.Culture?.Name?.ToString();

        /// <summary>The town's owner, for the list's hint: its kingdom, or its clan when it has none.</summary>
        public static string Owner(Settlement settlement)
        {
            var clan = settlement.OwnerClan;
            return clan?.Kingdom?.Name?.ToString() ?? clan?.Name?.ToString() ?? string.Empty;
        }

        /// <summary>Puts the player's party at the town's gate and brings the camera to it.</summary>
        public static void MoveTo(Settlement settlement)
        {
            var party = MobileParty.MainParty;
            party.Position = settlement.GatePosition;
            if (GameStateManager.Current?.ActiveState is MapState mapState)
            {
                mapState.Handler.ResetCamera(resetDistance: true, teleportToMainParty: true);
                mapState.Handler.TeleportCameraToMainParty();
            }

            party.MemberRoster.UpdateVersion();
        }
    }
}
