using System.Linq;
using LOA.Services.Content;
using LOA.Services.Scripting;
using LOA.Systems.Bands;
using Xunit;

namespace LOA.Tests
{
    public class RoadDilemmaTests
    {
        private static (BandTestKit Kit, ScriptContext Context) Offer(int gold)
        {
            var kit = new BandTestKit();
            kit.Culture = "empire";
            kit.Gold = gold;
            kit.Troops.Troop("imperial_infantryman", 2, "empire", cost: 50);
            kit.Add(BandTestKit.Template("test:infantry", "imperial_infantryman", 10));
            var context = new ScriptContext(kit.World, kit.Modifiers, new State.AdventurerState(), kit.Clock, "test")
            {
                Recruitment = () => kit.Recruitment,
            };
            context.BandPicks["offered"] = "test:infantry";
            return (kit, context);
        }

        private static ScriptArgs Args(string xml) => new ScriptArgs(System.Xml.Linq.XElement.Parse(xml), "test.xml", new System.Collections.Generic.List<ContentIssue>());

        [Fact]
        public void ThePickedBandJoinsForTheCampPrice()
        {
            var (kit, context) = Offer(gold: 5000);
            var price = kit.Recruitment.Choice("test:infantry")!.Quote.Total;

            var result = new RecruitPickedBandEffect(Args("<Effect type=\"recruit_picked_band\" scope=\"offered\"/>")).Apply(context);

            Assert.True(price > 0, result.ToString());
            Assert.Equal(5000 - price, kit.Gold);
            Assert.Equal(1, kit.Ledger.Count);
        }

        [Fact]
        public void TooLittleGoldFailsTheCondition()
        {
            var (_, context) = Offer(gold: 0);

            var condition = new CanRecruitPickedBandCondition(Args("<Condition type=\"can_recruit_picked_band\" scope=\"offered\"/>"));

            Assert.False(condition.Evaluate(context).Passed);
        }
    }
}
