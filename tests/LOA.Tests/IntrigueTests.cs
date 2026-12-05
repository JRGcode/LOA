using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using LOA.Services.Scripting;
using LOA.Systems.Intrigue;
using Xunit;

namespace LOA.Tests
{
    /// <summary>Lords, notables, crime and renown in memory, for intrigue (C21).</summary>
    internal sealed class FakeIntrigueWorld : IIntrigueWorld
    {
        public HashSet<string> Lords { get; } = new HashSet<string>(StringComparer.Ordinal);

        public HashSet<string> Notables { get; } = new HashSet<string>(StringComparer.Ordinal);

        public HashSet<string> Dead { get; } = new HashSet<string>(StringComparer.Ordinal);

        public List<string> Met { get; } = new List<string>();

        public Dictionary<string, float> Crime { get; } = new Dictionary<string, float>(StringComparer.Ordinal);

        public Dictionary<string, float> Renown { get; } = new Dictionary<string, float>(StringComparer.Ordinal);

        public bool IsAlive(string heroId) => !Dead.Contains(heroId);

        public bool IsLord(string heroId) => Lords.Contains(heroId);

        public bool IsNotable(string heroId) => Notables.Contains(heroId);

        public IReadOnlyList<string> MetHeroes() => Met;

        public bool AddCrime(string heroId, float amount, out string reason)
        {
            reason = string.Empty;
            Crime[heroId] = Math.Max(0, (Crime.TryGetValue(heroId, out var old) ? old : 0) + amount);
            return true;
        }

        public bool TryGetCrime(string heroId, out float crime, out string reason)
        {
            reason = Crime.ContainsKey(heroId) ? string.Empty : "they have no faction";
            return Crime.TryGetValue(heroId, out crime);
        }

        public bool AddRenown(string heroId, float amount, out string reason)
        {
            reason = string.Empty;
            Renown[heroId] = (Renown.TryGetValue(heroId, out var old) ? old : 0) + amount;
            return true;
        }
    }

    public sealed class IntrigueTests : IDisposable
    {
        private const string Player = "main_hero";
        private const string Lord = "lord_a";
        private const string Notable = "notable_b";

        private const string Debts = "<Secret id=\"a:debts\" weight=\"10\" favour=\"weak\" name=\"{=a_dn}Debts\" text=\"{=a_dt}{TARGET} owes\">"
            + "<Trait trait=\"honor\" perLevel=\"-3\"/><OnExpose><Effect type=\"add_renown\" value=\"-25\" scope=\"target\"/>"
            + "<Effect type=\"change_relation\" value=\"-10\" scope=\"target\"/></OnExpose></Secret>";

        private const string Lover = "<Secret id=\"a:lover\" weight=\"10\" favour=\"strong\" name=\"{=a_ln}Lover\" text=\"{=a_lt}{TARGET} loves\">"
            + "<Trait trait=\"valor\" perLevel=\"5\"/></Secret>";

        private readonly XmlPack _pack = new XmlPack();
        private readonly ScriptTestKit _kit = new ScriptTestKit();
        private readonly FakeHeroWorld _heroes = new FakeHeroWorld();
        private readonly FakeIntrigueWorld _game = new FakeIntrigueWorld();
        private readonly IntrigueState _state = new IntrigueState();
        private readonly ScriptedRandom _random = new ScriptedRandom();
        private readonly List<ScriptLine> _notes = new List<ScriptLine>();

        public IntrigueTests()
        {
            _kit.World.Heroes.UnionWith(new[] { Lord, Notable });
            _game.Lords.Add(Lord);
            _game.Notables.Add(Notable);
        }

        public void Dispose() => _pack.Dispose();

        private ContentSet Load(params (string Root, string Body)[] files)
        {
            var set = _pack.Load(files);
            Assert.True(set.ErrorCount == 0, string.Join(Environment.NewLine, set.Issues));
            return set;
        }

        private ContentSet Secrets(params string[] secrets) => Load(("Secrets", string.Concat(secrets)));

