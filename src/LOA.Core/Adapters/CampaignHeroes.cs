using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services.Scripting;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Settlements;

namespace LOA.Adapters
{
    /// <summary>
    /// Heroes as events, decisions and chains see them (C15). Checked against refs/1.5.7: Hero.cs (Find, GetTraitLevel,
    /// GetRelationWithPlayer, AllAliveHeroes, IsNotable, IsLord, IsChild, IsActive, IsPrisoner, Clan, CurrentSettlement),
    /// DefaultTraits.cs (Mercy, Valor, Honor, Generosity, Calculating), TraitLevelingHelper.OnIncidentResolved (the
    /// way vanilla incidents give trait XP), ChangeRelationAction.ApplyPlayerRelation, Settlement.cs (Find, Notables,
    /// OwnerClan) and Clan.Companions.
    /// </summary>
    internal sealed class CampaignHeroes : IHeroWorld
    {
        public int GetTraitLevel(string heroId, string trait)
        {
            var hero = CampaignContracts.FindHero(heroId);
            var traitObject = Trait(trait);
            return hero == null || traitObject == null ? 0 : hero.GetTraitLevel(traitObject);
        }

        public void AddPlayerTraitXp(string trait, int xp)
        {
            var traitObject = Trait(trait);
            if (traitObject != null && xp != 0 && Hero.MainHero != null)
            {
                TraitLevelingHelper.OnIncidentResolved(traitObject, xp);
            }
        }

        public int GetRelationWithPlayer(string heroId)
        {
            var hero = CampaignContracts.FindHero(heroId);
            return hero == null || Hero.MainHero == null || hero == Hero.MainHero ? 0 : (int)Math.Round(hero.GetRelationWithPlayer());
        }

        public void ChangeRelationWithPlayer(string heroId, int amount)
        {
            var hero = CampaignContracts.FindHero(heroId);
            if (hero != null && hero.IsAlive && amount != 0 && Hero.MainHero != null && hero != Hero.MainHero)
            {
                ChangeRelationAction.ApplyPlayerRelation(hero, amount, affectRelatives: false, showQuickNotification: true);
            }
        }

        public IReadOnlyList<string> Candidates(string pick, string? settlementId)
        {
            if (Campaign.Current == null || Hero.MainHero == null)
            {
                return Array.Empty<string>();
            }

            var settlement = (settlementId == null ? null : CampaignContracts.FindSettlement(settlementId)) ?? Hero.MainHero.CurrentSettlement;
            IEnumerable<Hero> heroes;
            switch (pick)
            {
                case HeroPicks.NotableHere:
                    heroes = settlement?.Notables ?? Enumerable.Empty<Hero>();
                    break;
                case HeroPicks.LordHere:
                    var owner = settlement?.OwnerClan?.Leader;
                    heroes = owner == null ? Enumerable.Empty<Hero>() : new[] { owner };
                    break;
                case HeroPicks.Companion:
                    heroes = Clan.PlayerClan?.Companions ?? Enumerable.Empty<Hero>();
                    break;
                case HeroPicks.RandomLord:
                    heroes = (Hero.AllAliveHeroes ?? Enumerable.Empty<Hero>()).Where(h => h.IsLord && h.Clan != Clan.PlayerClan);
                    break;
                case HeroPicks.RandomNotable:
                    heroes = (Hero.AllAliveHeroes ?? Enumerable.Empty<Hero>()).Where(h => h.IsNotable);
                    break;
                default:
                    return Array.Empty<string>();
            }

            return heroes
                .Where(h => h != null && h != Hero.MainHero && h.IsAlive && h.IsActive && !h.IsChild)
                .Select(h => h.StringId)
                .ToList();
        }

        /// <summary>The player's level in a trait (C23), 0 before a campaign or for an unknown trait.</summary>
        internal static int PlayerTraitLevel(string trait)
        {
            var traitObject = Trait(trait);
            return traitObject == null || Hero.MainHero == null ? 0 : Hero.MainHero.GetTraitLevel(traitObject);
        }

        /// <summary>
        /// Sets the player's level in a trait (C23, for the console), clamped by Hero.SetTraitLevel to the trait's
        /// range. False for an unknown trait or before a campaign.
        /// </summary>
        internal static bool SetPlayerTraitLevel(string trait, int level)
        {
            var traitObject = Trait(trait);
            if (traitObject == null || Hero.MainHero == null)
            {
                return false;
            }

            Hero.MainHero.SetTraitLevel(traitObject, level);
            return true;
        }

        /// <summary>
        /// The game's name for a level of a trait (C23), e.g. ("valor", 2) gives "Fearless": the "str_trait_name_"
        /// text with the level shifted by the trait's MinValue, as CampaignUIHelper.GetTraitNameText does
        /// (refs/1.5.7). Empty when the game has no such text.
        /// </summary>
        internal static string TraitLevelName(string trait, int level)
        {
            var traitObject = Trait(trait);
            if (traitObject == null || level == 0)
            {
                return string.Empty;
            }

            var variation = (level + Math.Abs(traitObject.MinValue)).ToString(System.Globalization.CultureInfo.InvariantCulture);
            return TaleWorlds.Core.GameTexts.TryGetText("str_trait_name_" + traitObject.StringId.ToLower(), out var text, variation) && text != null
                ? text.ToString()
                : string.Empty;
        }

        internal static TraitObject? Trait(string trait)
        {
            switch (trait)
            {
                case TraitNames.Mercy: return DefaultTraits.Mercy;
                case TraitNames.Valor: return DefaultTraits.Valor;
                case TraitNames.Honor: return DefaultTraits.Honor;
                case TraitNames.Generosity: return DefaultTraits.Generosity;
                case TraitNames.Calculating: return DefaultTraits.Calculating;
                default: return null;
            }
        }
    }
}
