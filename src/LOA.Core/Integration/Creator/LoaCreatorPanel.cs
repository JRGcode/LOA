using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CharacterCreator.Api;
using LOA.Services;
using LOA.Services.Content;
using LOA.Systems.Camp;
using LOA.Systems.Starts;
using LOA.UI.Camp;
using LOA.UI.Starts;
using TaleWorlds.Localization;

namespace LOA.Integration.Creator
{
    /// <summary>
    /// A custom start's points, drawn in Character Creator's left column: the power level and the camp purpose as
    /// dropdowns, the bands as a grid of troop portraits with a "+", then the artifacts. Points the picks leave buy
    /// the hero's stats in the creator's right column, at the start's &lt;StatRates&gt;. The picks themselves are
    /// <see cref="CustomStartPicks"/>; this only turns them into the creator's sections and lines. When the hero is
    /// finished the start goes to <see cref="StartsBehavior"/>, which applies it once creation is over instead of
    /// asking its popups. The creator also picks the start town, so LOA asks no town either. Leveled traits go in the
    /// creator's Traits blade (<see cref="ICreatorTraits"/>), at <see cref="CustomStartPicks.TraitCost"/> points each.
    /// </summary>
    internal sealed class LoaCreatorPanel : ICreatorPanel, ICreatorStatPoints, ICreatorTraits
    {
        private const string FundsSection = "funds";
        private const string PowerSection = "power";
        private const string PurposeSection = "purpose";
        private const string BandSection = "bands";
        private const string ArtifactSection = "artifacts";

        private readonly CustomStartPicks _picks;

        public LoaCreatorPanel(CustomStartPicks picks)
        {
            _picks = picks;
        }

        public string Title => new TextObject("{=loa_creator_title}Your company").ToString();

        public string HeaderText
        {
            get
            {
                var left = Number(_picks.Remaining);
                return CreatorText.Icon(StartLines.PointsSprite) + " " + new TextObject("{=loa_creator_points}{LEFT} of {POINTS} points left")
                    .SetTextVariable("LEFT", _picks.Remaining < 0 ? CreatorText.Bad(left) : CreatorText.Gold(left))
                    .SetTextVariable("POINTS", Number(_picks.Points))
                    .ToString();
            }
        }

        public CreatorStatRates StatRates
        {
            get
            {
                var rates = _picks.Template.StatRates;
                return new CreatorStatRates(rates.FocusCost, rates.AttributeCost, rates.SkillStep, rates.SkillStepCost);
            }
        }

        public int StatBudget => _picks.StatBudget;

        public void SetStatSpend(int points) => _picks.SetStatSpend(points);

        public IReadOnlyList<CreatorSection> GetSections()
        {
            var sections = new List<CreatorSection>();
            AddPower(sections);
            AddFunds(sections);
            Add(sections, PurposeSection, "{=loa_creator_purpose}Purpose", StartOfferKind.Purpose, CreatorSectionStyle.Dropdown);
            Add(sections, BandSection, "{=loa_creator_bands}Bands", StartOfferKind.Band, CreatorSectionStyle.Grid);
            Add(sections, ArtifactSection, "{=loa_creator_artifacts}Artifacts", StartOfferKind.Artifact, CreatorSectionStyle.List);
            return sections;
        }

        public void Toggle(string sectionId, string optionId)
        {
            if (sectionId == PowerSection)
            {
                _picks.SetPowerLevel(optionId);
                return;
            }

            if (sectionId == FundsSection && int.TryParse(optionId, NumberStyles.None, CultureInfo.InvariantCulture, out var points))
            {
                _picks.SetFundsSpend(points);
                return;
            }

            _picks.Toggle(optionId);
        }

        public IReadOnlyList<string> GetSummaryLines()
        {
            var lines = new List<string>();
            var purpose = _picks.Purpose;
            lines.Add(StartLines.Row(StartLines.PurposeSprite, purpose == null
                ? CreatorText.Bad(new TextObject("{=loa_creator_no_purpose}No purpose chosen").ToString())
                : StartTexts.PurposeName(purpose.Id)));

            var bands = _picks.Picks.Where(p => p.Kind == StartOfferKind.Band).Select(StartTexts.OfferName).ToList();
            if (bands.Count > 0)
            {
                lines.Add(StartLines.Row(StartLines.BandSprite, string.Join(", ", bands)));
            }

            var artifacts = _picks.Picks.Where(p => p.Kind == StartOfferKind.Artifact).Select(p => p.Id).ToList();
            if (artifacts.Count > 0)
            {
                lines.Add(StartLines.Artifacts(artifacts));
            }

            if (_picks.Template.Gold != null || _picks.FundsSpend > 0)
            {
                lines.Add(StartLines.Row(StartLines.GoldSprite, CreatorText.Gold(Number(_picks.StartingFunds))));
            }

            return lines;
        }