        private IntrigueService Service(ContentSet? set, bool enabled = true, bool withGame = true) =>
            new IntrigueService(set, _state, _kit.World, _heroes, withGame ? _game : null, _kit.Modifiers, _random, _kit.Clock, NewContext, _notes.Add, enabled);

        private ScriptContext NewContext(string sourceId)
        {
            var context = _kit.Context(sourceId);
            context.Heroes = _heroes;
            return context;
        }

        private SecretRecord Known(string heroId, string secretId)
        {
            var record = _state.SetSecret(heroId, secretId);
            record.Known = true;
            return record;
        }

        // ----- Saved state -----

        [Fact]
        public void StateSavesAndLoadsSecretsAndFavours()
        {
            var record = _state.SetSecret(Lord, "a:debts");
            record.Known = true;
            _state.SetSecret(Notable, null);
            _state.AddFavour(Lord, true, 0).LastUsedDay = 42.5;
            _state.AddFavour(Notable, false, 50);

            var lines = _state.Save();
            Assert.Equal(new[] { "X|lord_a|a:debts|1|0", "X|notable_b||0|0", "F|lord_a|strong|42.5|-1", "F|notable_b|weak|-1|110" }, lines);

            var loaded = new IntrigueState();
            Assert.Equal(0, loaded.Load(lines, 90));
            Assert.True(loaded.SecretOf(Lord)!.Known);
            Assert.Equal("a:debts", loaded.SecretOf(Lord)!.SecretId);
            Assert.Null(loaded.SecretOf(Notable)!.SecretId);
            Assert.True(loaded.FavourOf(Lord)!.Strong);
            Assert.Equal(42.5, loaded.FavourOf(Lord)!.LastUsedDay);
            Assert.False(loaded.FavourOf(Notable)!.Strong);
            Assert.Equal(110, loaded.FavourOf(Notable)!.ExpiresOn);
        }

        [Fact]
        public void DamagedSavedLinesAreSkipped()
        {
            var skipped = _state.Load(new[] { "X|lord_a|a:debts|2|0", "F|lord_a|medium|1", "F|lord_a|weak|soon", "X||a:debts|1|0", "Q|what", "", "F|notable_b|weak|-1" }, 100);
            Assert.Equal(6, skipped);
            Assert.Empty(_state.Secrets);
            Assert.Single(_state.Favours);
            Assert.Equal(160, _state.FavourOf(Notable)!.ExpiresOn);
        }

        [Fact]
        public void AStrongFavourReplacesAWeakOneButNotTheOtherWay()
        {
            _state.AddFavour(Lord, false, 0);
            Assert.True(_state.AddFavour(Lord, true, 10).Strong);
            Assert.True(_state.AddFavour(Lord, false, 100).Strong);
            Assert.Single(_state.Favours);
        }

        // ----- Favours -----

        [Fact]
        public void AQuestForALordOrNotableEarnsAMinorFavourOnce()
        {
            var intrigue = Service(Secrets(Debts));
            Assert.True(intrigue.QuestDone(Lord));
            Assert.False(_state.FavourOf(Lord)!.Strong);
            Assert.False(intrigue.QuestDone(Lord));
            Assert.True(intrigue.QuestDone(Notable));
            var notices = _notes.Where(n => n.Template.StartsWith("{=loa_intrigue_favour_minor_expires}", StringComparison.Ordinal)).ToList();
            Assert.Equal(2, notices.Count);
            Assert.All(notices, notice => Assert.Equal("60", notice.Variables["DAYS"]));
        }

        [Fact]
        public void QuestsFromOthersEarnNoFavour()
        {
            _kit.World.Heroes.Add("wanderer");
            _kit.World.Heroes.Add("dead_lord");
            _game.Lords.Add("dead_lord");
            _game.Dead.Add("dead_lord");
            var intrigue = Service(Secrets(Debts));
            Assert.False(intrigue.QuestDone(null));
            Assert.False(intrigue.QuestDone(Player));
            Assert.False(intrigue.QuestDone("wanderer"));
            Assert.False(intrigue.QuestDone("dead_lord"));
            Assert.False(intrigue.QuestDone("nobody"));
            Assert.False(Service(Secrets(Debts), enabled: false).QuestDone(Lord));
            Assert.Empty(_state.Favours);
        }

