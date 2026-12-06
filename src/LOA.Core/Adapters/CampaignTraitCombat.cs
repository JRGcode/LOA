using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;

namespace LOA.Adapters
{
    /// <summary>Campaign battle context from MapEvent, MapEventSide and PartyBase in refs/1.5.7.</summary>
    internal static class CampaignTraitCombat
    {
        internal static bool Commands(MapEvent? battle, BattleSideEnum side) =>
            battle != null && PartyBase.MainParty != null && battle.GetMapEventSide(side)?.LeaderParty == PartyBase.MainParty;

        internal static string? Terrain => LoaServices.IsReady ? LoaServices.PlayerParty?.Terrain : null;

        internal static bool Rough(string? terrain) => terrain == "forest" || terrain == "mountain" || terrain == "hills";

        internal static bool IsMixed()
        {
            var roster = MobileParty.MainParty?.MemberRoster;
            if (roster == null)
            {
                return false;
            }

            var groups = roster.GetTroopRoster().Where(t => !t.Character.IsHero)
                .GroupBy(t => (t.Character.IsMounted, t.Character.IsRanged))
                .Select(g => g.Sum(t => t.Number)).ToArray();
            return groups.Count(n => n > 0 && n * 5 >= groups.Sum()) >= 2;
        }

        internal static bool DefendsCulturalSettlement(MapEvent? battle) =>
            Commands(battle, BattleSideEnum.Defender) && Hero.MainHero?.Culture is { } culture
            && battle?.MapEventSettlement?.Culture == culture;

        internal static bool IsProtectionBattle(MapEvent? battle)
        {
            if (battle == null || !Commands(battle, battle.PlayerSide))
            {
                return false;
            }

            var parties = battle.AttackerSide.Parties.Concat(battle.DefenderSide.Parties)
                .Select(p => p.Party.MobileParty?.StringId).ToArray();
            return LoaServices.ContractState.Active.Any(c =>
                (LoaServices.Content?.Contracts.Find(c.TemplateId)?.Type is ContractType.Escort or ContractType.Vip)
                && !LoaServices.Contracts.IsCriminalWork(c) && c.PartyIds.Any(parties.Contains));
        }

        internal static float RegularDamageFactor(CharacterObject troop, MapEvent? battle)
        {
            if (battle == null)
            {
                return 1f;
            }

            var mods = LoaServices.Modifiers;
            var terrain = Terrain;
            var bonus = 0f;
            if (troop.Culture == Hero.MainHero?.Culture && DefendsCulturalSettlement(battle))
            {
                bonus += mods.Calculate(StatKeys.CulturalDefenceDamage).PercentTotal;
            }

            if (terrain == "fording" && Commands(battle, battle.PlayerSide))
            {
                bonus += mods.Calculate(StatKeys.FordDamage).PercentTotal;
            }

            if (battle.IsFieldBattle && Rough(terrain) && Commands(battle, BattleSideEnum.Attacker))
            {
                var mixed = mods.Calculate(StatKeys.RoughMixedDamage).PercentTotal;
                if (mixed != 0f && IsMixed())
                {
                    bonus += mixed;
                }
            }

            return 1f + bonus;
        }
    }
}
