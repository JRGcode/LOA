using System;
using System.IO;
using LOA.Services;
using Xunit;

namespace LOA.Tests
{
    public class LoaLogTests
    {
        [Fact]
        public void WritesLevelSystemAndMessage()
        {
            var path = Path.Combine(Path.GetTempPath(), "LOA.Tests", Guid.NewGuid().ToString("N"), "LOA.log");

            LoaLog.Initialize(path);
            LoaLog.Info("Core", "hello");
            LoaLog.Warn("Events", "skipped loa:bad_event");
            LoaLog.Error("Bands", "failed", new InvalidOperationException("boom"));

            var lines = File.ReadAllText(path);
            Assert.Contains("[INFO] [Core] hello", lines);
            Assert.Contains("[WARN] [Events] skipped loa:bad_event", lines);
            Assert.Contains("[ERROR] [Bands] failed", lines);
            Assert.Contains("boom", lines);
        }

        [Fact]
        public void InitializeStartsAFreshLog()
        {
            var path = Path.Combine(Path.GetTempPath(), "LOA.Tests", Guid.NewGuid().ToString("N"), "LOA.log");

            LoaLog.Initialize(path);
            LoaLog.Info("Core", "first session");
            LoaLog.Initialize(path);
            LoaLog.Info("Core", "second session");

            var text = File.ReadAllText(path);
            Assert.DoesNotContain("first session", text);
            Assert.Contains("second session", text);
        }
    }
}