        [Fact]
        public void AWeakFavourIsSpentOnUse()
        {
            var intrigue = Service(Secrets(Debts));
            intrigue.AddFavour(Lord, false);
            Assert.True(intrigue.HasFavour(Lord, false));
            Assert.False(intrigue.HasFavour(Lord, true));
            Assert.True(intrigue.UseFavour(Lord, out _));
            Assert.Null(_state.FavourOf(Lord));
            Assert.False(intrigue.UseFavour(Lord, out var reason));
            Assert.Equal("they owe you no favour", reason);
        }

        [Fact]
        public void AMinorFavourCountsDownExpiresAndCanBeEarnedAgain()
        {
            var intrigue = Service(Secrets(Debts));
            Assert.True(intrigue.QuestDone(Notable));
            var minor = _state.FavourOf(Notable)!;
            intrigue.AddFavour(Lord, true);
            Assert.Equal(60, intrigue.DaysUntilExpiry(minor));

            _kit.Clock.Now += 59.9;
            Assert.Equal(1, intrigue.DaysUntilExpiry(minor));
            Assert.True(intrigue.HasFavour(Notable, false));

            _kit.Clock.Now = minor.ExpiresOn;
            Assert.Equal(0, intrigue.DaysUntilExpiry(minor));
            Assert.False(intrigue.HasFavour(Notable, false));
            Assert.False(intrigue.UseFavour(Notable, out _));
            Assert.True(intrigue.HasFavour(Lord, true));
            Assert.True(intrigue.QuestDone(Notable));

            _kit.Clock.Now += 60;
            intrigue.DailyTick();
            Assert.Null(_state.FavourOf(Notable));
            Assert.True(_state.FavourOf(Lord)!.Strong);
        }

        [Fact]
        public void LeverageRestsBetweenUses()
        {
            var intrigue = Service(Secrets(Debts));
            intrigue.AddFavour(Lord, true);
            Assert.True(intrigue.UseFavour(Lord, out _));
            Assert.NotNull(_state.FavourOf(Lord));
            Assert.False(intrigue.HasFavour(Lord, false));
            Assert.Equal(84, intrigue.RestDays(_state.FavourOf(Lord)!));
            Assert.False(intrigue.UseFavour(Lord, out var reason));
            Assert.Equal("your leverage over them is resting", reason);

            _kit.Clock.Now += 80.5;
            Assert.Equal(4, intrigue.RestDays(_state.FavourOf(Lord)!));
            _kit.Clock.Now += 3.5;
            Assert.Equal(0, intrigue.RestDays(_state.FavourOf(Lord)!));
            Assert.True(intrigue.HasFavour(Lord, true));
        }

        // ----- Secrets -----

        [Fact]
        public void HalfOfHeroesAreSeededWithASecretPickedByWeightAndTraits()
        {
            var set = Secrets(Debts, Lover);
            _heroes.SetTrait(Lord, "valor", 2);
            _heroes.SetTrait(Lord, "honor", 2);
            var intrigue = Service(set);
            Assert.Equal(4, intrigue.Weight(set.Secrets.Find("a:debts")!, Lord));
            Assert.Equal(20, intrigue.Weight(set.Secrets.Find("a:lover")!, Lord));

            _random.Ints(0, 5);
            Assert.Equal("a:lover", intrigue.Seed(Lord)!.SecretId);
            Assert.Equal("a:lover", intrigue.Seed(Lord)!.SecretId);

            _random.Ints(99);
            Assert.Null(intrigue.Seed(Notable)!.SecretId);
            Assert.Null(intrigue.Seed(Player));
            Assert.Null(intrigue.Seed("nobody"));
        }

        [Fact]
        public void ASecretWithNoWeightLeftIsNeverPicked()
        {
            var set = Secrets(Debts);
            _heroes.SetTrait(Lord, "honor", 4);
            _random.Ints(0);
            var intrigue = Service(set);
            Assert.Equal(0, intrigue.Weight(set.Secrets.Find("a:debts")!, Lord));
            Assert.Null(intrigue.Seed(Lord)!.SecretId);
        }

