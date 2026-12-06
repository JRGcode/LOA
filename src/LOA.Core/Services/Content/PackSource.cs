using System;
using System.Collections.Generic;
using System.Linq;

namespace LOA.Services.Content
{
    /// <summary>A module that might hold an LOA content pack: its id and its ModuleData/LOA folder.</summary>
    public sealed class PackSource
    {
        /// <summary>LOA's own module id, from SubModule.xml. Its pack always loads.</summary>
        public const string LoaModuleId = "LOA";

        public PackSource(string moduleId, string directory)
        {
            ModuleId = moduleId ?? throw new ArgumentNullException(nameof(moduleId));
            Directory = directory ?? throw new ArgumentNullException(nameof(directory));
        }

        public string ModuleId { get; }

        /// <summary>The module's ModuleData/LOA folder. It need not exist.</summary>
        public string Directory { get; }

        public bool IsLoa => string.Equals(ModuleId, LoaModuleId, StringComparison.OrdinalIgnoreCase);

        public override string ToString() => $"{ModuleId} ({Directory})";

        /// <summary>The sources to load, keeping their order. With the settings switch off, only LOA's own.</summary>
        public static List<PackSource> Select(IEnumerable<PackSource> sources, bool includeOtherModules) =>
            sources.Where(s => includeOtherModules || s.IsLoa).ToList();
    }

    /// <summary>A pack that loaded, in load order.</summary>
    public sealed class LoadedPack
    {
        public LoadedPack(string id, int apiVersion, PackSource source, IReadOnlyList<string>? disabledSettings = null)
        {
            Id = id;
            ApiVersion = apiVersion;
            Source = source;
            DisabledSettings = disabledSettings ?? Array.Empty<string>();
        }

        /// <summary>The pack id from its manifest, which is also the namespace of the ids it adds.</summary>
        public string Id { get; }

        public int ApiVersion { get; }

        public PackSource Source { get; }

        /// <summary>Settings the pack's manifest switches off, from disableSettings="...".</summary>
        public IReadOnlyList<string> DisabledSettings { get; }

        /// <summary>Content files read from the pack, not counting the manifest.</summary>
        public int FileCount { get; internal set; }

        /// <summary>Definitions the pack added, replaced, merged or removed.</summary>
        public int DefinitionCount { get; internal set; }
    }
}