        public IReadOnlyList<CreatorOption> GetTraitOptions() => _picks.TraitOffers.Select(TraitOption).ToList();

        public void ToggleTrait(string optionId) => _picks.ToggleTrait(optionId);

        public void OnHeroChanged(CreatorHero hero) => _picks.SetCulture(hero.CultureId);

        public bool CanFinish(out string reason)
        {
            if (_picks.Purpose == null)
            {
                reason = new TextObject("{=loa_creator_need_purpose}Choose your company's purpose.").ToString();
                return false;
            }

            if (_picks.Remaining < 0)
            {
                reason = new TextObject("{=loa_creator_over_points}Your picks and stats cost more points than you have. Take something off.").ToString();
                return false;
            }

            if (!_picks.TryFinish(out _, out _))
            {
                reason = new TextObject("{=loa_creator_picks_refused}Those picks can't be taken. Choose again.").ToString();
                return false;
            }

            reason = string.Empty;
            return true;
        }

        public void OnFinish(CreatorHero hero)
        {
            _picks.SetCulture(hero.CultureId);
            if (!_picks.TryFinish(out var choice, out var reason) || choice == null)
            {
                LoaLog.Warn(StartService.SystemName, $"The creator's picks were refused ({reason}); the start asks them again after creation");
                return;
            }

            var behavior = StartsBehavior.Current;
            if (behavior == null)
            {
                LoaLog.Warn(StartService.SystemName, "No game to take the creator's picks; the start asks them again after creation");
                return;
            }

            behavior.UseCustomChoice(choice);
        }

        public void OnCancel() => _picks.Clear();

        /// <summary>The power level dropdown, when the start has more than one.</summary>
        private void AddPower(List<CreatorSection> sections)
        {
            var levels = _picks.Template.PowerLevels;
            if (levels.Count < 2)
            {
                return;
            }

            var options = levels.Select(level =>
            {
                var label = new TextObject("{=loa_creator_power_label}{NAME}: {POINTS} points")
                    .SetTextVariable("NAME", new TextObject(level.Name).ToString())
                    .SetTextVariable("POINTS", Number(level.Points))
                    .ToString();
                return new CreatorOption(level.Id, label, Number(level.Points), PowerHint(level), level == _picks.PowerLevel, label: label);
            }).ToList();
            sections.Add(new CreatorSection(PowerSection, new TextObject("{=loa_creator_power}Power level").ToString(), options, CreatorSectionStyle.Dropdown));
        }

        private void AddFunds(List<CreatorSection> sections)
        {
            var hint = new TextObject("{=loa_creator_funds_hint}Spend one point per 5,000 extra denars.").ToString();
            var options = Enumerable.Range(0, _picks.FundsSpend + Math.Max(0, _picks.Remaining) + 1).Select(points =>
            {
                var total = (_picks.Template.Gold ?? 0) + points * CustomStartPicks.GoldPerPoint;
                var label = new TextObject("{=loa_creator_funds_option}{GOLD} denars ({POINTS} points)")
                    .SetTextVariable("GOLD", Number(total)).SetTextVariable("POINTS", Number(points)).ToString();
                return new CreatorOption(points.ToString(CultureInfo.InvariantCulture), label, Number(points), hint,
                    points == _picks.FundsSpend, label: label);
            }).ToList();
            sections.Add(new CreatorSection(FundsSection, new TextObject("{=loa_creator_funds}Starting funds").ToString(),
                options, CreatorSectionStyle.Dropdown));
        }

        private static string PowerHint(StartPowerLevel level) =>
            new TextObject("{=loa_creator_power_hint}{POINTS} points to spend on your company and your stats.")
                .SetTextVariable("POINTS", Number(level.Points))
                .ToString();

