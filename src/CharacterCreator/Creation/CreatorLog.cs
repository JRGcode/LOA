using System;
using TaleWorlds.Library;

namespace CharacterCreator.Creation
{
    /// <summary>Writes to the game's own log (rgl_log), prefixed so the creator's lines are easy to find.</summary>
    internal static class CreatorLog
    {
        private const string Prefix = "[CharacterCreator] ";

        public static void Info(string message) => Write(message);

        public static void Warn(string message) => Write("Warning: " + message);

        public static void Error(string message, Exception? ex = null) =>
            Write("Error: " + message + (ex == null ? string.Empty : " | " + ex));

        private static void Write(string message)
        {
            try
            {
                Debug.Print(Prefix + message);
            }
            catch
            {
                // Logging must never break creation.
            }
        }
    }
}
