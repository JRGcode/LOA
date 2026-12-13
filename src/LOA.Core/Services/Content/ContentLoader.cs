using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using LOA.Services.Scripting;

namespace LOA.Services.Content
{
    /// <summary>
    /// Loads LOA content packs into a new <see cref="ContentSet"/>. Packs load in the order given (the launcher's
    /// load order), and each pack's files in path order, so later definitions override earlier ones. Bad content
    /// is reported with file and line and skipped; the rest still loads. Plain C#, so tests run it on folders.
    /// </summary>
    public sealed class ContentLoader
    {
        private readonly ScriptTypeRegistry _types;
        private readonly ITroopCatalog? _troops;

        /// <param name="types">Condition and effect types by XML name.</param>
        /// <param name="troops">The game's troops, to check band troop ids. Null skips that check (tests, tools).</param>
        public ContentLoader(ScriptTypeRegistry types, ITroopCatalog? troops = null)
        {
            _types = types ?? throw new ArgumentNullException(nameof(types));
            _troops = troops;
        }

        /// <param name="sources">The packs, in load order.</param>
        /// <param name="disabledSettings">
        /// Settings to switch off on top of those the packs' manifests name, e.g. "calradia" from the MCM switch.
        /// </param>
        public ContentSet Load(IEnumerable<PackSource> sources, IEnumerable<string>? disabledSettings = null)
        {
            var set = new ContentSet();
            var parser = new ScriptParser(_types);
            foreach (var source in sources)
            {
                try
                {
                    LoadPack(source, set, parser);
                }
                catch (Exception ex)
                {
                    // Bad content never throws into the game: report it against the pack and carry on.
                    set.AddIssue(new ContentIssue(source.Directory, 0, $"module {source.ModuleId} could not be loaded: {ex.Message}"));
                }
            }

            ArtifactDefinitions.AddRarityArtifacts(set);
            DropDisabledSettings(set, disabledSettings);
            CheckReferences(set);
            ArtifactDefinitions.DropBrokenArtifacts(set);
            ArtifactCommissionDefinitions.ValidateReferences(set);
            if (_troops != null)
            {
                DropMissingTroops(set, _troops);
                if (_troops is ITroopListing listing)
                {
                    AutoBands.Apply(set, listing);
                }
            }

            return set;
        }

        /// <summary>Reads an XML file with line numbers. Packs come from other people, so DTDs are refused.</summary>
        internal static XDocument LoadXml(string path)
        {
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
            using var reader = XmlReader.Create(path, settings);
            return XDocument.Load(reader, LoadOptions.SetLineInfo);
        }

        private static void LoadPack(PackSource source, ContentSet set, ScriptParser parser)
        {
            if (!Directory.Exists(source.Directory))
            {
                return;
            }

            var directory = Path.GetFullPath(source.Directory);
            var manifestPath = Path.Combine(directory, PackManifest.FileName);
            var files = Directory.GetFiles(directory, "*.xml", SearchOption.AllDirectories)
                .Select(f => (Path: f, Relative: RelativePath(directory, f)))
                .Where(f => !string.Equals(f.Relative, PackManifest.FileName, StringComparison.OrdinalIgnoreCase))
                .OrderBy(f => f.Relative, StringComparer.Ordinal)
                .Select(f => f.Path)
                .ToList();

            if (!File.Exists(manifestPath))
            {
                if (files.Count > 0)
                {
                    set.AddIssue(new ContentIssue(directory, 0,
                        $"module {source.ModuleId} has LOA content but no {PackManifest.FileName}, so it was skipped. Add <{PackManifest.RootElement} id=\"mypack\" apiVersion=\"{PackManifest.SupportedApiVersion}\"/>",
                        isWarning: true));
                }

                return;
            }

            var manifestIssues = new List<ContentIssue>();
            var manifest = PackManifest.Read(manifestPath, manifestIssues);
            set.AddIssues(manifestIssues);
            if (manifest == null)
            {
                return;
            }

            var clash = set.Packs.FirstOrDefault(p => p.Id == manifest.Id);
            if (clash != null)
            {
                set.AddIssue(new ContentIssue(manifestPath, 1, $"pack id \"{manifest.Id}\" is already used by module {clash.Source.ModuleId}, so this pack was skipped"));
                return;
            }

            var pack = new LoadedPack(manifest.Id, manifest.ApiVersion, source, manifest.DisabledSettings);
            set.AddPack(pack);
            foreach (var file in files)
            {
                LoadFile(file, pack, set, parser);
            }
        }

