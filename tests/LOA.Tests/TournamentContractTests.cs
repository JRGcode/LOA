using System.IO;
using LOA.Services.Content;
using LOA.Services.Scripting;
using LOA.Systems.Contracts;
using Xunit;

namespace LOA.Tests
{
    public class TournamentContractTests
    {
        [Fact]
        public void TheShippedContractIsThreeStarsAndPostsOnlyByTheDaysRoll()
        {
            var set = new ContentLoader(ScriptTypeRegistry.CreateDefault()).Load(new[] { new PackSource("LOA", ShippedContent.LoaPack) });
            var contract = set.Contracts.Find("loa:tournament_champion")!;

            Assert.Equal(ContractType.Tournament, contract.Type);
            Assert.Equal(ContractTarget.TournamentTown, contract.Target);
            Assert.Equal(3, contract.TopTier);
            Assert.False(contract.SpawnsParties);
            Assert.Equal(0, contract.Tier(3)!.Renown);
        }
    }
}