        [Fact]
        public void RevealingASecretMakesItKnownOnce()
        {
            var intrigue = Service(Secrets(Debts));
            _state.SetSecret(Lord, "a:debts");
            _state.SetSecret(Notable, null);
            Assert.False(intrigue.KnowsSecret(Lord, null));
            Assert.True(intrigue.RevealSecret(Lord, out _));
            Assert.True(intrigue.KnowsSecret(Lord, null));
            Assert.True(intrigue.KnowsSecret(Lord, "a:debts"));
            Assert.False(intrigue.KnowsSecret(Lord, "a:lover"));
            Assert.False(intrigue.RevealSecret(Lord, out var again));
            Assert.Equal("their secret is already known", again);
            Assert.False(intrigue.RevealSecret(Notable, out var none));
            Assert.Equal("they have no secret", none);
            Assert.Single(_notes);
        }

        [Fact]
        public void TheSpymasterRevealsAMetHerosSecretWithTheRevealChance()
        {
            var intrigue = Service(Secrets(Debts));
            _state.SetSecret(Lord, "a:debts");
            _game.Met.Add(Lord);

            intrigue.DailyTick();
            Assert.False(intrigue.KnowsSecret(Lord, null));

            _kit.Modifiers.Add(new Modifier(StatKeys.SecretReveal, 10, ModifierKind.Flat, "test", "Spymaster"));
            _random.Floats(0.2f);
            intrigue.DailyTick();
            Assert.False(intrigue.KnowsSecret(Lord, null));

            _random.Floats(0.05f).Ints(0);
            intrigue.DailyTick();
            Assert.True(intrigue.KnowsSecret(Lord, null));
        }

        [Fact]
        public void ExposingASecretRunsItsOnExposeAndUsesItUp()
        {
            var intrigue = Service(Secrets(Debts));
            Known(Lord, "a:debts");
            Assert.True(intrigue.Expose(Lord, out _));
            Assert.Equal(-25, _game.Renown[Lord]);
            Assert.Equal(-10, _heroes.Relations[Lord]);
            Assert.True(_state.SecretOf(Lord)!.Used);
            Assert.False(intrigue.KnowsSecret(Lord, null));
            Assert.False(intrigue.Expose(Lord, out var reason));
            Assert.Equal("their secret is already used", reason);
            Assert.False(intrigue.Expose(Notable, out reason));
            Assert.Equal("you know no secret of theirs", reason);
        }

        [Fact]
        public void HoldingASecretGivesAFavourOfItsStrength()
        {
            var intrigue = Service(Secrets(Debts, Lover));
            Known(Lord, "a:lover");
            Known(Notable, "a:debts");
            Assert.True(intrigue.MakeFavour(Lord, out _));
            Assert.True(intrigue.MakeFavour(Notable, out _));
            Assert.True(_state.FavourOf(Lord)!.Strong);
            Assert.False(_state.FavourOf(Notable)!.Strong);
            Assert.False(intrigue.MakeFavour(Lord, out _));
        }

        [Fact]
        public void ASecretNoLongerLoadedCannotBeUsed()
        {
            var intrigue = Service(Secrets(Debts));
            Known(Lord, "a:gone");
            Assert.False(intrigue.Expose(Lord, out var reason));
            Assert.Contains("no longer loaded", reason);
        }

        [Fact]
        public void IntrigueIsOffWithoutTheSwitchContentOrAGame()
        {
            var set = Secrets(Debts);
            Assert.True(Service(set).IsEnabled);
            Assert.False(Service(set, enabled: false).IsEnabled);
            Assert.False(Service(null).IsEnabled);
            Assert.False(Service(set, withGame: false).IsEnabled);
            Assert.False(Service(set, withGame: false).TryGetCrime(Lord, out _, out var reason));
            Assert.Equal("there is no game to act on", reason);
        }

        [Fact]
        public void ForgettingAHeroDropsTheirSecretAndFavour()
        {
            var intrigue = Service(Secrets(Debts));
            Known(Lord, "a:debts");
            intrigue.AddFavour(Lord, false);
            intrigue.ForgetHero(Lord);
            Assert.Empty(_state.Secrets);
            Assert.Empty(_state.Favours);
        }

