using LOA.Services.Content;
using LOA.Services.Scripting;
using Xunit;

namespace LOA.Tests
{
    public class SiblingStoryTests
    {
        [Fact]
        public void TheStoryAndItsBothEndingsLoad()
        {
            var set = new ContentLoader(ScriptTypeRegistry.CreateDefault()).Load(new[] { new PackSource("LOA", ShippedContent.LoaPack) });

            Assert.NotNull(set.Chains.Find("loa:lost_sibling"));
            Assert.NotNull(set.Events.Find("loa:sibling_truth"));
            Assert.NotNull(set.Events.Find("loa:sibling_gone"));
        }
    }
}
