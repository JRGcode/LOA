using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Schema;

namespace LOA.Services.Content
{
    /// <summary>One problem found in a content or schema file.</summary>
    public sealed class ContentIssue
    {
        public ContentIssue(string file, int line, string message, bool isWarning = false)
        {
            File = file;
            Line = line;
            Message = message;
            IsWarning = isWarning;
        }

        public string File { get; }

        /// <summary>1-based line number, or 0 when the problem is not tied to a line.</summary>
        public int Line { get; }

        public string Message { get; }

        /// <summary>A warning still lets the content load; an error means the definition or file was skipped.</summary>
        public bool IsWarning { get; }

        public override string ToString() => (Line > 0 ? $"{File}({Line}): " : $"{File}: ") + (IsWarning ? "warning: " : string.Empty) + Message;
    }

    /// <summary>
    /// Validates LOA content XML against the schemas in a folder. A file is matched to a schema by its
    /// root element: a file whose root is &lt;Events&gt; is checked against Events.xsd. A file with no
    /// matching schema is an error, so every content type needs a schema before content can use it.
    /// Uses only System.Xml, so the XML check tool and tests can run it without the game.
    /// </summary>
    public sealed class ContentValidator
    {
        private readonly string _schemaDirectory;
        private readonly Dictionary<string, XmlSchemaSet?> _schemas = new Dictionary<string, XmlSchemaSet?>(StringComparer.Ordinal);
        private readonly List<ContentIssue> _schemaIssues = new List<ContentIssue>();

        public ContentValidator(string schemaDirectory)
        {
            _schemaDirectory = schemaDirectory;
        }

        /// <summary>Validates every .xml file under <paramref name="directory"/>, including subfolders.</summary>
        public IReadOnlyList<ContentIssue> ValidateDirectory(string directory, out int fileCount)
        {
            var files = Directory.Exists(directory)
                ? Directory.GetFiles(directory, "*.xml", SearchOption.AllDirectories)
                    .Where(f => !IsLanguageFile(directory, f))
                    .OrderBy(f => f, StringComparer.Ordinal).ToList()
                : new List<string>();
            fileCount = files.Count;

            var issues = new List<ContentIssue>();
            foreach (var file in files)
            {
                issues.AddRange(ValidateFile(file));
            }

            return issues;
        }

        /// <summary>
        /// Files under ModuleData/Languages are the game's own translation format (language_data.xml and string files),
        /// not LOA content, so they have no LOA schema and are skipped.
        /// </summary>
        private static bool IsLanguageFile(string directory, string file)
        {
            var relative = file.Substring(Path.GetFullPath(directory).TrimEnd('\\', '/').Length);
            return relative.Split('\\', '/').Any(part => string.Equals(part, "Languages", StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Validates one content file.</summary>
        public IReadOnlyList<ContentIssue> ValidateFile(string path)
        {
            var issues = new List<ContentIssue>();

            string root;
            try
            {
                root = ReadRootElementName(path);
            }
            catch (XmlException ex)
            {
                issues.Add(new ContentIssue(path, ex.LineNumber, ex.Message));
                return issues;
            }

            var schemaSet = GetSchemaSet(root);
            if (schemaSet == null)
            {
                issues.AddRange(_schemaIssues.Where(i => i.File.EndsWith(root + ".xsd", StringComparison.Ordinal)));
                if (issues.Count == 0)
                {
                    issues.Add(new ContentIssue(path, 1, $"No schema for root element <{root}>. Add schemas/{root}.xsd first."));
                }

                return issues;
            }

            var settings = new XmlReaderSettings
            {
                ValidationType = ValidationType.Schema,
                Schemas = schemaSet,
                ValidationFlags = XmlSchemaValidationFlags.ReportValidationWarnings,
            };
            settings.ValidationEventHandler += (_, e) =>
                issues.Add(new ContentIssue(path, e.Exception?.LineNumber ?? 0, e.Message));

            try
            {
                using var reader = XmlReader.Create(path, settings);
                while (reader.Read())
                {
                }
            }
            catch (XmlException ex)
            {
                issues.Add(new ContentIssue(path, ex.LineNumber, ex.Message));
            }

            return issues;
        }

        private static string ReadRootElementName(string path)
        {
            using var reader = XmlReader.Create(path, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit });
            reader.MoveToContent();
            var root = reader.LocalName;

            // Read to the end so a badly formed file fails here, with its line number.
            while (reader.Read())
            {
            }

            return root;
        }

        private XmlSchemaSet? GetSchemaSet(string root)
        {
            if (_schemas.TryGetValue(root, out var cached))
            {
                return cached;
            }

            XmlSchemaSet? set = null;
            var schemaPath = Path.Combine(_schemaDirectory, root + ".xsd");
            if (File.Exists(schemaPath))
            {
                try
                {
                    // The resolver lets a schema include shared parts, e.g. shared/Scripting.xsd.
                    set = new XmlSchemaSet { XmlResolver = new XmlUrlResolver() };
                    set.Add(null, schemaPath);
                    set.Compile();
                }
                catch (Exception ex) when (ex is XmlSchemaException || ex is XmlException)
                {
                    var line = ex is XmlSchemaException schemaEx ? schemaEx.LineNumber : ((XmlException)ex).LineNumber;
                    _schemaIssues.Add(new ContentIssue(schemaPath, line, "Schema error: " + ex.Message));
                    set = null;
                }
            }

            _schemas[root] = set;
            return set;
        }
    }
}
