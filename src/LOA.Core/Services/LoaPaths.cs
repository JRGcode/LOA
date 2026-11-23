using System;
using System.IO;

namespace LOA.Services
{
    /// <summary>Where LOA keeps its own files outside the game install.</summary>
    public static class LoaPaths
    {
        /// <summary>
        /// The game writes its logs to ProgramData\Mount and Blade II Bannerlord\logs, and LOA's log sits beside them.
        /// </summary>
        public static string LogFile => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "Mount and Blade II Bannerlord",
            "logs",
            "LOA.log");
    }
}
