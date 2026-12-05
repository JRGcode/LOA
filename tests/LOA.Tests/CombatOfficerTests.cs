using System;
using System.Linq;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using LOA.Systems.Camp;
using Xunit;

namespace LOA.Tests
{
    /// <summary>Batch 5: combat officer posts, the purposes they need, and the battle numbers their stats give.</summary>
    public sealed class CombatOfficerTests : IDisposable
    {
        private const string Content =
            "<Purpose id=\"a:brigand\" order=\"1\" name=\"{=a_b}Brigand\"><Modifier stat=\"party_speed\" value=\"0.01\"/></Purpose>\n"
            + "<Purpose id=\"a:explorer\" order=\"2\" name=\"{=a_e}Explorer\"><Modifier stat=\"party_speed\" value=\"0.01\"/></Purpose>\n"
            + "<Officer id=\"a:sword_master\" order=\"10\" skill=\"OneHanded\" name=\"{=a_sm}Sword master\">\n"
            + "  <Modifier stat=\"party_hero_skill_one_handed\" min=\"0.02\" max=\"0.20\"/>\n"
            + "</Officer>\n"
            + "<Officer id=\"a:champion\" order=\"20\" skill=\"TwoHanded\" purpose=\"a:brigand a:explorer a:brigand\" name=\"{=a_ch}Champion\">\n"
            + "  <Modifier stat=\"swing_damage_two_handed\" min=\"0.02\" max=\"0.12\"/>\n"
            + "</Officer>\n"
            + "<Officer id=\"a:bowman\" order=\"30\" skill=\"Bow\" purpose=\"a:explorer\" name=\"{=a_bo}Bowman\">\n"
            + "  <Modifier stat=\"troop_hit_points_archers\" min=\"1\" max=\"11\" kind=\"flat\"/>\n"
            + "</Officer>";

        private const double Year = 84;

        private readonly CampPack _pack = new CampPack();
        private readonly ScriptTestKit _kit = new ScriptTestKit();
        private readonly CampState _state = new CampState();
        private readonly FakePartyHeroes _heroes = new FakePartyHeroes();
        private readonly ContentSet _set;
        private readonly CampService _camp;

        public CombatOfficerTests()
        {
            _set = _pack.Load(Content);
            Assert.True(_set.Issues.Count == 0, string.Join(Environment.NewLine, _set.Issues));
            _heroes.Add("ulric", "Ulric", ("TwoHanded", 300), ("Bow", 300));
            _camp = new CampService(_state, _set.CampUpgrades, _set.CampPurposes, _kit.World, _kit.Modifiers, _kit.Clock, Year,
                _set.CampOfficers, _heroes, true);
            _kit.World.Gold["main_hero"] = 10000; // a second purpose costs gold
        }

        public void Dispose() => _pack.Dispose();

        private CampOfficerTemplate Post(string id) => _camp.FindOfficer(id)!;

        [Fact]
        public void APostLoadsItsPurposesOnceEach()
        {
            Assert.Empty(Post("a:sword_master").Purposes);
            Assert.Equal(new[] { "a:brigand", "a:explorer" }, Post("a:champion").Purposes.ToArray());
            Assert.True(Post("a:sword_master").FitsPurpose(null));
            Assert.False(Post("a:champion").FitsPurpose(null));
            Assert.True(Post("a:champion").FitsPurpose("a:explorer"));
            Assert.False(Post("a:bowman").FitsPurpose("a:brigand"));
        }

        [Fact]
        public void APurposePostIsClosedUntilTheCompanyHasThePurpose()
        {
            Assert.True(_camp.IsPostOpen(Post("a:sword_master")));
            Assert.False(_camp.IsPostOpen(Post("a:champion")));
            Assert.Equal(CampFailure.PostClosed, _camp.AssignOfficer("a:champion", "ulric").Failure);

            Assert.True(_camp.ChoosePurpose("a:brigand").Ok);

            Assert.True(_camp.IsPostOpen(Post("a:champion")));
            Assert.False(_camp.IsPostOpen(Post("a:bowman")));
            Assert.True(_camp.AssignOfficer("a:champion", "ulric").Ok);
            Assert.True(_kit.Modifiers.Calculate(StatKeys.SwingDamageTwoHanded).PercentTotal > 0f);
        }

        [Fact]
        public void ChangingToAnotherPurposeKeepsTheHolderButStopsTheBonus()
        {
            Assert.True(_camp.ChoosePurpose("a:explorer").Ok);
            Assert.True(_camp.AssignOfficer("a:bowman", "ulric").Ok);
            Assert.True(_kit.Modifiers.Calculate(StatKeys.TroopHitPointsArchers).FlatTotal > 0f);

            _camp.ResetPurposeCooldown();
            Assert.True(_camp.ChoosePurpose("a:brigand").Ok);

            Assert.Equal("ulric", _camp.OfficerOf("a:bowman"));
            Assert.False(_camp.IsPostOpen(Post("a:bowman")));
            Assert.Equal(0f, _kit.Modifiers.Calculate(StatKeys.TroopHitPointsArchers).FlatTotal);
        }

        [Fact]
        public void ABadPurposeIdIsAnError()
        {
            using var pack = new CampPack();
            var set = pack.Load("<Officer id=\"a:x\" skill=\"Bow\" purpose=\"Brigand\"><Modifier stat=\"party_hero_skill_bow\" min=\"0\" max=\"0.1\"/></Officer>");
            Assert.Contains(set.Issues, i => i.Message.Contains("purpose \"Brigand\""));
        }
    }

    /// <summary>Batch 5: the battle numbers PartyCombat works out from the combat officers' stats.</summary>
    public sealed class PartyCombatTests
    {
        private sealed class FakeClock : LOA.Services.IGameClock
        {
            public double Now { get; set; } = 100;
        }

