using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using LOA.Services.Scripting;
using LOA.Services.Scripting.Builtins;
using Xunit;

namespace LOA.Tests
{
    public class DevelopmentScriptTests
    {
        private static ScriptArgs Args(string xml) => new ScriptArgs(XElement.Parse(xml), "test.xml", new System.Collections.Generic.List<ContentIssue>());

        private static ScriptTestKit Kit() => new ScriptTestKit();

        // add_focus_points worked in the game but was missing from the schema, so content using it failed the XML check.
        [Fact]
        public void EveryRegisteredEffectAndConditionIsInTheSchema()
        {
            var folder = new DirectoryInfo(AppContext.BaseDirectory);
            while (folder != null && !File.Exists(Path.Combine(folder.FullName, "LOA.sln")))
            {
                folder = folder.Parent;
            }

            var schema = XDocument.Load(Path.Combine(folder!.FullName, "schemas", "shared", "Scripting.xsd"));
            var listed = new HashSet<string>(schema.Descendants().Where(e => e.Name.LocalName == "enumeration")
                .Select(e => (string)e.Attribute("value")!));
            // Read from the source: listing the assembly's types would need the game's assemblies loaded.
            var registered = Directory.GetFiles(Path.Combine(folder.FullName, "src", "LOA.Core"), "*.cs", SearchOption.AllDirectories)
                .SelectMany(file => Regex.Matches(File.ReadAllText(file), "\\[Loa(?:Effect|Condition)\\(\"([a-z0-9_]+)\"").Cast<Match>())
                .Select(match => match.Groups[1].Value)
                .ToList();

            Assert.NotEmpty(registered);
            Assert.DoesNotContain(registered, name => !listed.Contains(name));
        }

        [Fact]
        public void AttributeRisesToTheGamesMaximumAndIsChecked()
        {
            var kit = Kit();
            kit.World.Attributes["vigor"] = 9;
            var effect = new AddAttributeEffect(Args("<Effect type=\"add_attribute\" attribute=\"vigor\" value=\"3\"/>"));
            var condition = new AttributeAtLeastCondition(Args("<Condition type=\"attribute_at_least\" attribute=\"vigor\" value=\"10\"/>"));

            Assert.False(condition.Evaluate(kit.Context()).Passed);
            effect.Apply(kit.Context());

            Assert.Equal(10, kit.World.Attributes["vigor"]);
            Assert.True(condition.Evaluate(kit.Context()).Passed);
        }

        [Fact]
        public void FocusRisesToTheGamesMaximumAndIsChecked()
        {
            var kit = Kit();
            kit.World.Focus["Bow"] = 4;
            var effect = new AddFocusEffect(Args("<Effect type=\"add_focus\" skill=\"Bow\" value=\"2\"/>"));
            var condition = new FocusAtLeastCondition(Args("<Condition type=\"focus_at_least\" skill=\"Bow\" value=\"5\"/>"));

            Assert.False(condition.Evaluate(kit.Context()).Passed);
            effect.Apply(kit.Context());

            Assert.Equal(5, kit.World.Focus["Bow"]);
            Assert.True(condition.Evaluate(kit.Context()).Passed);
        }

        [Fact]
        public void UnspentAttributePointsAreGiven()
        {
            var kit = Kit();

            new AddAttributePointsEffect(Args("<Effect type=\"add_attribute_points\" value=\"2\"/>")).Apply(kit.Context());

            Assert.Equal(2, kit.World.AttributePoints["main_hero"]);
        }

        [Fact]
        public void LighterWeaponsMakeTheHeroFasterAndHeavierOnesSlower()
        {
            Assert.Equal(1f, PersonalGear.SpeedForWeaponWeight(80f, 20f, 10f, 1f), 4);
            Assert.Equal(190f / 185f, PersonalGear.SpeedForWeaponWeight(80f, 20f, 10f, 0.5f), 4);
            Assert.True(PersonalGear.SpeedForWeaponWeight(80f, 20f, 10f, 1.5f) < 1f);
        }

        [Fact]
        public void WeaponsNeverWeighLessThanHalf()
        {
            Assert.Equal(0.5f, PersonalGear.WeightFactor(0.1f), 4);
            Assert.Equal(1.2f, PersonalGear.WeightFactor(1.2f), 4);
        }

        [Fact]
        public void EveryNewGearStatIsInTheCatalogue()
        {
            var known = StatCatalog.Defaults.Select(d => d.Key).ToList();
            foreach (var key in new[]
            {
                StatKeys.PersonalMissileSpeed, StatKeys.PersonalHandling, StatKeys.PersonalWeaponWeight, StatKeys.PersonalAmmunition,
                StatKeys.PersonalShieldHitPoints, StatKeys.PersonalMountCharge, StatKeys.PersonalMountHitPoints,
            })
            {
                Assert.Contains(key, known);
            }
        }
    }
}
