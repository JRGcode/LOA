using System.Collections.Generic;
using System.IO;
using System.Linq;
using LOA.Services.Content;
using LOA.Services.Scripting;
using LOA.Systems.Landing;
using LOA.Systems.Restoration;
using Xunit;

namespace LOA.Tests
{
    /// <summary>Kingdoms, clans and towns in memory, so the culture restorations run without the game.</summary>
    internal sealed class FakeRestoration : IRestorationWorld
    {
        public bool HasGame { get; set; } = true;

        public HashSet<string> Cultures { get; } = new HashSet<string> { "battania", "empire", "vlandia", "sturgia", "khuzait", "aserai" };

        public Dictionary<string, int> Kingdoms { get; } = new Dictionary<string, int>();

        public Dictionary<string, int> PlayerFiefs { get; } = new Dictionary<string, int>();

        public Dictionary<string, List<CultureHolder>> HolderLists { get; } = new Dictionary<string, List<CultureHolder>>();

        public Dictionary<string, RestorerClan> Restorers { get; } = new Dictionary<string, RestorerClan>();

        public List<string> WarsDeclared { get; } = new List<string>();

        public string? FailWith { get; set; }

        public string? RestoredCulture { get; private set; }

        public string? RestoredBy { get; private set; }

        public string? RestoredName { get; private set; }

        public List<string> RestoredEnemies { get; } = new List<string>();

        public int RestoredRelation { get; private set; }

        public bool CultureExists(string culture) => Cultures.Contains(culture);

        public int KingdomsOfCulture(string culture) => Kingdoms.TryGetValue(culture, out var n) ? n : 0;

        public int PlayerFiefsOfCulture(string culture) => PlayerFiefs.TryGetValue(culture, out var n) ? n : 0;

        public IReadOnlyList<CultureHolder> Holders(string culture) =>
            HolderLists.TryGetValue(culture, out var list) ? list : new List<CultureHolder>();

        public RestorerClan? Restorer(string culture) => Restorers.TryGetValue(culture, out var clan) ? clan : null;

        public bool DeclareWar(string factionId, out string reason)
        {
            if (FailWith != null)
            {
                reason = FailWith;
                return false;
            }

            WarsDeclared.Add(factionId);
            reason = string.Empty;
            return true;
        }

        public bool Restore(string culture, string restorerId, string realmName, IReadOnlyCollection<string> enemies, int relation,
            out string kingdomName, out int fiefsGiven, out string reason)
        {
            kingdomName = string.Empty;
            fiefsGiven = 0;
            if (FailWith != null)
            {
                reason = FailWith;
                return false;
            }

            RestoredCulture = culture;
            RestoredBy = restorerId;
            RestoredName = realmName;
            RestoredEnemies.AddRange(enemies);
            RestoredRelation = relation;
            kingdomName = realmName;
            fiefsGiven = PlayerFiefsOfCulture(culture);
            PlayerFiefs[culture] = 0;
            Kingdoms[culture] = KingdomsOfCulture(culture) + 1;
            reason = string.Empty;
            return true;
        }

        public void Hold(string culture, string faction, int fiefs, bool atWar = false)
        {
            if (!HolderLists.TryGetValue(culture, out var list))
            {
                HolderLists[culture] = list = new List<CultureHolder>();
            }

            list.Add(new CultureHolder(faction, faction, fiefs, atWar));
        }
    }

    public class RestorationTests
    {
        private readonly FakeRestoration _world = new FakeRestoration();
        private readonly List<ScriptLine> _notes = new List<ScriptLine>();
        private readonly ScriptTestKit _kit = new ScriptTestKit();
        private readonly FakeRealm _realm = new FakeRealm();

        private RestorationService Service(bool enabled = true) => new RestorationService(_world, enabled, _notes.Add);

        private void FallenBattania()
        {
            _world.Hold("battania", "vlandia_kingdom", 3);
            _world.Hold("battania", "sturgia_kingdom", 1, atWar: true);
            _world.PlayerFiefs["battania"] = 2;
            _world.Restorers["battania"] = new RestorerClan("clan_battania_3", "fen Derngil");
        }

