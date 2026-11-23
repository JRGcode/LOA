using System;
using System.IO;
using LOA.Services.Content;
using Xunit;

namespace LOA.Tests
{
    public class ContentValidatorTests : IDisposable
    {
        private const string EventsSchema = @"<?xml version=""1.0"" encoding=""utf-8""?>
<xs:schema xmlns:xs=""http://www.w3.org/2001/XMLSchema"">
  <xs:element name=""Events"">
    <xs:complexType>
      <xs:sequence>
        <xs:element name=""Event"" minOccurs=""0"" maxOccurs=""unbounded"">
          <xs:complexType>
            <xs:attribute name=""id"" type=""xs:string"" use=""required"" />
          </xs:complexType>
        </xs:element>
      </xs:sequence>
    </xs:complexType>
  </xs:element>
</xs:schema>";

        private readonly string _root;
        private readonly string _schemas;
        private readonly string _content;

        public ContentValidatorTests()
        {
            _root = Path.Combine(Path.GetTempPath(), "LOA.Tests", Guid.NewGuid().ToString("N"));
            _schemas = Path.Combine(_root, "schemas");
            _content = Path.Combine(_root, "content");
            Directory.CreateDirectory(_schemas);
            Directory.CreateDirectory(_content);
            File.WriteAllText(Path.Combine(_schemas, "Events.xsd"), EventsSchema);
        }

        public void Dispose()
        {
            try
            {
                Directory.Delete(_root, true);
            }
            catch (IOException)
            {
            }
        }

        [Fact]
        public void ValidFilePasses()
        {
            var file = Write("events.xml", "<Events>\n  <Event id=\"loa:test\" />\n</Events>");

            Assert.Empty(Validator().ValidateFile(file));
        }

        [Fact]
        public void SchemaViolationIsReportedWithItsLine()
        {
            var file = Write("events.xml", "<Events>\n  <Event />\n</Events>");

            var issue = Assert.Single(Validator().ValidateFile(file));
            Assert.Equal(2, issue.Line);
            Assert.Contains("id", issue.Message);
        }

        [Fact]
        public void BadlyFormedFileIsReportedWithItsLine()
        {
            var file = Write("events.xml", "<Events>\n  <Event id=\"loa:test\">\n</Events>");

            var issue = Assert.Single(Validator().ValidateFile(file));
            Assert.Equal(3, issue.Line);
        }

        [Fact]
        public void FileWithNoSchemaIsAnError()
        {
            var file = Write("chains.xml", "<Chains />");

            var issue = Assert.Single(Validator().ValidateFile(file));
            Assert.Contains("schemas/Chains.xsd", issue.Message);
        }

        [Fact]
        public void BrokenSchemaIsReportedAgainstTheSchemaFile()
        {
            File.WriteAllText(Path.Combine(_schemas, "Starts.xsd"), "<xs:schema xmlns:xs=\"http://www.w3.org/2001/XMLSchema\"><xs:element name=\"Starts\" type=\"nope\" /></xs:schema>");
            var file = Write("starts.xml", "<Starts />");

            var issue = Assert.Single(Validator().ValidateFile(file));
            Assert.EndsWith("Starts.xsd", issue.File);
        }

        [Fact]
        public void DirectoryCheckCountsFilesInSubfolders()
        {
            Write("a.xml", "<Events />");
            Write(Path.Combine("pack", "b.xml"), "<Events><Event id=\"x\" /></Events>");

            var issues = Validator().ValidateDirectory(_content, out var count);

            Assert.Equal(2, count);
            Assert.Empty(issues);
        }

        private ContentValidator Validator() => new ContentValidator(_schemas);

        private string Write(string relativePath, string xml)
        {
            var path = Path.Combine(_content, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, xml);
            return path;
        }
    }
}
