using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services.Content;
using LOA.Services.Modifiers;

namespace LOA.Systems.Camp
{
    /// <summary>What a slot in the camp scene holds.</summary>
    public enum CampSlotKind
    {
        /// <summary>A building, built or with its first tier under way.</summary>
        Building,

        /// <summary>A free slot a new building can go in.</summary>
        Empty,

        /// <summary>A slot the central building's next tiers open.</summary>
        Locked,
    }

    /// <summary>One slot of the camp scene: its place, and what is in it.</summary>
    public sealed class CampSceneSlot
    {
        public CampSceneSlot(int index, CampSlotKind kind, CampUpgradeTemplate? upgrade, int unlockTier, float x, float y)
        {
            Index = index;
            Kind = kind;
            Upgrade = upgrade;
            UnlockTier = unlockTier;
            X = x;
            Y = y;
        }

        public int Index { get; }

        public CampSlotKind Kind { get; }

        /// <summary>The building, for <see cref="CampSlotKind.Building"/>.</summary>
        public CampUpgradeTemplate? Upgrade { get; }

        /// <summary>For a locked slot, the central building's tier that opens it; 0 if none does.</summary>
        public int UnlockTier { get; }

        /// <summary>The slot's top-left corner in the scene, in pixels (see <see cref="CampScene.Width"/>).</summary>
        public float X { get; }

        public float Y { get; }
    }

    /// <summary>
    /// U01: lays out the camp screen's scene from the camp's rules, with no game code so tests reach it. The
    /// central building sits in the middle; around it are the slots: buildings first in camp order, then free
    /// slots, then the slots the central building's later tiers open. A camp with no central building has no slot
    /// limit, so every building gets its own place, built or not.
    /// </summary>
    public static class CampScene
    {
        public const float Width = 1100f;
        public const float Height = 680f;
        public const float SlotWidth = 260f;
        public const float SlotHeight = 230f;
        public const float CentralWidth = 360f;
        public const float CentralHeight = 300f;

        /// <summary>The slots' centres, nearest the tent first. The scene has room for this many.</summary>
        private static readonly (float X, float Y)[] Centres =
        {
            (180f, 190f), (920f, 190f), (170f, 450f), (930f, 450f), (420f, 560f), (680f, 560f),
        };

        public static int Capacity => Centres.Length;

        public static float CentralX => (Width - CentralWidth) / 2f;

        public static float CentralY => 130f;

        /// <summary>The camp_slots a tier of the central building gives (its flat camp_slots modifiers).</summary>
        public static int SlotsFromTier(CampUpgradeTemplate central, int tier)
        {
            var row = central.Tier(tier);
            if (row == null)
            {
                return 0;
            }

            var total = row.Modifiers.Where(m => m.Stat == StatKeys.CampSlots && m.Kind == ModifierKind.Flat).Sum(m => m.Value);
            return (int)Math.Round(total, MidpointRounding.AwayFromZero);
        }

        /// <summary>The slots the camp would have with its central building at the given tier, other sources kept.</summary>
        public static int SlotsAtTier(CampService camp, int tier)
        {
            var central = camp.Central;
            if (central == null)
            {
                return camp.SlotCount;
            }

            var other = camp.SlotCount - CampService.BaseSlots - SlotsFromTier(central, camp.TierOf(central.Id));
            return Math.Max(0, CampService.BaseSlots + SlotsFromTier(central, tier) + other);
        }

        /// <summary>The most slots the camp can have once its central building is fully built.</summary>
        public static int MaxSlots(CampService camp)
        {
            var central = camp.Central;
            return central == null ? camp.SlotCount : Math.Max(camp.SlotCount, SlotsAtTier(camp, central.Tiers.Count));
        }

        /// <summary>The scene's slots, at most <see cref="Capacity"/>. <paramref name="hidden"/> counts any left out.</summary>
        public static IReadOnlyList<CampSceneSlot> Slots(CampService camp, out int hidden)
        {
            var kinds = new List<(CampSlotKind Kind, CampUpgradeTemplate? Upgrade, int Unlock)>();
            if (!camp.UsesSlots)
            {
                kinds.AddRange(camp.Upgrades.Where(u => !u.Central).Select(u => (CampSlotKind.Building, (CampUpgradeTemplate?)u, 0)));
            }
            else
            {
                var central = camp.Central!;
                var slotted = camp.SlottedUpgrades;
                kinds.AddRange(slotted.Select(u => (CampSlotKind.Building, (CampUpgradeTemplate?)u, 0)));
                for (var i = slotted.Count; i < camp.SlotCount; i++)
                {
                    kinds.Add((CampSlotKind.Empty, null, 0));
                }

                var max = MaxSlots(camp);
                for (var i = Math.Max(slotted.Count, camp.SlotCount); i < max; i++)
                {
                    var unlock = 0;
                    for (var tier = camp.TierOf(central.Id) + 1; tier <= central.Tiers.Count; tier++)
                    {
                        if (SlotsAtTier(camp, tier) > i)
                        {
                            unlock = tier;
                            break;
                        }
                    }

                    kinds.Add((CampSlotKind.Locked, null, unlock));
                }
            }

            hidden = Math.Max(0, kinds.Count - Centres.Length);
            var slots = new List<CampSceneSlot>();
            for (var i = 0; i < kinds.Count && i < Centres.Length; i++)
            {
                slots.Add(new CampSceneSlot(i, kinds[i].Kind, kinds[i].Upgrade, kinds[i].Unlock,
                    Centres[i].X - SlotWidth / 2f, Centres[i].Y - SlotHeight / 2f));
            }

            return slots;
        }

        /// <summary>The buildings that could go in a free slot: every non-central one not yet in a slot.</summary>
        public static IReadOnlyList<CampUpgradeTemplate> Unplaced(CampService camp) =>
            camp.Upgrades.Where(u => !u.Central && !camp.SlottedUpgrades.Contains(u)).ToList();

        /// <summary>The art path to draw for a building: its own, or "_building" while a tier of it is under way.</summary>
        public static string? ArtOf(CampUpgradeTemplate upgrade, CampService camp, string fallback)
        {
            var art = upgrade.Art ?? fallback;
            return camp.State.Build?.UpgradeId == upgrade.Id && camp.State.Build.IsAttachment == false ? art + "_building" : art;
        }
    }
}
