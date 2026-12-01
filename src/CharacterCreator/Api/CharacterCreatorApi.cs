using System;
using System.Collections.Generic;

namespace CharacterCreator.Api
{
    /// <summary>
    /// The one entry point other mods use. Register from your module's OnSubModuleLoad, with Character Creator
    /// loaded before your module. Nothing here touches the game, so it is safe to call at any time.
    /// </summary>
    public static class CharacterCreatorApi
    {
        private static readonly List<ICreatorExtension> ExtensionList = new List<ICreatorExtension>();

        /// <summary>The registered extensions, in the order they were added.</summary>
        public static IReadOnlyList<ICreatorExtension> Extensions => ExtensionList;

        /// <summary>Adds an extension. Adding the same one twice does nothing.</summary>
        public static void Register(ICreatorExtension extension)
        {
            if (extension == null)
            {
                throw new ArgumentNullException(nameof(extension));
            }

            if (!ExtensionList.Contains(extension))
            {
                ExtensionList.Add(extension);
            }
        }

        public static void Unregister(ICreatorExtension extension) => ExtensionList.Remove(extension);

        /// <summary>True when any extension wants the game's own creation this time. A throwing extension is skipped.</summary>
        public static bool AnySuppresses(Action<ICreatorExtension, Exception>? onError = null)
        {
            foreach (var extension in ExtensionList)
            {
                try
                {
                    if (extension.SuppressCreator())
                    {
                        return true;
                    }
                }
                catch (Exception ex)
                {
                    onError?.Invoke(extension, ex);
                }
            }

            return false;
        }

        /// <summary>Each extension's panel for this creation. A throwing extension is skipped.</summary>
        public static List<ICreatorPanel> CreatePanels(CreatorHero hero, Action<ICreatorExtension, Exception>? onError = null)
        {
            var panels = new List<ICreatorPanel>();
            foreach (var extension in ExtensionList)
            {
                try
                {
                    var panel = extension.CreatePanel(hero);
                    if (panel != null)
                    {
                        panels.Add(panel);
                    }
                }
                catch (Exception ex)
                {
                    onError?.Invoke(extension, ex);
                }
            }

            return panels;
        }

        /// <summary>For tests: forget every extension.</summary>
        internal static void Clear() => ExtensionList.Clear();
    }
}
