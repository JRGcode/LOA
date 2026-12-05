using System;
using LOA.Services;
using LOA.Services.Modifiers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;

namespace LOA.Integration.Models
{
    /// <summary>
    /// Adds LOA's hero_hit_points modifiers (helms and armour) to the player hero's maximum hit points, which the
    /// character screen's tooltip and battles both read. Wraps whichever model was registered before LOA.
    /// Checked against refs/1.5.7: ComponentInterfaces/CharacterStatsModel.cs, GameComponents/DefaultCharacterStatsModel.cs
    /// (MaxHitpoints starts at 100 and adds perks) and CharacterObject.MaxHitPoints and MaxHitPointsExplanation.
    /// </summary>
    internal sealed class LoaCharacterStatsModel : CharacterStatsModel
    {
        private bool _loggedFailure;

        public override int MaxCharacterTier => BaseModel.MaxCharacterTier;

        public override int GetTier(CharacterObject character) => BaseModel.GetTier(character);

        public override int WoundedHitPointLimit(Hero hero) => BaseModel.WoundedHitPointLimit(hero);

        public override ExplainedNumber MaxHitpoints(CharacterObject character, bool includeDescriptions = false)
        {
            var result = BaseModel.MaxHitpoints(character, includeDescriptions);
            if (character?.IsHero != true || character.HeroObject == null || !LoaServices.IsReady)
            {
                return result;
            }

            try
            {
                var hero = character.HeroObject;
                var stat = hero == Hero.MainHero ? StatKeys.HeroHitPoints
                    : hero.IsPlayerCompanion ? StatKeys.CompanionHitPoints : null;
                if (stat != null)
                {
                    var breakdown = LoaServices.Modifiers.Calculate(stat);
                    if (!breakdown.IsEmpty)
                    {
                        LoaExplained.AddTo(ref result, breakdown);
                    }
                }

                // Combat officers: every hero riding with the player's party, the player included.
                var main = TaleWorlds.CampaignSystem.Party.MobileParty.MainParty;
                if (main != null && (hero == Hero.MainHero || hero.PartyBelongedTo == main))
                {
                    var party = LoaServices.Modifiers.Calculate(StatKeys.PartyHeroHitPoints);
                    if (!party.IsEmpty)
                    {
                        LoaExplained.AddTo(ref result, party);
                    }
                }
            }
            catch (Exception ex)
            {
                if (!_loggedFailure)
                {
                    _loggedFailure = true;
                    LoaLog.Error("Artifacts", "Failed to add LOA bonuses to the hero's hit points", ex);
                }
            }

            return result;
        }
    }
}