        // ----- Secret content -----

        [Fact]
        public void ASecretLoadsWithItsTraitsAndEffects()
        {
            var secret = Secrets(Debts, Lover).Secrets.Find("a:debts")!;
            Assert.Equal(10, secret.Weight);
            Assert.False(secret.StrongFavour);
            Assert.Equal("honor", Assert.Single(secret.Traits).Trait);
            Assert.Equal(2, secret.OnExpose.Count);
        }

        [Theory]
        [InlineData("<Secret id=\"a:x\" favour=\"huge\" name=\"{=a_n}N\" text=\"{=a_t}T\"/>", "must be weak or strong")]
        [InlineData("<Secret id=\"a:x\" name=\"{=a_n}N\" text=\"{=a_t}T\"><Trait trait=\"greed\" perLevel=\"1\"/></Secret>", "trait must be one of")]
        [InlineData("<Secret id=\"a:x\" name=\"{=a_n}N\" text=\"{=a_t}T\"><Trait trait=\"honor\" perLevel=\"1\"/><Trait trait=\"honor\" perLevel=\"2\"/></Secret>", "named twice")]
        [InlineData("<Secret id=\"a:x\" name=\"{=a_n}N\" text=\"{=a_t}T\"><OnExpose/><OnExpose/></Secret>", "more than one")]
        [InlineData("<Secret id=\"a:x\" colour=\"red\" name=\"{=a_n}N\" text=\"{=a_t}T\"/>", "unknown attribute colour")]
        public void BadSecretsAreReported(string body, string message)
        {
            var set = _pack.Load(("Secrets", body));
            Assert.Contains(set.Issues, i => i.Message.Contains(message));
            Assert.Null(set.Secrets.Find("a:x"));
        }

        // ----- Conditions and effects -----

        private ScriptContext Target(IntrigueService intrigue, string heroId = Lord) => intrigue.TargetContext("test:intrigue", heroId);

        private EffectResult Run(string xml, ScriptContext context)
        {
            var effect = _kit.Effect(xml) ?? throw new InvalidOperationException(string.Join("; ", _kit.Issues));
            return effect.Apply(context);
        }

        [Fact]
        public void HasFavourChecksForAUsableFavour()
        {
            var intrigue = Service(Secrets(Debts));
            const string weak = "<Condition type=\"has_favour\" scope=\"target\"/>";
            const string strong = "<Condition type=\"has_favour\" scope=\"target\" strength=\"strong\"/>";
            Assert.False(_kit.Check(weak, Target(intrigue)).Passed);
            intrigue.AddFavour(Lord, false);
            Assert.True(_kit.Check(weak, Target(intrigue)).Passed);
            Assert.False(_kit.Check(strong, Target(intrigue)).Passed);
            Assert.False(_kit.Check(weak, _kit.Context()).Passed);
        }

        [Fact]
        public void KnowsSecretChecksAnyOrANamedSecret()
        {
            var intrigue = Service(Secrets(Debts));
            Known(Lord, "a:debts");
            Assert.True(_kit.Check("<Condition type=\"knows_secret\" scope=\"target\"/>", Target(intrigue)).Passed);
            Assert.True(_kit.Check("<Condition type=\"knows_secret\" scope=\"target\" secret=\"a:debts\"/>", Target(intrigue)).Passed);
            Assert.False(_kit.Check("<Condition type=\"knows_secret\" scope=\"target\" secret=\"a:lover\"/>", Target(intrigue)).Passed);
        }

        [Fact]
        public void CrimeAtLeastReadsTheCrimeWithTheirFaction()
        {
            var intrigue = Service(Secrets(Debts));
            const string xml = "<Condition type=\"crime_at_least\" value=\"30\" scope=\"target\"/>";
            Assert.False(_kit.Check(xml, Target(intrigue)).Passed);
            _game.Crime[Lord] = 29;
            Assert.False(_kit.Check(xml, Target(intrigue)).Passed);
            _game.Crime[Lord] = 30;
            Assert.True(_kit.Check(xml, Target(intrigue)).Passed);
            Assert.False(_kit.Check(xml, _kit.Context()).Passed);
        }

