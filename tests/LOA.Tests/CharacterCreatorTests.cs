using System;
using System.Collections.Generic;
using CharacterCreator.Api;
using CharacterCreator.Creation;
using Xunit;

namespace LOA.Tests
{
    /// <summary>Character Creator's game-free parts: its rules, its rich text and the API other mods plug into.</summary>
    public class CharacterCreatorTests
    {
        [Theory]
        [InlineData(0, 4, 1, 1)]
        [InlineData(3, 4, 1, 0)]
        [InlineData(0, 4, -1, 3)]
        [InlineData(2, 4, -6, 0)]
        [InlineData(5, 0, 1, 0)]
        public void CyclingWrapsAtBothEnds(int index, int count, int step, int expected) =>
            Assert.Equal(expected, CreatorRules.Cycle(index, count, step));

        [Fact]
        public void NamesAreTrimmedSqueezedAndCapped()
        {
            Assert.Equal("Asa of Tyal", CreatorRules.CleanName("  Asa   of\tTyal "));
            Assert.Equal(string.Empty, CreatorRules.CleanName("   "));
            Assert.Equal(string.Empty, CreatorRules.CleanName(null));
            Assert.Equal(CreatorRules.MaxNameLength, CreatorRules.CleanName(new string('a', 60)).Length);
        }

        [Fact]
        public void AgesAreVanillasFourAndAnOddAgeLandsOnTheNearest()
        {
            Assert.Equal(new[] { 20, 30, 40, 50 }, new[] { CreatorRules.Ages[0].Age, CreatorRules.Ages[1].Age, CreatorRules.Ages[2].Age, CreatorRules.Ages[3].Age });
            Assert.Equal(0, CreatorRules.NearestAge(18));
            Assert.Equal(1, CreatorRules.NearestAge(29));
            Assert.Equal(3, CreatorRules.NearestAge(70));
            Assert.Equal("guard", CreatorRules.Outfits[0]);
        }

        [Fact]
        public void RichTextUsesTheCreatorsStylesAndSprites()
        {
            Assert.Equal("<a style=\"CC.Gold\">3</a>", CreatorText.Gold("3"));
            Assert.Equal("<a style=\"CC.Good\">+ x</a>", CreatorText.Good("+ x"));
            Assert.Equal("<a style=\"CC.Bad\">- y</a>", CreatorText.Bad("- y"));
            Assert.Equal("<img src=\"General\\Icons\\Coin@2x\" extend=\"4\">", CreatorText.Icon("General\\Icons\\Coin@2x", 4));
        }

        [Fact]
        public void ExtensionsRegisterOnceAndAThrowingOneIsSkipped()
        {
            CharacterCreatorApi.Clear();
            try
            {
                var quiet = new FakeExtension("quiet", suppress: false);
                var broken = new FakeExtension("broken", suppress: false, throws: true);
                var errors = new List<string>();

                CharacterCreatorApi.Register(quiet);
                CharacterCreatorApi.Register(quiet);
                CharacterCreatorApi.Register(broken);

                Assert.Equal(2, CharacterCreatorApi.Extensions.Count);
                Assert.False(CharacterCreatorApi.AnySuppresses((e, _) => errors.Add(e.Id)));
                Assert.Empty(CharacterCreatorApi.CreatePanels(new CreatorHero("sturgia", false, 20), (e, _) => errors.Add(e.Id)));
                Assert.Equal(new[] { "broken", "broken" }, errors);

                CharacterCreatorApi.Register(new FakeExtension("loud", suppress: true));
                Assert.True(CharacterCreatorApi.AnySuppresses());

                CharacterCreatorApi.Unregister(quiet);
                Assert.Equal(2, CharacterCreatorApi.Extensions.Count);
                Assert.Throws<ArgumentNullException>(() => CharacterCreatorApi.Register(null!));
            }
            finally
            {
                CharacterCreatorApi.Clear();
            }
        }

        [Fact]
        public void OptionsAndSectionsFillInBlanks()
        {
            var option = new CreatorOption("a", null!, null!, null!);
            Assert.Equal(string.Empty, option.Text);
            Assert.Equal(string.Empty, option.CostText);
            Assert.True(option.IsEnabled);
            Assert.False(option.IsSelected);
            Assert.Empty(new CreatorSection("s", null!, null!).Options);
            Assert.Equal(string.Empty, new CreatorHero(null!, true, 30).CultureId);
        }

        private sealed class FakeExtension : ICreatorExtension
        {
            private readonly bool _suppress;
            private readonly bool _throws;

            public FakeExtension(string id, bool suppress, bool throws = false)
            {
                Id = id;
                _suppress = suppress;
                _throws = throws;
            }

            public string Id { get; }

            public bool SuppressCreator() => _throws ? throw new InvalidOperationException("broken") : _suppress;

            public ICreatorPanel? CreatePanel(CreatorHero hero) => _throws ? throw new InvalidOperationException("broken") : null;
        }
    }
}
