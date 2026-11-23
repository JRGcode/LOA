using System;
using System.IO;
using LOA.Services.Content;

namespace LOA.XmlCheck
{
    /// <summary>
    /// Checks every .xml file in a content folder against the schemas. Prints one line per problem in
    /// the form "file(line): error: message" and exits with 1 if there were any, 2 for bad arguments.
    /// </summary>
    internal static class Program
    {
        private static int Main(string[] args)
        {
            string? contentDir = null;
            string? schemaDir = null;
            for (var i = 0; i < args.Length; i++)
            {
                if (args[i] == "--schemas" && i + 1 < args.Length)
                {
                    schemaDir = args[++i];
                }
                else if (contentDir == null && !args[i].StartsWith("--", StringComparison.Ordinal))
                {
                    contentDir = args[i];
                }
                else
                {
                    return Usage($"Unexpected argument '{args[i]}'.");
                }
            }

            if (contentDir == null)
            {
                return Usage("No content folder given.");
            }

            contentDir = Path.GetFullPath(contentDir);
            if (!Directory.Exists(contentDir))
            {
                return Usage($"Content folder not found: {contentDir}");
            }

            schemaDir = schemaDir != null ? Path.GetFullPath(schemaDir) : FindSchemaDirectory(contentDir);
            if (schemaDir == null || !Directory.Exists(schemaDir))
            {
                return Usage("Could not find a schemas folder. Pass --schemas <folder>.");
            }

            var issues = new ContentValidator(schemaDir).ValidateDirectory(contentDir, out var fileCount);
            foreach (var issue in issues)
            {
                Console.WriteLine(issue.Line > 0
                    ? $"{issue.File}({issue.Line}): error: {issue.Message}"
                    : $"{issue.File}: error: {issue.Message}");
            }

            Console.WriteLine($"Checked {fileCount} file(s) in {contentDir} against {schemaDir}: {issues.Count} error(s).");
            return issues.Count == 0 ? 0 : 1;
        }

        /// <summary>Walks up from the content folder to the first folder that has a schemas folder.</summary>
        private static string? FindSchemaDirectory(string start)
        {
            for (var dir = new DirectoryInfo(start); dir != null; dir = dir.Parent)
            {
                var candidate = Path.Combine(dir.FullName, "schemas");
                if (Directory.Exists(candidate))
                {
                    return candidate;
                }
            }

            return null;
        }

        private static int Usage(string error)
        {
            Console.Error.WriteLine(error);
            Console.Error.WriteLine("Usage: LOA.XmlCheck <content folder> [--schemas <folder>]");
            return 2;
        }
    }
}