        // --- The cause ------------------------------------------------------------------------------------------

        [Fact]
        public void TheCauseDeclaresWarOnEveryHolderNotAlreadyAtWar()
        {
            FallenBattania();

            var result = Service().DeclareWarOnHolders("culture:battania");

            Assert.True(result.Applied, result.Message);
            Assert.Equal(new[] { "vlandia_kingdom" }, _world.WarsDeclared);
            Assert.True(_world.Holders("battania").All(h => h.AtWarWithPlayer));
            var note = Assert.Single(_notes);
            Assert.StartsWith("{=loa_restore_war}", note.Template);
            Assert.Equal("@culture:battania", note.Variables["CULTURE"]);
            Assert.Equal("2", note.Variables["COUNT"]);
        }

        [Fact]
        public void TheCauseIsSkippedWhenOffOrWithNoHolders()
        {
            Assert.False(Service(enabled: false).DeclareWarOnHolders("battania").Applied);
            Assert.False(Service().DeclareWarOnHolders("battania").Applied);
            Assert.False(Service().DeclareWarOnHolders("atlantis").Applied);
            _world.HasGame = false;
            FallenBattania();
            Assert.False(Service().DeclareWarOnHolders("battania").Applied);
            Assert.Empty(_world.WarsDeclared);
            Assert.Empty(_notes);
        }

        [Fact]
        public void AFailedDeclarationIsLoggedAndTheRestGoOn()
        {
            FallenBattania();
            _world.FailWith = "truce";

            var result = Service().DeclareWarOnHolders("battania");

            Assert.True(result.Applied);
            Assert.Empty(_world.WarsDeclared);
            Assert.Equal("1", _notes.Single().Variables["COUNT"]);
        }

        // --- Restoring ------------------------------------------------------------------------------------------

        [Fact]
        public void RestoringHandsTheLandsToTheWorthiestClan()
        {
            FallenBattania();
            _world.Holders("battania")[0].AtWarWithPlayer = true;

            var result = Service().Restore("battania", "{=loa_restore_battania_realm_name}Battania");

            Assert.True(result.Applied, result.Message);
            Assert.Equal("battania", _world.RestoredCulture);
            Assert.Equal("clan_battania_3", _world.RestoredBy);
            Assert.Equal("{=loa_restore_battania_realm_name}Battania", _world.RestoredName);
            Assert.Equal(new[] { "vlandia_kingdom", "sturgia_kingdom" }, _world.RestoredEnemies);
            Assert.Equal(RestorationService.RestoreRelation, _world.RestoredRelation);
            var note = Assert.Single(_notes);
            Assert.StartsWith("{=loa_restore_done}", note.Template);
            Assert.Equal("2", note.Variables["COUNT"]);
            Assert.Equal("fen Derngil", note.Variables["CLAN"]);
        }

        [Fact]
        public void RestoringIsBlockedForEachReason()
        {
            Assert.Equal(RestoreBlock.Off, Service(enabled: false).CanRestore("battania"));
            Assert.Equal(RestoreBlock.UnknownCulture, Service().CanRestore("atlantis"));
            Assert.Equal(RestoreBlock.NoFiefs, Service().CanRestore("battania"));

            _world.PlayerFiefs["battania"] = 1;
            Assert.Equal(RestoreBlock.NoRestorer, Service().CanRestore("battania"));

            _world.Restorers["battania"] = new RestorerClan("clan_battania_3", "fen Derngil");
            Assert.Equal(RestoreBlock.None, Service().CanRestore("battania"));

            _world.HasGame = false;
            Assert.Equal(RestoreBlock.NoGame, Service().CanRestore("battania"));
        }

        [Fact]
        public void ABlockedOrFailedRestorationChangesNothing()
        {
            Assert.False(Service().Restore("battania", "x").Applied);
            Assert.Null(_world.RestoredBy);

            FallenBattania();
            _world.FailWith = "no kingdom manager";
            Assert.False(Service().Restore("battania", "x").Applied);
            Assert.Null(_world.RestoredBy);
            Assert.Empty(_notes);
        }

