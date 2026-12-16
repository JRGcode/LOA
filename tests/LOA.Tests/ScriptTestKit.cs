using System;
using System.Collections.Generic;
using System.Xml.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using LOA.Services.Scripting;
using LOA.State;

namespace LOA.Tests
{
    /// <summary>A game world in memory, so conditions and effects run without Bannerlord.</summary>
    internal sealed class FakeWorld : IGameWorld
    {
        public string? MainHeroId { get; set; } = "main_hero";

        public HashSet<string> Heroes { get; } = new HashSet<string> { "main_hero" };

        public Dictionary<string, int> Gold { get; } = new Dictionary<string, int>();

        public Dictionary<string, string> Clans { get; } = new Dictionary<string, string>();

        public Dictionary<string, string> Cultures { get; } = new Dictionary<string, string>();

        public Dictionary<string, int> Skills { get; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<(string Hero, string Skill), int> SkillXp { get; } = new Dictionary<(string, string), int>();

        public bool HeroExists(string heroId) => Heroes.Contains(heroId);

        public int GetGold(string heroId) => Gold.TryGetValue(heroId, out var gold) ? gold : 0;

        public void ChangeGold(string heroId, int amount) => Gold[heroId] = Math.Max(0, GetGold(heroId) + amount);

        public string? GetClanId(string heroId) => Clans.TryGetValue(heroId, out var clan) ? clan : null;

        public string? GetCultureId(string heroId) => Cultures.TryGetValue(heroId, out var culture) ? culture : null;

        public bool TryGetSkill(string heroId, string skillId, out int value)
        {
            return Skills.TryGetValue(heroId + ":" + skillId, out value) || Skills.TryGetValue(skillId, out value);
        }

        public Dictionary<string, int> FocusPoints { get; } = new Dictionary<string, int>();

        public bool TryAddFocusPoints(string heroId, int points)
        {
            if (!HeroExists(heroId) || points <= 0)
            {
                return false;
            }

            FocusPoints[heroId] = (FocusPoints.TryGetValue(heroId, out var previous) ? previous : 0) + points;
            return true;
        }

        public Dictionary<string, int> AttributePoints { get; } = new Dictionary<string, int>();
        public Dictionary<string, int> Attributes { get; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, int> Focus { get; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        public bool TryAddAttributePoints(string heroId, int points)
        {
            if (!HeroExists(heroId) || points <= 0)
            {
                return false;
            }

            AttributePoints[heroId] = (AttributePoints.TryGetValue(heroId, out var previous) ? previous : 0) + points;
            return true;
        }

        // The fake knows only the attributes and skills a test lists, with the game's caps of 10 and 5.
        public bool TryGetAttribute(string heroId, string attributeId, out int value) => Attributes.TryGetValue(attributeId, out value);

        public bool TryAddAttribute(string heroId, string attributeId, int amount) => Raise(Attributes, heroId, attributeId, amount, 10);

        public bool TryGetFocus(string heroId, string skillId, out int value) => Focus.TryGetValue(skillId, out value);

        public bool TryAddFocus(string heroId, string skillId, int amount) => Raise(Focus, heroId, skillId, amount, 5);

        private bool Raise(Dictionary<string, int> values, string heroId, string id, int amount, int max)
        {
            if (!HeroExists(heroId) || amount <= 0 || !values.TryGetValue(id, out var value) || value >= max)
            {
                return false;
            }

            values[id] = Math.Min(max, value + amount);
            return true;
        }

        public bool TryAddSkillXp(string heroId, string skillId, int amount)
        {
            if (!HeroExists(heroId) || !TryGetSkill(heroId, skillId, out _) || amount <= 0)
            {
                return false;
            }

            var key = (heroId, skillId);
            SkillXp[key] = (SkillXp.TryGetValue(key, out var previous) ? previous : 0) + amount;
            return true;
        }
    }

    internal sealed class FakeClock : IGameClock
    {
        public double Now { get; set; } = 100;
    }

    /// <summary>One test's world, services and parser.</summary>
    internal sealed class ScriptTestKit
    {
        public ScriptTestKit()
        {
            Modifiers = new ModifierService(Clock);
        }

        public FakeWorld World { get; } = new FakeWorld();

        public FakeClock Clock { get; } = new FakeClock();

        public ModifierService Modifiers { get; }

        public AdventurerState Adventurers { get; } = new AdventurerState();

        public ScriptTypeRegistry Types { get; } = ScriptTypeRegistry.CreateDefault();

        public List<ContentIssue> Issues { get; } = new List<ContentIssue>();

        public ScriptContext Context(string sourceId = "test:source", IScriptLibrary? library = null) =>
            new ScriptContext(World, Modifiers, Adventurers, Clock, sourceId) { Library = library };

        public ScriptParser Parser(bool allowPlainText = false) => new ScriptParser(Types) { AllowPlainText = allowPlainText };

        public ICondition? Condition(string xml, bool allowPlainText = false) =>
            Parser(allowPlainText).ParseCondition(Parse(xml), "test.xml", Issues);

        public IEffect? Effect(string xml, bool allowPlainText = false) =>
            Parser(allowPlainText).ParseEffect(Parse(xml), "test.xml", Issues);

        public ConditionResult Check(string xml, ScriptContext? context = null)
        {
            var condition = Condition(xml) ?? throw new InvalidOperationException("Did not parse: " + string.Join("; ", Issues));
            return condition.Evaluate(context ?? Context());
        }

        public static XElement Parse(string xml) => XElement.Parse(xml, LoadOptions.SetLineInfo);
    }
}