        private void Add(List<CreatorSection> sections, string id, string title, StartOfferKind kind, CreatorSectionStyle style)
        {
            var options = _picks.Offers
                .Where(o => o.Kind == kind)
                .Select(o => Option(o, style))
                .ToList();
            if (options.Count > 0)
            {
                sections.Add(new CreatorSection(id, new TextObject(title).ToString(), options, style));
            }
        }

        private CreatorOption Option(StartOffer offer, CreatorSectionStyle style)
        {
            var name = StartTexts.OfferName(offer);
            var cost = offer.Cost == 0 ? string.Empty : Number(offer.Cost);
            var hint = StartTexts.OfferHint(offer);
            if (offer.Cost > 0)
            {
                hint = (hint.Length == 0 ? string.Empty : hint + "\n") + new TextObject("{=loa_creator_offer_cost}Costs {COST} points.")
                    .SetTextVariable("COST", Number(offer.Cost)).ToString();
            }

            // A dropdown shows only the label, so the cost goes in it; a list row and a tile show the cost apart.
            var label = style == CreatorSectionStyle.Dropdown && offer.Cost > 0
                ? new TextObject("{=loa_creator_offer_label}{NAME} ({COST})").SetTextVariable("NAME", name).SetTextVariable("COST", cost).ToString()
                : name;
            return new CreatorOption(
                CustomStartPicks.Key(offer),
                CreatorText.Icon(Sprite(offer), 4) + " " + name,
                cost,
                hint,
                _picks.IsPicked(offer),
                _picks.CanPick(offer),
                label: label,
                sprite: Sprite(offer),
                characterId: offer.Kind == StartOfferKind.Band ? TroopId(offer.Id) : string.Empty);
        }

        private CreatorOption TraitOption(LeveledTraitTemplate template)
        {
            var name = new TextObject(template.Name).ToString();
            var text = new TextObject(template.Text).ToString();
            var cost = Number(CustomStartPicks.TraitCost);
            var hint = text;
            if (template.Levels.Count > 0 && template.Levels[0].Modifiers.Count > 0)
            {
                hint += "\n" + new TextObject("{=loa_creator_trait_first_rank}Rank 1 at {XP} XP: {BONUSES}")
                    .SetTextVariable("XP", template.Levels[0].Xp)
                    .SetTextVariable("BONUSES", CampTexts.Effects(template.Levels[0].Modifiers))
                    .ToString();
            }

            hint += "\n" + new TextObject("{=loa_creator_trait_cost}Costs {COST} point. You start with it at 0 XP.")
                .SetTextVariable("COST", cost).ToString();
            if (!_picks.IsTraitPicked(template.Id) && _picks.BlockingPick(template.Id) is LeveledTraitTemplate blocker)
            {
                hint += "\n" + new TextObject("{=loa_creator_trait_blocked}Can't be taken with {TRAIT}.")
                    .SetTextVariable("TRAIT", new TextObject(blocker.Name)).ToString();
            }

            return new CreatorOption(
                template.Id,
                text,
                cost,
                hint,
                _picks.IsTraitPicked(template.Id),
                _picks.CanPickTrait(template.Id),
                label: name,
                imagePath: TraitArt(template));
        }

        /// <summary>The trait's art, or its fallback, or the camp's default, as the camp's Traits tab picks it.</summary>
        private static string TraitArt(LeveledTraitTemplate template) =>
            template.Art != null && LoaArtCache.Exists(template.Art) ? template.Art
            : template.FallbackArt != null && LoaArtCache.Exists(template.FallbackArt) ? template.FallbackArt
            : CampArt.DefaultDecision;

        /// <summary>The game's character id for a band's troop, for its portrait.</summary>
        private static string TroopId(string bandId)
        {
            var troop = LoaServices.Content?.Bands.Find(bandId)?.TroopId;
            if (string.IsNullOrEmpty(troop))
            {
                return string.Empty;
            }

            var colon = troop!.IndexOf(':');
            return colon < 0 ? troop : troop.Substring(colon + 1);
        }

        private static string Sprite(StartOffer offer) => offer.Kind switch
        {
            StartOfferKind.Purpose => StartLines.PurposeSprite,
            StartOfferKind.Artifact => StartLines.ArtifactSlotSprite(offer.Id),
            _ => StartLines.BandSprite,
        };

        private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
    }
}