        private static void LoadFile(string file, LoadedPack pack, ContentSet set, ScriptParser parser)
        {
            XElement root;
            try
            {
                root = LoadXml(file).Root!;
            }
            catch (XmlException ex)
            {
                set.AddIssue(new ContentIssue(file, ex.LineNumber, ex.Message + " The file was skipped."));
                return;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                set.AddIssue(new ContentIssue(file, 0, $"could not be read: {ex.Message}"));
                return;
            }

            pack.FileCount++;
            switch (root.Name.LocalName)
            {
                case ScriptDefinitions.RootElement:
                    ScriptDefinitions.Load(root, file, pack, set, parser);
                    break;
                case BandDefinitions.RootElement:
                    BandDefinitions.Load(root, file, pack, set);
                    break;
                case CampDefinitions.RootElement:
                    CampDefinitions.Load(root, file, pack, set);
                    break;
                case SpawnDefinitions.RootElement:
                    SpawnDefinitions.Load(root, file, pack, set);
                    break;
                case ContractDefinitions.RootElement:
                    ContractDefinitions.Load(root, file, pack, set, parser);
                    break;
                case RewardDefinitions.RootElement:
                    RewardDefinitions.Load(root, file, pack, set);
                    break;
                case ArtifactDefinitions.RootElement:
                    ArtifactDefinitions.Load(root, file, pack, set);
                    break;
                case EasyArtifactDefinitions.RootElement:
                    EasyArtifactDefinitions.Load(root, file, pack, set);
                    break;
                case EventDefinitions.RootElement:
                    EventDefinitions.Load(root, file, pack, set, parser);
                    break;
                case DecisionDefinitions.RootElement:
                    DecisionDefinitions.Load(root, file, pack, set, parser);
                    break;
                case CompanionDefinitions.RootElement:
                    CompanionDefinitions.Load(root, file, pack, set);
                    break;
                case ChainDefinitions.RootElement:
                    ChainDefinitions.Load(root, file, pack, set, parser);
                    break;
                case StartDefinitions.RootElement:
                    StartDefinitions.Load(root, file, pack, set, parser);
                    break;
                case SecretDefinitions.RootElement:
                    SecretDefinitions.Load(root, file, pack, set, parser);
                    break;
                case DialogueDefinitions.RootElement:
                    DialogueDefinitions.Load(root, file, pack, set, parser);
                    break;
                case TraitDefinitions.RootElement:
                    TraitDefinitions.Load(root, file, pack, set);
                    break;
                case AdventurerDefinitions.RootElement:
                    AdventurerDefinitions.Load(root, file, pack, set);
                    break;
                case LocationDefinitions.RootElement:
                    LocationDefinitions.Load(root, file, pack, set, parser);
                    break;
                case ActivityDefinitions.RootElement:
                    ActivityDefinitions.Load(root, file, pack, set);
                    break;
                case PackManifest.RootElement:
                    set.AddIssue(new ContentIssue(file, 1, $"only the {PackManifest.FileName} at the top of ModuleData/LOA is a manifest; this one was ignored", isWarning: true));
                    break;
                default:
                    set.AddIssue(new ContentIssue(file, 1, $"<{root.Name.LocalName}> is not a content type this version of LOA reads, so the file was skipped", isWarning: true));
                    break;
            }
        }