        private static ModifierService Service(params (string Stat, float Value, ModifierKind Kind)[] mods)
        {
            var service = new ModifierService(new FakeClock());
            var n = 0;
            foreach (var (stat, value, kind) in mods)
            {
                service.Add(new Modifier(stat, value, kind, "src" + n++, "{=loa_test}Test"));
            }

            return service;
        }

        [Fact]
        public void TroopHitPointsAddTheGeneralTheKindAndTheVeteranStats()
        {
            var service = Service((StatKeys.TroopHitPoints, 2f, ModifierKind.Flat), (StatKeys.TroopHitPointsInfantry, 5f, ModifierKind.Flat),
                (StatKeys.TroopHitPointsCavalry, 7f, ModifierKind.Flat), (StatKeys.TroopHitPointsVeterans, 3f, ModifierKind.Flat));

            Assert.Equal(7f, PartyCombat.TroopHitPoints(service, mounted: false, ranged: false, tier: 2));
            Assert.Equal(10f, PartyCombat.TroopHitPoints(service, mounted: false, ranged: false, tier: 5));
            Assert.Equal(9f, PartyCombat.TroopHitPoints(service, mounted: true, ranged: false, tier: 1));
            Assert.Equal(2f, PartyCombat.TroopHitPoints(service, mounted: false, ranged: true, tier: 1));
        }

        [Fact]
        public void TroopHitPointsNeverGoBelowNothing() =>
            Assert.Equal(0f, PartyCombat.TroopHitPoints(Service((StatKeys.TroopHitPoints, -20f, ModifierKind.Flat)), false, false, 1));

        [Fact]
        public void AHeroSkillRisesByItsPercentAndOtherSkillsStayThem()
        {
            var service = Service((StatKeys.PartyHeroSkillOneHanded, 0.15f, ModifierKind.Percent));

            Assert.Equal(115, PartyCombat.HeroSkill(service, "OneHanded", 100));
            Assert.Equal(12, PartyCombat.HeroSkill(service, "OneHanded", 10)); // 11.5 rounds away from zero
            Assert.Equal(100, PartyCombat.HeroSkill(service, "TwoHanded", 100));
            Assert.Equal(100, PartyCombat.HeroSkill(service, "Trade", 100));
        }

        [Fact]
        public void TheSkillStatIsCappedAtFiftyPercent() =>
            Assert.Equal(150, PartyCombat.HeroSkill(Service((StatKeys.PartyHeroSkillBow, 0.9f, ModifierKind.Percent)), "Bow", 100));

        [Fact]
        public void MeleeDamageFollowsTheWeaponAndTheStrike()
        {
            var service = Service((StatKeys.SwingDamagePolearm, 0.10f, ModifierKind.Percent), (StatKeys.ThrustDamagePolearm, 0.20f, ModifierKind.Percent),
                (StatKeys.SwingDamageOneHanded, 0.05f, ModifierKind.Percent));

            Assert.Equal(1.10f, PartyCombat.MeleeFactor(service, "Polearm", swing: true), 4);
            Assert.Equal(1.20f, PartyCombat.MeleeFactor(service, "Polearm", swing: false), 4);
            Assert.Equal(1.05f, PartyCombat.MeleeFactor(service, "OneHanded", swing: true), 4);
            Assert.Equal(1f, PartyCombat.MeleeFactor(service, "OneHanded", swing: false));
            Assert.Equal(1f, PartyCombat.MeleeFactor(service, "Bow", swing: true));
        }

        [Fact]
        public void HorseSpeedIsCappedAtAQuarter()
        {
            Assert.Equal(1.08f, PartyCombat.MountSpeedFactor(Service((StatKeys.CavalryMountSpeed, 0.08f, ModifierKind.Percent))), 4);
            Assert.Equal(1.25f, PartyCombat.MountSpeedFactor(Service((StatKeys.CavalryMountSpeed, 0.6f, ModifierKind.Percent))), 4);
            Assert.Equal(1f, PartyCombat.MountSpeedFactor(Service()));
        }

        [Theory]
        [InlineData("OneHanded", StatKeys.PartyHeroSkillOneHanded)]
        [InlineData("Polearm", StatKeys.PartyHeroSkillPolearm)]
        [InlineData("Riding", StatKeys.PartyHeroSkillRiding)]
        [InlineData("Athletics", StatKeys.PartyHeroSkillAthletics)]
        public void EachWeaponSkillHasItsHeroStat(string skill, string key) => Assert.Equal(key, StatKeys.PartyHeroSkillOf(skill));

        [Fact]
        public void EveryNewStatHasAName()
        {
            var keys = new[]
            {
                StatKeys.PartyHeroHitPoints, StatKeys.PartyHeroSkillOneHanded, StatKeys.PartyHeroSkillTwoHanded, StatKeys.PartyHeroSkillPolearm,
                StatKeys.PartyHeroSkillBow, StatKeys.PartyHeroSkillCrossbow, StatKeys.PartyHeroSkillThrowing, StatKeys.PartyHeroSkillRiding,
                StatKeys.PartyHeroSkillAthletics, StatKeys.TroopHitPoints, StatKeys.TroopHitPointsInfantry, StatKeys.TroopHitPointsArchers,
                StatKeys.TroopHitPointsCavalry, StatKeys.TroopHitPointsHorseArchers, StatKeys.TroopHitPointsVeterans, StatKeys.SwingDamageOneHanded,
                StatKeys.SwingDamageTwoHanded, StatKeys.SwingDamagePolearm, StatKeys.ThrustDamagePolearm, StatKeys.CavalryMountSpeed,
            };
            Assert.All(keys, k => Assert.StartsWith("{=loa_stat_", CampTexts.StatNameTemplate(k)));
        }
    }
}
