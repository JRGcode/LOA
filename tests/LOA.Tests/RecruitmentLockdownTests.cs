using LOA.Services;
using LOA.State;
using LOA.Systems.Recruitment;
using Xunit;

namespace LOA.Tests
{
    public class AdventurerStateTests
    {
        [Fact]
        public void SetFlagsAndUnflagsAClan()
        {
            var state = new AdventurerState();

            Assert.False(state.IsAdventurer("player_faction"));
            Assert.True(state.Set("player_faction", true));
            Assert.True(state.IsAdventurer("player_faction"));
            Assert.False(state.Set("player_faction", true));
            Assert.True(state.Set("player_faction", false));
            Assert.False(state.IsAdventurer("player_faction"));
        }

        [Fact]
        public void NullAndUnknownIdsAreNotAdventurers()
        {
            var state = new AdventurerState();
            state.Set("player_faction", true);

            Assert.False(state.IsAdventurer(null));
            Assert.False(state.IsAdventurer("clan_empire_south_1"));
        }

        [Fact]
        public void BlankIdIsRejected()
        {
            Assert.Throws<System.ArgumentException>(() => new AdventurerState().Set(" ", true));
        }

        [Fact]
        public void SaveRoundTripKeepsTheSameClans()
        {
            var state = new AdventurerState();
            state.Set("b_clan", true);
            state.Set("a_clan", true);

            var saved = state.ToList();
            var loaded = new AdventurerState();
            loaded.Load(saved);

            Assert.Equal(new[] { "a_clan", "b_clan" }, saved);
            Assert.Equal(saved, loaded.ToList());
        }

        [Fact]
        public void LoadReplacesAndSkipsBlanks()
        {
            var state = new AdventurerState();
            state.Set("old", true);

            state.Load(new[] { "new", "", null! });

            Assert.Equal(new[] { "new" }, state.ToList());
        }

        [Fact]
        public void LoadNullEmptiesTheSet()
        {
            var state = new AdventurerState();
            state.Set("old", true);

            state.Load(null);

            Assert.Equal(0, state.Count);
        }

        [Fact]
        public void ChangedFiresOnlyOnRealChanges()
        {
            var state = new AdventurerState();
            var count = 0;
            state.Changed += () => count++;

            state.Set("a", true);
            state.Set("a", true);
            state.Set("a", false);
            state.Set("a", false);

            Assert.Equal(2, count);
        }
    }

    public class RecruitmentLockdownTests
    {
        private static DefaultLoaSettings Settings(bool lockdown, bool prisoners)
            => new DefaultLoaSettings { RecruitmentLockdown = lockdown, LockdownIncludesPrisoners = prisoners };

        [Theory]
        // lockdown, prisoners, adventurer -> volunteers closed, prisoners closed
        [InlineData(true, true, true, true, true)]
        [InlineData(true, false, true, true, false)]
        [InlineData(false, true, true, false, false)]
        [InlineData(false, false, true, false, false)]
        [InlineData(true, true, false, false, false)]
        [InlineData(true, false, false, false, false)]
        public void RulesFollowTheSettingsAndTheFlag(bool lockdown, bool prisoners, bool adventurer, bool volunteersClosed, bool prisonersClosed)
        {
            var settings = Settings(lockdown, prisoners);

            Assert.Equal(volunteersClosed, RecruitmentLockdown.ClosesVolunteers(settings, adventurer));
            Assert.Equal(prisonersClosed, RecruitmentLockdown.ClosesPrisoners(settings, adventurer));
        }

        [Fact]
        public void DefaultsAreTheFullLockdown()
        {
            var settings = new DefaultLoaSettings();

            Assert.True(RecruitmentLockdown.ClosesVolunteers(settings, true));
            Assert.True(RecruitmentLockdown.ClosesPrisoners(settings, true));
        }

        [Theory]
        // company, npc adventurers on, bands on, lockdown -> closed. The player's lockdown doesn't matter.
        [InlineData(true, true, true, false, true)]
        [InlineData(true, true, true, true, true)]
        [InlineData(true, false, true, true, false)]
        [InlineData(true, true, false, true, false)]
        [InlineData(false, true, true, true, false)]
        public void NpcCompaniesNeverRecruitWhileTheyUseBands(bool company, bool npc, bool bands, bool lockdown, bool closed)
        {
            var settings = new DefaultLoaSettings
            {
                NpcAdventurersEnabled = npc, BandsEnabled = bands, RecruitmentLockdown = lockdown, LockdownIncludesPrisoners = false,
            };
            Assert.Equal(closed, RecruitmentLockdown.ClosesNpcCompany(settings, company));
        }

        [Theory]
        [InlineData(true, true, "on (volunteers and prisoners)")]
        [InlineData(true, false, "volunteers only")]
        [InlineData(false, true, "off")]
        public void DescribeNamesTheMode(bool lockdown, bool prisoners, string expected)
        {
            Assert.Equal(expected, RecruitmentLockdown.Describe(Settings(lockdown, prisoners)));
        }

        [Fact]
        public void LoaServicesStartsEachCampaignWithEmptyAdventurerState()
        {
            LoaServices.Initialize(new SeededRandom(1), new FixedClock());
            LoaServices.Adventurers.Set("player_faction", true);

            LoaServices.Initialize(new SeededRandom(1), new FixedClock());

            Assert.Equal(0, LoaServices.Adventurers.Count);
        }

        private sealed class FixedClock : IGameClock
        {
            public double Now => 0;
        }
    }
}
