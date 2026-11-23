using System;
using System.IO;
using System.Linq;
using LOA.Services.Content;
using Xunit;

namespace LOA.Tests
{
    /// <summary>LOA's own content must always validate against the schemas.</summary>
    public class ShippedContentTests
    {
        [Fact]
        public void AllContentInLoaContentValidates()
        {
            var repo = FindRepoRoot();
            var validator = new ContentValidator(Path.Combine(repo, "schemas"));

            var issues = validator.ValidateDirectory(Path.Combine(repo, "src", "LOA.Content", "ModuleData"), out _);

            Assert.True(issues.Count == 0, string.Join(Environment.NewLine, issues.Select(i => i.ToString())));
        }

        private static string FindRepoRoot()
        {
            for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            {
                if (File.Exists(Path.Combine(dir.FullName, "LOA.sln")))
                {
                    return dir.FullName;
                }
            }

            throw new InvalidOperationException("Could not find LOA.sln above " + AppContext.BaseDirectory);
        }
    }
}
