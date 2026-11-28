using System.Collections.Generic;
using System.Linq;
using LOA.Services.Scripting;

namespace LOA.Services.Content
{
    /// <summary>
    /// Everything one load of the content packs produced: the packs in load order, the registries, every
    /// problem found and every override. Loading builds a new set, so loa.reload swaps the whole thing at once.
    /// </summary>
    public sealed class ContentSet : IScriptLibrary
    {
        private readonly List<LoadedPack> _packs = new List<LoadedPack>();
        private readonly List<ContentIssue> _issues = new List<ContentIssue>();
        private readonly List<string> _overrides = new List<string>();

        public IReadOnlyList<LoadedPack> Packs => _packs;

        /// <summary>Problems, in the order they were found. Warnings loaded anyway; errors were skipped.</summary>
        public IReadOnlyList<ContentIssue> Issues => _issues;

        /// <summary>One line per replace, merge or remove of an earlier definition, naming the winning pack.</summary>
        public IReadOnlyList<string> Overrides => _overrides;

        public int ErrorCount => _issues.Count(i => !i.IsWarning);

        public int WarningCount => _issues.Count(i => i.IsWarning);

        /// <summary>&lt;ScriptedCondition&gt; blocks, used as &lt;Condition type="scripted" id=".."/&gt;. Merge adds conditions.</summary>
        public ContentRegistry<ScriptedBlock<ICondition>> ScriptedConditions { get; } =
            new ContentRegistry<ScriptedBlock<ICondition>>("scripted condition", ScriptedBlock<ICondition>.Merge);

        /// <summary>&lt;ScriptedEffect&gt; blocks, used as &lt;Effect type="scripted" id=".."/&gt;. Merge adds effects.</summary>
        public ContentRegistry<ScriptedBlock<IEffect>> ScriptedEffects { get; } =
            new ContentRegistry<ScriptedBlock<IEffect>>("scripted effect", ScriptedBlock<IEffect>.Merge);

        /// <summary>&lt;Band&gt; templates: what the camp recruits and rewards hand out. Bands can't be merged.</summary>
        public ContentRegistry<BandTemplate> Bands { get; } = new ContentRegistry<BandTemplate>("band", null);

        /// <summary>&lt;Upgrade&gt;s the camp can build. Upgrades can't be merged.</summary>
        public ContentRegistry<CampUpgradeTemplate> CampUpgrades { get; } = new ContentRegistry<CampUpgradeTemplate>("camp upgrade", null);

        /// <summary>&lt;Purpose&gt;s the company can choose. Purposes can't be merged.</summary>
        public ContentRegistry<CampPurposeTemplate> CampPurposes { get; } = new ContentRegistry<CampPurposeTemplate>("purpose", null);

        /// <summary>Officer posts heroes in the party can fill (U01). Posts cannot be merged.</summary>
        public ContentRegistry<CampOfficerTemplate> CampOfficers { get; } = new ContentRegistry<CampOfficerTemplate>("officer post", null);

        /// <summary>&lt;Spawn&gt; templates: parties the PartySpawner puts on the map. Spawns can't be merged.</summary>
        public ContentRegistry<SpawnTemplate> Spawns { get; } = new ContentRegistry<SpawnTemplate>("spawn", null);

        /// <summary>&lt;Contract&gt; templates: work the town notables offer on the contract board. Contracts can't be merged.</summary>
        public ContentRegistry<ContractTemplate> Contracts { get; } = new ContentRegistry<ContractTemplate>("contract", null);

        /// <summary>&lt;RewardTable&gt;s reward picks draw from (C11). Merge adds entries.</summary>
        public ContentRegistry<RewardTable> RewardTables { get; } = new ContentRegistry<RewardTable>("reward table", RewardDefinitions.Merge);

        /// <summary>&lt;ArtifactType&gt;s (C12): slots, name nouns and bonus rolls. Types can't be merged.</summary>
        public ContentRegistry<ArtifactTypeTemplate> ArtifactTypes { get; } = new ContentRegistry<ArtifactTypeTemplate>("artifact type", null);

        /// <summary>&lt;Artifact&gt;s (C12) content and the console can hand out. Artifacts can't be merged.</summary>
        public ContentRegistry<ArtifactTemplate> Artifacts { get; } = new ContentRegistry<ArtifactTemplate>("artifact", null);

        /// <summary>&lt;ArtifactNames&gt; (C12): the words generated artifact names use. Merge adds words.</summary>
        public ContentRegistry<ArtifactNameList> ArtifactNames { get; } = new ContentRegistry<ArtifactNameList>("artifact name list", ArtifactNameList.Merge);

        /// <summary>&lt;Path&gt;s (C13): the adventurer's paths, perk trees and traits. Paths can't be merged.</summary>
        public ContentRegistry<PathTemplate> Paths { get; } = new ContentRegistry<PathTemplate>("path", null);

        public ICondition? FindCondition(string id)
        {
            var block = ScriptedConditions.Find(id);
            return block == null ? null : new AllCondition(block.Items);
        }

        public IReadOnlyList<IEffect>? FindEffect(string id) => ScriptedEffects.Find(id)?.Items;

        internal void AddPack(LoadedPack pack) => _packs.Add(pack);

        internal void AddIssue(ContentIssue issue) => _issues.Add(issue);

        internal void AddIssues(IEnumerable<ContentIssue> issues) => _issues.AddRange(issues);

        internal void AddOverride(string message) => _overrides.Add(message);
    }

    /// <summary>
    /// The body of a scripted condition or effect, and the scripted ids it refers to (checked once every pack
    /// has loaded). Merging appends the second block's items after the first's.
    /// </summary>
    public sealed class ScriptedBlock<T>
        where T : class
    {
        public ScriptedBlock(IReadOnlyList<T> items, IReadOnlyList<ScriptReference> references)
        {
            Items = items;
            References = references;
        }

        public IReadOnlyList<T> Items { get; }

        public IReadOnlyList<ScriptReference> References { get; }

        public static ScriptedBlock<T> Merge(ScriptedBlock<T> existing, ScriptedBlock<T> added) =>
            new ScriptedBlock<T>(existing.Items.Concat(added.Items).ToList(), existing.References.Concat(added.References).ToList());
    }
}
