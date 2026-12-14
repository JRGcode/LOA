using LOA.Services.Content;
using LOA.Services.Scripting;
using LOA.Systems.Events;
using Xunit;

namespace LOA.Tests
{
    public class WorkshopStoryTests
    {
        [Fact]
        public void TheStoryLoadsAndTheDeedCostsAQuarter()
        {
            var set = new ContentLoader(ScriptTypeRegistry.CreateDefault()).Load(new[] { new PackSource("LOA", ShippedContent.LoaPack) });

            Assert.NotNull(set.Chains.Find("loa:shuttered_workshop"));
            Assert.NotNull(set.Events.Find("loa:workshop_deed"));
            Assert.Equal(3750, new WorkshopOffer("Brewery", 15000, hasRoom: true).Price(25));
        }
    }
}