        private static string RelativePath(string directory, string file) =>
            Path.GetFullPath(file).Substring(directory.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Replace('\\', '/');

        /// <summary>
        /// Drops bands whose troop the game doesn't have, once every pack has loaded (a later pack may have
        /// replaced the band with a good one). Each one dropped is added to the set's issues with its file and
        /// line. The game loads its troops after OnGameStart, so at campaign start this runs at session launch.
        /// Returns the issues it added. An optional band (BandTemplate.Optional) whose troop is missing is dropped with
        /// no issue: its id goes into <paramref name="skipped"/> instead, when given.
        /// </summary>
        public static IReadOnlyList<ContentIssue> DropMissingTroops(ContentSet set, ITroopCatalog troops, ICollection<string>? skipped = null)
        {
            if (set == null)
            {
                throw new ArgumentNullException(nameof(set));
            }

            if (troops == null)
            {
                throw new ArgumentNullException(nameof(troops));
            }

            var added = new List<ContentIssue>();
            foreach (var entry in set.Bands.Entries.ToList())
            {
                bool exists;
                try
                {
                    exists = troops.TroopExists(entry.Value.TroopId);
                }
                catch (Exception ex)
                {
                    added.Add(new ContentIssue(entry.File, entry.Line, $"band \"{entry.Id}\": could not check troop \"{entry.Value.TroopId}\": {ex.Message}", isWarning: true));
                    continue;
                }

                if (!exists && entry.Value.Optional)
                {
                    set.Bands.Remove(entry.Id);
                    skipped?.Add(entry.Id);
                }
                else if (!exists)
                {
                    set.Bands.Remove(entry.Id);
                    added.Add(new ContentIssue(entry.File, entry.Line,
                        $"band \"{entry.Id}\": there is no troop \"{entry.Value.TroopId}\" in this game, so the band was skipped. Check the id against the game's or the overhaul's troop XML"));
                }
            }

            set.AddIssues(added);
            return added;
        }

        /// <summary>
        /// Drops content tagged with a setting that is switched off, by a pack's manifest or by the caller, and
        /// whatever depends on it. Runs before the reference checks, so nothing dropped here is reported as missing.
        /// </summary>
        private static void DropDisabledSettings(ContentSet set, IEnumerable<string>? extra)
        {
            var disabled = new List<string>();
            foreach (var setting in set.Packs.SelectMany(p => p.DisabledSettings).Concat(extra ?? Enumerable.Empty<string>()))
            {
                var name = setting.Trim().ToLowerInvariant();
                if (name.Length > 0 && !disabled.Contains(name))
                {
                    disabled.Add(name);
                }
            }

            set.DisabledSettings = disabled;
            set.SettingDrops = SettingFilter.Apply(set, disabled);
        }

        /// <summary>Checks every scripted reference now that all packs have loaded, and reports loops.</summary>
        private static void CheckReferences(ContentSet set)
        {
            CheckRegistry(set, set.ScriptedConditions, e => e.Value.References);
            CheckRegistry(set, set.ScriptedEffects, e => e.Value.References);
            ReportLoops(set, set.ScriptedConditions, ScriptReferenceKind.Condition, e => e.Value.References);
            ReportLoops(set, set.ScriptedEffects, ScriptReferenceKind.Effect, e => e.Value.References);
            CheckRegistry(set, set.Events, e => e.Value.References);
            CheckRegistry(set, set.Contracts, e => e.Value.References);
            CheckRegistry(set, set.Decisions, e => e.Value.References);
            CheckRegistry(set, set.Chains, e => e.Value.References);
            CheckRegistry(set, set.Starts, e => e.Value.References);
            CheckRegistry(set, set.Secrets, e => e.Value.References);
            CheckRegistry(set, set.Dialogues, e => e.Value.References);
            ChainDefinitions.CheckAfterLoad(set);
            StartDefinitions.CheckAfterLoad(set);
            AdventurerDefinitions.CheckAfterLoad(set);
            ActivityDefinitions.CheckAfterLoad(set);
        }

        private static void CheckRegistry<T>(ContentSet set, ContentRegistry<T> registry, Func<ContentEntry<T>, IEnumerable<ScriptReference>> referencesOf)
            where T : class
        {
            foreach (var entry in registry.Entries)
            {
                foreach (var reference in referencesOf(entry))
                {
                    CheckReference(set, reference);
                }
            }
        }

        /// <summary>Reports a reference to a scripted block, event or chain that no pack defines.</summary>
        internal static void CheckReference(ContentSet set, ScriptReference reference)
        {
            string kind;
            bool exists;
            switch (reference.Kind)
            {
                case ScriptReferenceKind.Condition:
                    kind = "scripted condition";
                    exists = set.ScriptedConditions.Contains(reference.Id);
                    break;
                case ScriptReferenceKind.Effect:
                    kind = "scripted effect";
                    exists = set.ScriptedEffects.Contains(reference.Id);
                    break;
                case ScriptReferenceKind.Event:
                    kind = "event";
                    exists = set.Events.Contains(reference.Id);
                    break;
                case ScriptReferenceKind.Secret:
                    kind = "secret";
                    exists = set.Secrets.Contains(reference.Id);
                    break;
                case ScriptReferenceKind.LeveledTrait:
                    kind = "leveled trait";
                    exists = set.LeveledTraits.Contains(reference.Id);
                    break;
                case ScriptReferenceKind.Artifact:
                    kind = "artifact";
                    exists = set.Artifacts.Contains(reference.Id);
                    break;
                default:
                    kind = "chain";
                    exists = set.Chains.Contains(reference.Id);
                    break;
            }

            if (!exists)
            {
                set.AddIssue(new ContentIssue(reference.File, reference.Line,
                    $"there is no {kind} \"{reference.Id}\". Check the id, and that the pack defining it is loaded and nothing removed it"));
            }
        }

        private static void ReportLoops<T>(ContentSet set, ContentRegistry<T> registry, ScriptReferenceKind kind, Func<ContentEntry<T>, IEnumerable<ScriptReference>> referencesOf)
            where T : class
        {
            // Depth-first search; an id met again while still on the path closes a loop.
            var done = new HashSet<string>(StringComparer.Ordinal);
            var path = new List<string>();

            void Visit(string id)
            {
                var entry = registry.Get(id);
                if (entry == null || done.Contains(id))
                {
                    return;
                }

                var index = path.IndexOf(id);
                if (index >= 0)
                {
                    var loop = path.Skip(index).Concat(new[] { id }).ToList();
                    set.AddIssue(new ContentIssue(entry.File, entry.Line,
                        $"scripted {(kind == ScriptReferenceKind.Condition ? "condition" : "effect")} loop: {string.Join(" -> ", loop)}. It will fail when it runs"));
                    return;
                }

                path.Add(id);
                foreach (var reference in referencesOf(entry).Where(r => r.Kind == kind))
                {
                    Visit(reference.Id);
                }

                path.RemoveAt(path.Count - 1);
                done.Add(id);
            }

            foreach (var entry in registry.Entries)
            {
                Visit(entry.Id);
            }
        }
    }
}