        [Theory]
        [InlineData("<Condition type=\"crime_at_least\" value=\"-1\"/>")]
        [InlineData("<Condition type=\"crime_at_least\"/>")]
        [InlineData("<Condition type=\"has_favour\" strength=\"huge\"/>")]
        public void BadIntrigueConditionsDoNotParse(string xml)
        {
            Assert.Null(_kit.Condition(xml));
            Assert.NotEmpty(_kit.Issues);
        }

        [Theory]
        [InlineData("<Effect type=\"add_crime\" value=\"0\"/>")]
        [InlineData("<Effect type=\"add_renown\"/>")]
        [InlineData("<Effect type=\"add_favour\" strength=\"huge\"/>")]
        public void BadIntrigueEffectsDoNotParse(string xml)
        {
            Assert.Null(_kit.Effect(xml));
            Assert.NotEmpty(_kit.Issues);
        }

        [Fact]
        public void CrimeAndRenownEffectsReachTheGame()
        {
            var intrigue = Service(Secrets(Debts));
            _game.Crime[Lord] = 50;
            Assert.True(Run("<Effect type=\"add_crime\" value=\"-100\" scope=\"target\"/>", Target(intrigue)).Applied);
            Assert.Equal(0, _game.Crime[Lord]);
            Assert.True(Run("<Effect type=\"add_renown\" value=\"-40\" scope=\"target\"/>", Target(intrigue)).Applied);
            Assert.Equal(-40, _game.Renown[Lord]);
            Assert.False(Run("<Effect type=\"add_crime\" value=\"10\" scope=\"target\"/>", _kit.Context()).Applied);
        }

        [Fact]
        public void FavourEffectsAddAndCallInFavours()
        {
            var intrigue = Service(Secrets(Debts));
            Assert.True(Run("<Effect type=\"add_favour\" scope=\"target\" strength=\"strong\"/>", Target(intrigue)).Applied);
            Assert.True(_state.FavourOf(Lord)!.Strong);
            Assert.False(Run("<Effect type=\"add_favour\"/>", Target(intrigue)).Applied);
            Assert.True(Run("<Effect type=\"use_favour\" scope=\"target\"/>", Target(intrigue)).Applied);
            Assert.False(Run("<Effect type=\"use_favour\" scope=\"target\"/>", Target(intrigue)).Applied);
        }

        [Fact]
        public void MinorAndMajorAreTheFavourTiers()
        {
            var intrigue = Service(Secrets(Debts));
            Assert.True(Run("<Effect type=\"add_favour\" scope=\"target\" strength=\"minor\"/>", Target(intrigue)).Applied);
            Assert.False(_state.FavourOf(Lord)!.Strong);
            Assert.True(Run("<Effect type=\"add_favour\" scope=\"target\" strength=\"major\"/>", Target(intrigue)).Applied);
            Assert.True(_state.FavourOf(Lord)!.Strong);
            Assert.Contains(_notes, n => n.Template.StartsWith("{=loa_intrigue_favour_major}", StringComparison.Ordinal));

            _kit.Condition("<Condition type=\"has_favour\" strength=\"huge\"/>");
            Assert.Contains(_kit.Issues, i => i.ToString().Contains("must be minor or major"));
        }

        [Fact]
        public void SecretEffectsRevealExposeAndHoldSecrets()
        {
            var intrigue = Service(Secrets(Debts, Lover));
            _state.SetSecret(Lord, "a:debts");
            _state.SetSecret(Notable, "a:lover");
            Assert.True(Run("<Effect type=\"reveal_secret\" scope=\"target\"/>", Target(intrigue)).Applied);
            Assert.True(Run("<Effect type=\"expose_secret\" scope=\"target\"/>", Target(intrigue)).Applied);
            Assert.Equal(-25, _game.Renown[Lord]);

            Assert.False(Run("<Effect type=\"secret_to_favour\" scope=\"target\"/>", Target(intrigue, Notable)).Applied);
            Assert.True(Run("<Effect type=\"reveal_secret\" scope=\"target\"/>", Target(intrigue, Notable)).Applied);
            Assert.True(Run("<Effect type=\"secret_to_favour\" scope=\"target\"/>", Target(intrigue, Notable)).Applied);
            Assert.True(_state.FavourOf(Notable)!.Strong);
        }

