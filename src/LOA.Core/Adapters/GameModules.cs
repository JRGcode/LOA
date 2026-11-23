using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using LOA.Services.Content;
using TaleWorlds.ModuleManager;

namespace LOA.Adapters
{
    /// <summary>
    /// The modules the launcher loaded, as places LOA content packs may live. Checked against refs/1.5.7:
    /// TaleWorlds.Engine/Utilities.cs GetModulesNames() (module ids in load order, as Module.cs hands them to
    /// ModuleHelper.InitializeModules), TaleWorlds.ModuleManager/ModuleHelper.cs GetModuleInfo (null if not
    /// loaded) and GetModuleFullPath (folder plus "/"), ModuleInfo.IsActive and Id. Campaign.InitializeScenes
    /// scans GetModuleFullPath(id) + "ModuleData/" the same way.
    /// </summary>
    internal static class GameModules
    {
        /// <summary>Each active module's ModuleData/LOA folder, in launcher load order.</summary>
        public static List<PackSource> PackSources()
        {
            var sources = new List<PackSource>();
            foreach (var name in TaleWorlds.Engine.Utilities.GetModulesNames())
            {
                if (string.IsNullOrWhiteSpace(name))
                {
                    continue;
                }

                var info = ModuleHelper.GetModuleInfo(name);
                if (info == null || !info.IsActive)
                {
                    continue;
                }

                var folder = Path.Combine(ModuleHelper.GetModuleFullPath(info.Id), "ModuleData", "LOA");
                sources.Add(new PackSource(info.Id, folder));
            }

            return sources;
        }

        /// <summary>Loaded assemblies that reference LOA, where other mods' condition and effect types live.</summary>
        public static IEnumerable<Assembly> AssembliesReferencingLoa()
        {
            var loa = typeof(GameModules).Assembly.GetName().Name;
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (assembly.IsDynamic)
                {
                    continue;
                }

                AssemblyName[] references;
                try
                {
                    references = assembly.GetReferencedAssemblies();
                }
                catch (Exception)
                {
                    continue;
                }

                if (references.Any(r => string.Equals(r.Name, loa, StringComparison.Ordinal)))
                {
                    yield return assembly;
                }
            }
        }
    }
}