        [Fact]
        public void TheCountsReadTheWorld()
        {
            FallenBattania();
            _world.Kingdoms["empire"] = 3;
            var service = Service();

            Assert.Equal(3, service.KingdomsLeft("culture:empire"));
            Assert.Equal(0, service.KingdomsLeft("battania"));
            Assert.Equal(2, service.FiefsHeld("battania"));
            Assert.Equal(4, service.FiefsHeldByOthers("battania"));

            _world.HasGame = false;
            Assert.Equal(0, service.KingdomsLeft("empire"));
            Assert.Equal(0, service.FiefsHeldByOthers("battania"));
        }

        [Fact]
        public void EveryBlockHasALocalizedLine()
        {
            foreach (var block in new[] { RestoreBlock.None, RestoreBlock.Off, RestoreBlock.NoGame, RestoreBlock.UnknownCulture, RestoreBlock.NoFiefs, RestoreBlock.NoRestorer })
            {
                Assert.StartsWith("{=loa_", RestorationService.Line(block, "battania").Template);
                Assert.False(string.IsNullOrEmpty(RestorationService.Explain(block)));
            }
        }

        // --- Scripts --------------------------------------------------------------------------------------------

        private ScriptContext Context(RestorationService? restoration)
        {
            var context = _kit.Context();
            context.Restoration = restoration;
            context.Landing = new LandingService(_realm, _kit.Adventurers, true);
            return context;
        }

        [Fact]
        public void TheConditionsReadTheWorld()
        {
            FallenBattania();
            _world.Kingdoms["empire"] = 1;
            var context = Context(Service());

            Assert.True(_kit.Check("<Condition type=\"restoration_enabled\"/>", context).Passed);
            Assert.True(_kit.Check("<Condition type=\"culture_kingdoms_at_most\" culture=\"battania\" value=\"0\"/>", context).Passed);
            Assert.False(_kit.Check("<Condition type=\"culture_kingdoms_at_most\" culture=\"empire\" value=\"0\"/>", context).Passed);
            Assert.True(_kit.Check("<Condition type=\"culture_kingdoms_at_most\" culture=\"culture:empire\" value=\"1\"/>", context).Passed);
            Assert.True(_kit.Check("<Condition type=\"culture_fiefs_at_least\" culture=\"battania\" value=\"2\"/>", context).Passed);
            Assert.False(_kit.Check("<Condition type=\"culture_fiefs_at_least\" culture=\"battania\" value=\"3\"/>", context).Passed);
            Assert.True(_kit.Check("<Condition type=\"culture_fiefs_at_least\" culture=\"battania\" value=\"4\" held=\"others\"/>", context).Passed);
            Assert.False(_kit.Check("<Condition type=\"culture_fiefs_at_least\" culture=\"battania\" value=\"5\" held=\"others\"/>", context).Passed);
            Assert.True(_kit.Check("<Condition type=\"can_restore_kingdom\" culture=\"battania\"/>", context).Passed);
            Assert.False(_kit.Check("<Condition type=\"can_restore_kingdom\" culture=\"empire\"/>", context).Passed);
            Assert.Empty(_kit.Issues);
        }

        [Fact]
        public void TheConditionsFailWithoutRestoration()
        {
            FallenBattania();
            var context = Context(null);

            Assert.False(_kit.Check("<Condition type=\"restoration_enabled\"/>", context).Passed);
            Assert.False(_kit.Check("<Condition type=\"culture_kingdoms_at_most\" culture=\"battania\" value=\"0\"/>", context).Passed);
            Assert.False(_kit.Check("<Condition type=\"culture_fiefs_at_least\" culture=\"battania\" value=\"0\"/>", context).Passed);
            Assert.False(_kit.Check("<Condition type=\"can_restore_kingdom\" culture=\"battania\"/>", context).Passed);
            Assert.False(_kit.Check("<Condition type=\"restoration_enabled\"/>", Context(Service(enabled: false))).Passed);
        }