        [Fact]
        public void IntrigueScriptsDescribeThemselves()
        {
            var intrigue = Service(Secrets(Debts));
            var context = Target(intrigue);
            var effects = new[]
            {
                "<Effect type=\"add_crime\" value=\"-100\" scope=\"target\"/>", "<Effect type=\"add_renown\" value=\"5\" scope=\"target\"/>",
                "<Effect type=\"add_favour\" scope=\"target\"/>", "<Effect type=\"use_favour\" scope=\"target\"/>",
                "<Effect type=\"reveal_secret\" scope=\"target\"/>", "<Effect type=\"expose_secret\" scope=\"target\"/>",
                "<Effect type=\"secret_to_favour\" scope=\"target\"/>",
            };
            foreach (var xml in effects)
            {
                var line = ((IDescribedScript)_kit.Effect(xml)!).Describe(context);
                Assert.True(line != null && line.Template.StartsWith("{=loa_fx_", StringComparison.Ordinal), xml);
            }

            foreach (var xml in new[] { "<Condition type=\"has_favour\"/>", "<Condition type=\"knows_secret\"/>", "<Condition type=\"crime_at_least\" value=\"1\"/>" })
            {
                var line = ((IDescribedScript)_kit.Condition(xml)!).Describe(context);
                Assert.True(line != null && line.Template.StartsWith("{=loa_cond_", StringComparison.Ordinal), xml);
            }
        }

        // ----- Dialogues -----

        private const string FavourDialogue =
            "<Dialogue id=\"a:ask\" entry=\"lord\" start=\"ask\" title=\"{=a_dt}Ask\" entryText=\"{=a_de}About that favour\">"
            + "<EntryIf><Condition type=\"has_favour\" scope=\"target\"/></EntryIf>"
            + "<Node id=\"ask\" text=\"{=a_dn}Name it\">"
            + "<Option id=\"clear\" favour=\"target\" text=\"{=a_dc}Clear my name\"><ShowIf><Condition type=\"crime_at_least\" value=\"1\" scope=\"target\"/></ShowIf>"
            + "<Effects><Effect type=\"add_crime\" value=\"-100\" scope=\"target\"/></Effects></Option>"
            + "<Option id=\"friend\" favour=\"target\" text=\"{=a_df}Friendship\" next=\"thanks\"><Effects><Effect type=\"change_relation\" value=\"15\" scope=\"target\"/></Effects></Option>"
            + "<Option id=\"later\" text=\"{=a_dl}Later\"/>"
            + "</Node>"
            + "<Node id=\"thanks\" text=\"{=a_dy}I will remember\"><Option id=\"bye\" text=\"{=a_db}Farewell\"/></Node>"
            + "</Dialogue>";

        private DialogueSession Session(IntrigueService intrigue, ContentSet set) =>
            new DialogueSession(set.Dialogues.Find("a:ask")!, Target(intrigue), _random, intrigue);

        [Fact]
        public void ADialogueLoadsWithItsNodesAndFavourOptions()
        {
            var dialogue = Load(("Dialogues", FavourDialogue)).Dialogues.Find("a:ask")!;
            Assert.Equal("lord", dialogue.Entry);
            Assert.Equal(2, dialogue.Nodes.Count);
            Assert.NotNull(dialogue.EntryIf);
            Assert.Equal("target", dialogue.Node("ask")!.Options[0].Favour);
            Assert.Null(dialogue.Node("ask")!.Options[2].Favour);
        }

