using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services.Scripting;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Party;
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
    internal sealed partial class CampaignHeroes : IHeroWorld, IHeroFamilyWorld, IHeroAgeWorld, IHeroTraitWorld, IClanLeaderWorld,
        IEncounterHeroWorld, LOA.Systems.Decisions.ICompanionSearchWorld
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

        public bool ShiftPlayerTraitLevel(string trait, int direction)
        {
            var traitObject = Trait(trait);
            var campaign = Campaign.Current;
            if (traitObject == null || campaign == null || Hero.MainHero == null)
            {
                return false;
            }

            var level = Hero.MainHero.GetTraitLevel(traitObject);
            var target = Math.Max(traitObject.MinValue, Math.Min(traitObject.MaxValue, level + direction));
            if (level == target)
            {
                return false;
            }

            var targetXp = campaign.Models.CharacterDevelopmentModel.GetTraitXpRequiredForTraitLevel(traitObject, target);
            TraitLevelingHelper.OnIncidentResolved(traitObject, targetXp - campaign.PlayerTraitDeveloper.GetPropertyValue(traitObject));
            return Hero.MainHero.GetTraitLevel(traitObject) != level;
        }

        // Clan.FindFirst and Clan.Leader (refs/1.5.7 Clan.cs). A destroyed clan or a dead leader gives null.
        public string? ClanLeaderId(string clanId)
        {
            if (Campaign.Current == null || string.IsNullOrEmpty(clanId))
            {
                return null;
            }

            var clan = Clan.FindFirst(c => c.StringId == clanId);
            return clan == null || clan.IsEliminated || clan.Leader is not { IsAlive: true } leader ? null : leader.StringId;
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
                case HeroPicks.PartyCompanion:
                    heroes = Clan.PlayerClan?.Companions.Where(h => h.PartyBelongedTo == MobileParty.MainParty && !h.IsWounded)
                        ?? Enumerable.Empty<Hero>();
                    break;
                case HeroPicks.WandererHere:
                    heroes = settlement?.IsTown == true
                        ? Hero.AllAliveHeroes.Where(h => h.IsWanderer && h.Clan == null && !h.IsPrisoner && h.CurrentSettlement == settlement)
                        : Enumerable.Empty<Hero>();
                    break;
                case HeroPicks.NobleHere:
                    // Clan.HomeSettlement (refs/1.5.7 Clan.cs) is the clan's seat, so lords and ladies of the town count when away.
                    heroes = settlement == null
                        ? Enumerable.Empty<Hero>()
                        : (Hero.AllAliveHeroes ?? Enumerable.Empty<Hero>()).Where(h => h.IsLord && !h.IsChild && !h.IsPrisoner
                            && h.Clan != null && h.Clan != Clan.PlayerClan
                            && (h.CurrentSettlement == settlement || h.Clan.HomeSettlement == settlement || h.Clan == settlement.OwnerClan));
                    break;
                case HeroPicks.RandomLord:
                    heroes = (Hero.AllAliveHeroes ?? Enumerable.Empty<Hero>()).Where(h => h.IsLord && h.Clan != Clan.PlayerClan);
                    break;
                case HeroPicks.RandomNotable:
                    heroes = (Hero.AllAliveHeroes ?? Enumerable.Empty<Hero>()).Where(h => h.IsNotable);
                    break;
                default:
                    // Letters can reach relatives outside the party, including children who are not active heroes yet.
                    return FamilyCandidates(Hero.MainHero, pick)
                        .Where(h => h != Hero.MainHero && h.IsAlive && !h.IsPrisoner)
                        .Distinct()
                        .Select(h => h.StringId)
                        .ToList();
            }

            return heroes
                .Where(h => h != null && h != Hero.MainHero && h.IsAlive && h.IsActive && !h.IsChild)
                .Select(h => h.StringId)
                .ToList();
        }

        public bool IsFamilyOfPlayer(string heroId)
        {
            var player = Hero.MainHero;
            var hero = CampaignContracts.FindHero(heroId);
            if (player == null || hero == null || hero == player)
            {
                return false;
            }

            var playerParents = Parents(player).ToArray();
            var heroParents = Parents(hero).ToArray();
            return player.Spouse == hero || playerParents.Contains(hero) || heroParents.Contains(player)
                || playerParents.Intersect(heroParents).Any()
                || playerParents.SelectMany(Parents).Contains(hero) || heroParents.SelectMany(Parents).Contains(player);
        }

        private static IEnumerable<Hero> FamilyCandidates(Hero player, string pick)
        {
            switch (pick)
            {
                case HeroPicks.Mother: return new[] { player.Mother }.OfType<Hero>();
                case HeroPicks.Father: return new[] { player.Father }.OfType<Hero>();
                case HeroPicks.Sister:
                case HeroPicks.Brother:
                    return Parents(player).SelectMany(h => h.Children).Where(h => h.IsFemale == (pick == HeroPicks.Sister));
                case HeroPicks.Daughter:
                case HeroPicks.Son:
                    return player.Children.Where(h => h.IsFemale == (pick == HeroPicks.Daughter));
                case HeroPicks.Granddaughter:
                case HeroPicks.Grandson:
                    return player.Children.SelectMany(h => h.Children).Where(h => h.IsFemale == (pick == HeroPicks.Granddaughter));
                default: return Enumerable.Empty<Hero>();
            }
        }

        private static IEnumerable<Hero> Parents(Hero hero) => new[] { hero.Mother, hero.Father }.OfType<Hero>();

        public int? AgeInYears(string heroId) => CampaignContracts.FindHero(heroId) is Hero hero
            ? (int)Math.Floor(hero.Age) : (int?)null;

        public int? WandererHirePrice(string heroId) => RecruitableWanderer(heroId) is Hero hero
            ? Campaign.Current.Models.CompanionHiringPriceCalculationModel.GetCompanionHiringPrice(hero) : null;

        public bool RecruitWanderer(string heroId, bool paid)
        {
            var hero = RecruitableWanderer(heroId);
            if (hero == null)
            {
                return false;
            }

            var price = paid ? Campaign.Current.Models.CompanionHiringPriceCalculationModel.GetCompanionHiringPrice(hero) : 0;
            if (price < 0 || Hero.MainHero.Gold < price)
            {
                return false;
            }

            if (price > 0)
            {
                GiveGoldAction.ApplyBetweenCharacters(Hero.MainHero, hero, price);
            }

            AddCompanionAction.Apply(Clan.PlayerClan, hero);
            AddHeroToPartyAction.Apply(hero, MobileParty.MainParty);
            return true;
        }

        public bool WoundPartyCompanion(string heroId)
        {
            var hero = CampaignContracts.FindHero(heroId);
            if (hero?.IsAlive != true || hero == Hero.MainHero || MobileParty.MainParty == null
                || hero.Clan != Clan.PlayerClan || hero.PartyBelongedTo != MobileParty.MainParty)
            {
                return false;
            }

            // Hero.HitPoints updates the roster's wounded counts without adding a death mark.
            hero.HitPoints = Math.Min(hero.HitPoints, 1);
            return true;
        }

        private static Hero? RecruitableWanderer(string heroId)
        {
            var hero = CampaignContracts.FindHero(heroId);
            var party = MobileParty.MainParty;
            var clan = Clan.PlayerClan;
            return Campaign.Current != null && Hero.MainHero?.IsPrisoner == false && clan != null
                && party?.CurrentSettlement?.IsTown == true && hero?.IsAlive == true && hero.IsActive && !hero.IsChild
                && hero.IsWanderer && hero.Clan == null && !hero.IsPrisoner && hero.CurrentSettlement == party.CurrentSettlement
                && clan.Companions.Count < clan.CompanionLimit ? hero : null;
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
