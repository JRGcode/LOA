using LOA.Services.Content;
using LOA.Services.Scripting;
using Xunit;

namespace LOA.Tests
{
    public class HideoutOfferTests
    {
        [Fact]
        public void TheOfferWaitsFifteenDaysAndCanBeRefused()
        {
            var set = new ContentLoader(ScriptTypeRegistry.CreateDefault()).Load(new[] { new PackSource("LOA", ShippedContent.LoaPack) });
            var offer = set.Events.Find("loa:hideout_offer")!;

            Assert.Equal(EventTriggers.HideoutApproach, offer.Trigger);
            Assert.Equal(15, offer.CooldownDays);
            Assert.Contains(offer.Options, o => o.Id == "refuse" && o.ValidIf == null && o.ShowIf == null);
        }
    }
}