        [Theory]
        [InlineData("<Dialogue id=\"a:x\" start=\"a\"><Node id=\"a\" text=\"{=a_t}T\"><Option id=\"o\" favour=\"target\" text=\"{=a_o}O\"><Check skill=\"Charm\" difficulty=\"50\"/></Option></Node></Dialogue>", "can't have a check")]
        [InlineData("<Dialogue id=\"a:x\" start=\"b\"><Node id=\"a\" text=\"{=a_t}T\"><Option id=\"o\" text=\"{=a_o}O\"/></Node></Dialogue>", "is not one of its nodes")]
        [InlineData("<Dialogue id=\"a:x\" start=\"a\"><Node id=\"a\" text=\"{=a_t}T\"><Option id=\"o\" text=\"{=a_o}O\" next=\"z\"/></Node></Dialogue>", "is not one of its nodes")]
        [InlineData("<Dialogue id=\"a:x\" start=\"a\" entry=\"lord\"><Node id=\"a\" text=\"{=a_t}T\"><Option id=\"o\" text=\"{=a_o}O\"/></Node></Dialogue>", "needs entryText")]
        [InlineData("<Dialogue id=\"a:x\" start=\"a\" entry=\"anyone\" entryText=\"{=a_e}E\"><Node id=\"a\" text=\"{=a_t}T\"><Option id=\"o\" text=\"{=a_o}O\"/></Node></Dialogue>", "must be one of")]
        [InlineData("<Dialogue id=\"a:x\" start=\"a\"></Dialogue>", "needs at least one")]
        [InlineData("<Dialogue id=\"a:x\" start=\"a\"><Node id=\"a\" text=\"{=a_t}T\"><Option id=\"o\" text=\"{=a_o}O\"/></Node><Node id=\"a\" text=\"{=a_t}T\"><Option id=\"o\" text=\"{=a_o}O\"/></Node></Dialogue>", "defined twice")]
        public void BadDialoguesAreReported(string body, string message)
        {
            var set = _pack.Load(("Dialogues", body));
            Assert.Contains(set.Issues, i => !i.IsWarning && i.Message.Contains(message));
            Assert.Null(set.Dialogues.Find("a:x"));
        }

        [Fact]
        public void FavourOptionsHideUntilAFavourIsOwed()
        {
            var set = Load(("Dialogues", FavourDialogue));
            var intrigue = Service(set);
            Assert.Equal(new[] { "later" }, Session(intrigue, set).Options().Select(o => o.Id));

            intrigue.AddFavour(Lord, false);
            var options = Session(intrigue, set).Options();
            Assert.Equal(new[] { "friend", "later" }, options.Select(o => o.Id));
            Assert.True(options[0].View.IsFavour);
            Assert.Null(options[0].View.Odds);
            Assert.False(options[1].View.IsFavour);

            _game.Crime[Lord] = 20;
            Assert.Equal(new[] { "clear", "friend", "later" }, Session(intrigue, set).Options().Select(o => o.Id));
        }

        [Fact]
        public void ChoosingAFavourOptionSpendsTheFavourAndRunsItsEffects()
        {
            var set = Load(("Dialogues", FavourDialogue));
            var intrigue = Service(set);
            intrigue.AddFavour(Lord, false);
            var session = Session(intrigue, set);
            var step = session.Choose("friend")!;
            Assert.True(step.Success);
            Assert.False(step.Over);
            Assert.Equal("thanks", session.NodeId);
            Assert.Equal(15, _heroes.Relations[Lord]);
            Assert.Null(_state.FavourOf(Lord));
            Assert.True(session.Choose("bye")!.Over);
        }

        [Fact]
        public void LeverageCalledInRestsAndHidesItsOptions()
        {
            var set = Load(("Dialogues", FavourDialogue));
            var intrigue = Service(set);
            intrigue.AddFavour(Lord, true);
            Assert.NotNull(Session(intrigue, set).Choose("friend"));
            Assert.NotNull(_state.FavourOf(Lord));
            Assert.Equal(new[] { "later" }, Session(intrigue, set).Options().Select(o => o.Id));
            Assert.Null(Session(intrigue, set).Choose("friend"));
        }

        [Fact]
        public void TheWayOutKeepsTheFavour()
        {
            var set = Load(("Dialogues", FavourDialogue));
            var intrigue = Service(set);
            intrigue.AddFavour(Lord, false);
            Assert.True(Session(intrigue, set).Choose("later")!.Over);
            Assert.NotNull(_state.FavourOf(Lord));
        }
    }
}
