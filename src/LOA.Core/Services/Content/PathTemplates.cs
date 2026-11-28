using System.Collections.Generic;
using System.Linq;

namespace LOA.Services.Content
{
    /// <summary>
    /// What the adventurer does that a path can gain XP from (C13). A path lists the ones it learns from with
    /// &lt;Gain activity=".." xp=".."/&gt;, so content decides which path grows from what.
    /// </summary>
    public static class PathActivities
    {
        /// <summary>A battle the player's side won.</summary>
        public const string BattleWon = "battle_won";

        /// <summary>A contract finished successfully.</summary>
        public const string ContractDone = "contract_done";

        /// <summary>A camp upgrade tier or attachment finished building.</summary>
        public const string CampBuilt = "camp_built";

        /// <summary>A band hired into the party.</summary>
        public const string BandHired = "band_hired";

        public const string ArtifactFound = "artifact_found";

        public const string ArtifactRepaired = "artifact_repaired";

        /// <summary>A settlement entered for the first time.</summary>
        public const string SettlementDiscovered = "settlement_discovered";

        /// <summary>Distance travelled on the map, per 10 map units.</summary>
        public const string Travelled = "travelled";

        public static IReadOnlyList<string> All { get; } = new[]
        {
            BattleWon, ContractDone, CampBuilt, BandHired, ArtifactFound, ArtifactRepaired, SettlementDiscovered, Travelled,
        };
    }

    /// <summary>One perk: bought with a point of its path, in its tree's order. Its bonus lasts while Paths is on.</summary>
    public sealed class PerkTemplate
    {
        public PerkTemplate(string id, string treeId, string pathId, int index, string? name, string? description, IReadOnlyList<CampModifier> bonuses, int line)
        {
            Id = id;
            TreeId = treeId;
            PathId = pathId;
            Index = index;
            Name = name;
            Description = description;
            Bonuses = bonuses;
            Line = line;
        }

        public string Id { get; }

        public string TreeId { get; }

        public string PathId { get; }

        /// <summary>Where it sits in its tree, from 0. Perk N needs perk N-1.</summary>
        public int Index { get; }

        public string? Name { get; }

        public string? Description { get; }

        public IReadOnlyList<CampModifier> Bonuses { get; }

        public int Line { get; }
    }

    /// <summary>The trait a tree grants once every perk in it is taken.</summary>
    public sealed class PathTraitTemplate
    {
        public PathTraitTemplate(string id, string? name, string? description, IReadOnlyList<CampModifier> bonuses)
        {
            Id = id;
            Name = name;
            Description = description;
            Bonuses = bonuses;
        }

        public string Id { get; }

        public string? Name { get; }

        public string? Description { get; }

        public IReadOnlyList<CampModifier> Bonuses { get; }
    }

    /// <summary>A perk tree of a path, taken in order, with the trait it ends in.</summary>
    public sealed class PerkTreeTemplate
    {
        public PerkTreeTemplate(string id, string pathId, string? name, string? description, string? art, IReadOnlyList<PerkTemplate> perks, PathTraitTemplate? trait)
        {
            Id = id;
            PathId = pathId;
            Name = name;
            Description = description;
            Art = art;
            Perks = perks;
            Trait = trait;
        }

        public string Id { get; }

        public string PathId { get; }

        public string? Name { get; }

        public string? Description { get; }

        public string? Art { get; }

        public IReadOnlyList<PerkTemplate> Perks { get; }

        public PathTraitTemplate? Trait { get; }
    }

    /// <summary>
    /// A path (C13): a line of the adventurer's growth with its own levels, its points and its perk trees.
    /// Design: "Troops and rewards", Paths. Its XP comes from what the adventurer does, plus a little each day
    /// from the attribute it is tied to.
    /// </summary>
    public sealed class PathTemplate
    {
        /// <summary>The game's attribute ids (DefaultCharacterAttributes in refs/1.5.7 TaleWorlds.Core).</summary>
        public static IReadOnlyList<string> Attributes { get; } = new[] { "vigor", "control", "endurance", "cunning", "social", "intelligence" };

        public PathTemplate(string id, string? name, string? description, string attribute, int order, string? art, IReadOnlyList<PerkTreeTemplate> trees,
            string? setting, string file, int line, IReadOnlyDictionary<string, float>? gains = null)
        {
            Gains = gains ?? new Dictionary<string, float>();
            Id = id;
            Name = name;
            Description = description;
            Attribute = attribute;
            Order = order;
            Art = art;
            Trees = trees;
            Setting = setting;
            File = file;
            Line = line;
        }

        public string Id { get; }

        public string? Name { get; }

        public string? Description { get; }

        /// <summary>The attribute whose level adds a little XP each day: one of <see cref="Attributes"/>.</summary>
        public string Attribute { get; }

        /// <summary>Where it sits in lists: lower first, then by id.</summary>
        public int Order { get; }

        public string? Art { get; }

        public IReadOnlyList<PerkTreeTemplate> Trees { get; }

        public IEnumerable<PerkTemplate> Perks => Trees.SelectMany(t => t.Perks);

        /// <summary>The XP each activity it learns from gives, by <see cref="PathActivities"/> name.</summary>
        public IReadOnlyDictionary<string, float> Gains { get; }

        public string? Setting { get; }

        public string File { get; }

        public int Line { get; }

        /// <summary>The stat that raises this path's XP: "path_xp_" and the id's name, e.g. path_xp_martial for loa:martial.</summary>
        public string XpStat => XpStatOf(Id);

        public static string XpStatOf(string pathId)
        {
            var colon = pathId.IndexOf(':');
            return "path_xp_" + (colon >= 0 ? pathId.Substring(colon + 1) : pathId);
        }
    }
}