        [Fact]
        public void BadArgumentsAreErrors()
        {
            Assert.Null(_kit.Condition("<Condition type=\"culture_fiefs_at_least\" culture=\"battania\" value=\"1\" held=\"everyone\"/>"));
            Assert.Null(_kit.Condition("<Condition type=\"culture_kingdoms_at_most\" culture=\"battania\" value=\"-1\"/>"));
            Assert.Null(_kit.Condition("<Condition type=\"culture_kingdoms_at_most\" value=\"0\"/>"));
            Assert.Null(_kit.Effect("<Effect type=\"restore_kingdom\" culture=\"battania\" realm=\"Battania\"/>"));
            Assert.NotEmpty(_kit.Issues);
        }

        [Fact]
        public void ServesNoLiegeReadsTheStanding()
        {
            var context = Context(Service());
            foreach (var (standing, passes) in new[] { (RealmStanding.Independent, true), (RealmStanding.Ruler, true), (RealmStanding.Vassal, false), (RealmStanding.Mercenary, false) })
            {
                _realm.Standing = standing;
                Assert.Equal(passes, _kit.Check("<Condition type=\"serves_no_liege\"/>", context).Passed);
            }

            context.Landing = null;
            Assert.False(_kit.Check("<Condition type=\"serves_no_liege\"/>", context).Passed);
        }

        [Fact]
        public void TheEffectsDeclareWarAndRestore()
        {
            FallenBattania();
            var context = Context(Service());

            var war = _kit.Effect("<Effect type=\"declare_war_on_culture_holders\" culture=\"battania\"/>")!.Apply(context);
            Assert.True(war.Applied, war.Message);

            var restore = _kit.Effect("<Effect type=\"restore_kingdom\" culture=\"battania\" realm=\"{=loa_t}Battania\"/>")!.Apply(context);
            Assert.True(restore.Applied, restore.Message);
            Assert.Equal(2, _world.RestoredEnemies.Count);

            Assert.False(_kit.Effect("<Effect type=\"declare_war_on_culture_holders\" culture=\"battania\"/>")!.Apply(Context(null)).Applied);
        }

        // --- Shipped content ------------------------------------------------------------------------------------

        private static ContentSet LoadShipped()
        {
            var dir = Directory.GetCurrentDirectory();
            while (dir != null && !File.Exists(Path.Combine(dir, "LOA.sln")))
            {
                dir = Path.GetDirectoryName(dir);
            }

            return new ContentLoader(ScriptTypeRegistry.CreateDefault())
                .Load(new[] { new PackSource("LOA", Path.Combine(dir!, "src", "LOA.Content", "ModuleData", "LOA")) });
        }

        [Theory]
        [InlineData("battania")]
        [InlineData("vlandia")]
        [InlineData("sturgia")]
        [InlineData("khuzait")]
        [InlineData("aserai")]
        [InlineData("empire")]
        public void EachCultureShipsACauseAndARestoration(string culture)
        {
            var set = LoadShipped();
            var cause = set.Decisions.Find($"loa:restore_{culture}_cause");
            var realm = set.Decisions.Find($"loa:restore_{culture}_realm");
            Assert.NotNull(cause);
            Assert.NotNull(realm);
            Assert.Equal("calradia", cause!.Setting);
            Assert.Equal("calradia", realm!.Setting);
            Assert.True(cause.CooldownDays > 0);
            Assert.True(realm.CooldownDays > 0);
        }

        [Fact]
        public void TheShippedBattanianCauseNeedsTheRealmGone()
        {
            var set = LoadShipped();
            var cause = set.Decisions.Find("loa:restore_battania_cause")!;
            FallenBattania();
            _world.Kingdoms["battania"] = 1;
            var context = Context(Service());

            Assert.False(cause.ValidIf!.Evaluate(context).Passed);
        }
    }
}
