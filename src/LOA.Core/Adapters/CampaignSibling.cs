using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.ObjectSystem;

namespace LOA.Adapters
{
    /// <summary>
    /// A new wanderer who could pass for the player's sibling. The face is bred the way the game breeds a child:
    /// FaceGen.GenerateParentKey makes two parents from the player's face, and BodyProperties.GetRandomBodyProperties
    /// draws a child of them (refs/1.5.7 DefaultHeroCreationModel.GetStaticBodyProperties). Same culture, near age.
    /// </summary>
    internal static class CampaignSibling
    {
        private const float Variation = 0.2f;

        public static bool CanSummon() => Hero.MainHero?.IsPrisoner == false
            && MobileParty.MainParty?.CurrentSettlement?.IsTown == true
            && Clan.PlayerClan is { } clan && clan.Companions.Count < clan.CompanionLimit;

        /// <summary>Creates them in the player's town. Null when that can't happen now.</summary>
        public static string? Summon()
        {
            var player = Hero.MainHero;
            var town = MobileParty.MainParty?.CurrentSettlement;
            if (!CanSummon() || player == null || town == null)
            {
                return null;
            }

            var female = LoaServices.Random.Next(2) == 0;
            var template = Template(player.Culture, female);
            if (template == null)
            {
                return null;
            }

            var adult = Campaign.Current.Models.AgeModel.HeroComesOfAge;
            var age = Math.Max(adult + 1, (int)player.Age + LoaServices.Random.Next(11) - 5);
            var hero = HeroCreator.CreateSpecialHero(template, town, null, null, age);
            hero.Culture = player.Culture;
            hero.IsFemale = female;
            hero.StaticBodyProperties = FaceFrom(player, hero);
            var (firstName, fullName) = Campaign.Current.Models.HeroCreationModel.GenerateFirstAndFullName(hero);
            hero.SetName(fullName, firstName);
            hero.ChangeState(Hero.CharacterStates.Active);
            EnterSettlementAction.ApplyForCharacterOnly(hero, town);
            return hero.StringId;
        }

        /// <summary>Takes a sibling who never joined, or who fled, out of the world.</summary>
        public static bool Remove(string heroId)
        {
            var hero = CampaignContracts.FindHero(heroId);
            if (hero is not { IsAlive: true } || hero == Hero.MainHero || hero.CompanionOf != null || hero.Clan != null)
            {
                return false;
            }

            KillCharacterAction.ApplyByRemove(hero);
            return true;
        }

        private static StaticBodyProperties FaceFrom(Hero player, Hero sibling)
        {
            var race = player.CharacterObject.Race;
            var mother = player.BodyProperties;
            var father = player.BodyProperties;
            FaceGen.GenerateParentKey(player.BodyProperties, race, ref mother, ref father);
            var range = sibling.CharacterObject.BodyPropertyRange;
            return BodyProperties.GetRandomBodyProperties(race, sibling.IsFemale, mother, father, 1, MBRandom.RandomInt(),
                range.HairTags, range.BeardTags, range.TattooTags, Variation).StaticProperties;
        }

        // A wanderer of the player's culture supplies the gear and skills, one of the same sex if there is one.
        private static CharacterObject? Template(CultureObject culture, bool female)
        {
            var used = new HashSet<CharacterObject>(Hero.AllAliveHeroes.Select(h => h.Template).Where(t => t != null));
            var all = MBObjectManager.Instance.GetObjectTypeList<CharacterObject>()
                .Where(c => c.IsTemplate && c.Occupation == Occupation.Wanderer)
                .OrderBy(c => used.Contains(c)).ThenBy(c => c.StringId, StringComparer.Ordinal).ToList();
            return all.FirstOrDefault(c => c.Culture == culture && c.IsFemale == female)
                ?? all.FirstOrDefault(c => c.Culture == culture)
                ?? all.FirstOrDefault();
        }
    }
}
