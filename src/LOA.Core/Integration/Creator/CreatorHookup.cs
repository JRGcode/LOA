using System;
using System.IO;
using System.Runtime.CompilerServices;
using LOA.Services;
using LOA.Systems.Starts;

namespace LOA.Integration.Creator
{
    /// <summary>
    /// Registers LOA with Character Creator when that module is loaded. It is an optional dependency, so this class
    /// names none of its types: without CharacterCreator.dll only <see cref="RegisterCore"/> fails to compile, and
    /// that failure is caught here. LOA's starts then work as before.
    /// </summary>
    internal static class CreatorHookup
    {
        public static void TryRegister()
        {
            try
            {
                RegisterCore();
                LoaLog.Info(StartService.SystemName, "LOA Character Creator found; custom starts spend their points on its screen");
            }
            catch (Exception ex) when (IsMissing(ex))
            {
                LoaLog.Info(StartService.SystemName, "LOA Character Creator is not loaded; custom starts spend their points after creation");
            }
            catch (Exception ex)
            {
                LoaLog.Error(StartService.SystemName, "Could not register with LOA Character Creator", ex);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void RegisterCore() => LoaCreatorExtension.Register();

        private static bool IsMissing(Exception ex) =>
            ex is FileNotFoundException || ex is FileLoadException || ex is TypeLoadException
            || (ex is TypeInitializationException && ex.InnerException != null && IsMissing(ex.InnerException));
    }
}
