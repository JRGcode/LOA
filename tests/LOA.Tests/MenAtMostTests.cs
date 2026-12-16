using LOA.Services.Scripting;
using Xunit;

namespace LOA.Tests
{
    /// <summary>men_at_most: the small-company gate for discreet contracts.</summary>
    public sealed class MenAtMostTests
    {
        private readonly ScriptTestKit _kit = new ScriptTestKit();

        [Theory]
        [InlineData(10, true)]
        [InlineData(20, true)]
        [InlineData(21, false)]
        public void PassesOnlyForSmallCompanies(int men, bool passes)
        {
            var condition = _kit.Condition("<Condition type=\"men_at_most\" value=\"20\"/>");
            Assert.NotNull(condition);
            var context = _kit.Context();
            context.PlayerParty = new FakePlayerParty { HealthyMen = men };
            Assert.Equal(passes, condition!.Evaluate(context).Passed);
        }

        [Fact]
        public void FailsWithoutAParty()
        {
            var condition = _kit.Condition("<Condition type=\"men_at_most\" value=\"20\"/>");
            Assert.False(condition!.Evaluate(_kit.Context()).Passed);
        }

        [Fact]
        public void NeedsAValue()
        {
            Assert.Null(_kit.Condition("<Condition type=\"men_at_most\"/>"));
        }
    }
}
