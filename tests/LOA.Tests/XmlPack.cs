using System;
using System.IO;
using LOA.Services.Content;
using LOA.Services.Scripting;

namespace LOA.Tests
{
    /// <summary>Writes a one-pack folder of XML files and loads it, for content tests (C12, C13). Each body sits on line 3.</summary>
    internal sealed class XmlPack : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "loa_xml_tests_" + Guid.NewGuid().ToString("N"));
        private int _count;

        /// <summary>Loads files given as (root element, body) pairs, each in its own file.</summary>
        public ContentSet Load(params (string Root, string Body)[] files) => Load(Array.Empty<string>(), files);

        /// <summary>Loads files with some settings switched off, such as "calradia".</summary>
        public ContentSet Load(string[] disabledSettings, params (string Root, string Body)[] files)
        {
            var source = new PackSource("ModA", Path.Combine(_root, "load" + (_count++), "ModA", "ModuleData", "LOA"));
            Directory.CreateDirectory(source.Directory);
            File.WriteAllText(Path.Combine(source.Directory, PackManifest.FileName), "<LoaPack id=\"a\" apiVersion=\"1\"/>");
            for (var i = 0; i < files.Length; i++)
            {
                File.WriteAllText(Path.Combine(source.Directory, "file" + i + ".xml"),
                    "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<" + files[i].Root + ">\n" + files[i].Body + "\n</" + files[i].Root + ">");
            }

            return new ContentLoader(ScriptTypeRegistry.CreateDefault(), null).Load(new[] { source }, disabledSettings);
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
    }
}
