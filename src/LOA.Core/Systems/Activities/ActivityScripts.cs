using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LOA.Services.Content;
using LOA.Services.Scripting;

namespace LOA.Systems.Activities
{
    /// <summary>
    /// The activity can be planned now: it is on, no outing is under way, it is off cooldown, the player can pay and is free.
    /// &lt;Condition type="activity_available" value="loa:hunt"/&gt;
    /// </summary>
    [LoaCondition("activity_available")]
    public sealed class ActivityAvailableCondition : ICondition, IDescribedScript
    {
        private readonly string _activity;

        public ActivityAvailableCondition(ScriptArgs args)
        {
            _activity = args.Require("value");
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            if (context.Activities == null || context.OpenActivityPlanning == null)
            {
                return ConditionResult.Of(false, "activities are off");
            }

            return ConditionResult.Of(context.Activities.CanPlan(_activity, out var reason), reason.Plain());
        }

        public ScriptLine? Describe(ScriptContext context)
        {
            if (context.Activities == null || context.OpenActivityPlanning == null)
            {
                return new ScriptLine("{=loa_activity_off}This activity is switched off", false);
            }

            context.Activities.CanPlan(_activity, out var reason);
            return reason;
        }
    }

    /// <summary>
    /// Holds when activities and this activity are switched on in Mod Options and it is loaded. For a ShowIf, so the
    /// planning decision hides when the activity is off. &lt;Condition type="activity_enabled" value="loa:hunt"/&gt;
    /// </summary>
    [LoaCondition("activity_enabled")]
    public sealed class ActivityEnabledCondition : ICondition, IDescribedScript
    {
        private readonly string _activity;

        public ActivityEnabledCondition(ScriptArgs args)
        {
            _activity = args.Require("value");
        }

        public ConditionResult Evaluate(ScriptContext context) => ConditionResult.Of(
            context.Activities != null && context.OpenActivityPlanning != null && context.Activities.Find(_activity) != null
                && context.Activities.IsOn(_activity),
            "the activity is switched off");

        public ScriptLine? Describe(ScriptContext context) => new ScriptLine("{=loa_activity_off}This activity is switched off", false);
    }

    /// <summary>
    /// An outing is under way, of this activity when a value is given. &lt;Condition type="activity_active" [value="loa:hunt"]/&gt;
    /// </summary>
    [LoaCondition("activity_active")]
    public sealed class ActivityActiveCondition : ICondition, IDescribedScript
    {
        private readonly string? _activity;

        public ActivityActiveCondition(ScriptArgs args)
        {
            _activity = args.Optional("value");
        }

        public ConditionResult Evaluate(ScriptContext context) => ConditionResult.Of(
            context.Activities?.Run is ActivityRun run && (_activity == null || run.ActivityId == _activity), "no such outing is under way");

        public ScriptLine? Describe(ScriptContext context) => new ScriptLine("{=loa_activity_active}An outing is under way", true);
    }

    /// <summary>The run's pursuit is of this risk, such as low, medium or high. &lt;Condition type="activity_risk_is" value="high"/&gt;</summary>
    [LoaCondition("activity_risk_is")]
    public sealed class ActivityRiskIsCondition : ICondition, IDescribedScript
    {
        private readonly string[] _risks;

        public ActivityRiskIsCondition(ScriptArgs args)
        {
            _risks = ActivityArgs.List(args.Require("value"));
        }

        public ConditionResult Evaluate(ScriptContext context) => ConditionResult.Of(
            context.Activities?.Run is ActivityRun run && _risks.Contains(run.Risk), "the pursuit is not of that risk");

        public ScriptLine? Describe(ScriptContext context) => new ScriptLine("{=loa_activity_risk_is}The pursuit is of the right risk", true);
    }

    /// <summary>The run's pursuit is one of these. &lt;Condition type="activity_pursuit_is" value="loa:hunt_boar loa:hunt_bear"/&gt;</summary>
    [LoaCondition("activity_pursuit_is")]
    public sealed class ActivityPursuitIsCondition : ICondition, IDescribedScript
    {
        private readonly string[] _pursuit;

        public ActivityPursuitIsCondition(ScriptArgs args)
        {
            _pursuit = ActivityArgs.List(args.Require("value"));
        }

        public ConditionResult Evaluate(ScriptContext context) => ConditionResult.Of(
            context.Activities?.Run is ActivityRun run && _pursuit.Contains(run.Pursuit), "the pursuit is not that one");

        public ScriptLine? Describe(ScriptContext context) => new ScriptLine("{=loa_activity_pursuit_is}You are after the right pursuit", true);
    }

    /// <summary>The run's dilemmas are in one of these phases. &lt;Condition type="activity_phase_is" value="tracking"/&gt;</summary>
    [LoaCondition("activity_phase_is")]
    public sealed class ActivityPhaseIsCondition : ICondition, IDescribedScript
    {
        private readonly string[] _phases;

        public ActivityPhaseIsCondition(ScriptArgs args)
        {
            _phases = ActivityArgs.List(args.Require("value"));
        }

        public ConditionResult Evaluate(ScriptContext context) => ConditionResult.Of(
            context.Activities?.RunPhase is ActivityPhase phase && _phases.Contains(phase.Id), "the outing is not at that stage");

        public ScriptLine? Describe(ScriptContext context) => new ScriptLine("{=loa_activity_phase_is}The outing is at the right stage", true);
    }

    /// <summary>The run's site lies on one of these terrains, in lower case. &lt;Condition type="activity_terrain_is" value="forest"/&gt;</summary>
    [LoaCondition("activity_terrain_is")]
    public sealed class ActivityTerrainIsCondition : ICondition, IDescribedScript
    {
        private readonly string[] _terrains;

        public ActivityTerrainIsCondition(ScriptArgs args)
        {
            _terrains = ActivityArgs.List(args.Require("value")).Select(t => t.ToLowerInvariant()).ToArray();
        }

        public ConditionResult Evaluate(ScriptContext context) => ConditionResult.Of(
            context.Activities?.Run is ActivityRun run && _terrains.Contains(run.Terrain), "the grounds are not of that terrain");

        public ScriptLine? Describe(ScriptContext context) => new ScriptLine("{=loa_activity_terrain_is}The grounds suit it", true);
    }

    /// <summary>The run's choices have added at least this much to its chance. &lt;Condition type="activity_progress_at_least" value="10"/&gt;</summary>
    [LoaCondition("activity_progress_at_least")]
    public sealed class ActivityProgressAtLeastCondition : ICondition, IDescribedScript
    {
        private readonly int _value;

        public ActivityProgressAtLeastCondition(ScriptArgs args)
        {
            _value = args.RequireInt("value");
        }

        public ConditionResult Evaluate(ScriptContext context) => ConditionResult.Of(
            context.Activities?.Run is ActivityRun run && run.Progress >= _value, "the outing has not gone well enough");

        public ScriptLine? Describe(ScriptContext context) => new ScriptLine("{=loa_activity_progress_at_least}Your choices have added at least {VALUE} to the chance", true,
            ("VALUE", _value.ToString(CultureInfo.InvariantCulture)));
    }

    /// <summary>Opens the planning map for an activity. The cost is paid when the plan is confirmed. &lt;Effect type="start_activity" value="loa:hunt"/&gt;</summary>
    [LoaEffect("start_activity")]
    public sealed class StartActivityEffect : IEffect, IDescribedScript, IDescribedLines
    {
        private readonly string _activity;

        public StartActivityEffect(ScriptArgs args)
        {
            _activity = args.Require("value");
        }

        public EffectResult Apply(ScriptContext context) =>
            context.OpenActivityPlanning?.Invoke(_activity) == true ? EffectResult.Done("opened planning for " + _activity) : EffectResult.Skipped("activities are off");

        public ScriptLine? Describe(ScriptContext context) => new ScriptLine("{=loa_fx_start_activity}Choose where to hold it on the map", true);

        /// <summary>The plan, then the fee as a gold cost, so the decision lists it under Cost with the coin.</summary>
        public IEnumerable<ScriptLine> DescribeLines(ScriptContext context)
        {
            yield return Describe(context)!;
            var template = context.Activities?.Find(_activity);
            if (template != null && template.Cost > 0)
            {
                yield return new ScriptLine("{=loa_fx_start_activity_fee}{VALUE} gold, paid when you confirm the plan", false,
                    ("VALUE", ScriptLine.Signed(-template.Cost)))
                {
                    Resource = ScriptResource.Gold,
                    ResourceDelta = -template.Cost,
                };
            }
        }
    }

    /// <summary>At the start event: hunt the pursuit of this risk. &lt;Effect type="choose_activity_pursuit" value="medium"/&gt;</summary>
    [LoaEffect("choose_activity_pursuit")]
    public sealed class ChooseActivityPursuitEffect : IEffect, IDescribedScript
    {
        private readonly string _risk;

        public ChooseActivityPursuitEffect(ScriptArgs args)
        {
            _risk = args.Require("value");
        }

        public EffectResult Apply(ScriptContext context) =>
            context.Activities?.ChoosePursuit(_risk) == true ? EffectResult.Done("chose the " + _risk + " pursuit") : EffectResult.Skipped("no outing is choosing its pursuit");

        public ScriptLine? Describe(ScriptContext context)
        {
            var activities = context.Activities;
            var run = activities?.Run;
            var template = activities?.RunTemplate;
            var risk = template?.Risk(_risk);
            if (activities == null || run == null || template == null || risk == null)
            {
                return new ScriptLine("{=loa_fx_choose_pursuit_plain}Set out after this pursuit", true);
            }

            var chance = activities.ChanceFor(template, _risk, run.Terrain, 0).Total;
            return new ScriptLine("{=loa_fx_choose_pursuit}Set out after it: {CHANCE}% chance to start with; {PRESTIGE} prestige and {RENOWN} renown on success", true,
                ("CHANCE", chance.ToString(CultureInfo.InvariantCulture)),
                ("PRESTIGE", risk.Prestige.ToString(CultureInfo.InvariantCulture)),
                ("RENOWN", risk.Renown.ToString("0.#", CultureInfo.InvariantCulture)));
        }
    }

    /// <summary>Moves the outing's chance of success. &lt;Effect type="add_activity_progress" value="5"/&gt;</summary>
    [LoaEffect("add_activity_progress")]
    public sealed class AddActivityProgressEffect : IEffect, IDescribedScript
    {
        private readonly int _value;

        public AddActivityProgressEffect(ScriptArgs args)
        {
            _value = args.RequireInt("value");
            if (_value == 0 && !args.HasErrors)
            {
                args.Error("value must not be 0");
            }
        }

        public EffectResult Apply(ScriptContext context) =>
            context.Activities?.AddProgress(_value) == true ? EffectResult.Done($"outing chance {ScriptLine.Signed(_value)}") : EffectResult.Skipped("no outing is under way");

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_fx_activity_progress}{VALUE}% chance of success", _value > 0, ("VALUE", ScriptLine.Signed(_value)));
    }

    /// <summary>
    /// Gives the player XP in every skill of the run's pursuit (its skills attribute), such as a university course.
    /// &lt;Effect type="add_activity_skill_xp" value="800"/&gt;
    /// </summary>
    [LoaEffect("add_activity_skill_xp")]
    public sealed class AddActivitySkillXpEffect : IEffect, IDescribedScript, IDescribedLines
    {
        private readonly int _value;

        public AddActivitySkillXpEffect(ScriptArgs args)
        {
            _value = args.RequireInt("value");
            if ((_value < 1 || _value > 10000) && !args.HasErrors)
            {
                args.Error("value must be between 1 and 10000 skill XP");
            }
        }

        public EffectResult Apply(ScriptContext context)
        {
            var skills = context.Activities?.RunPursuit?.Skills;
            var hero = context.World.MainHeroId;
            if (skills == null || skills.Count == 0 || hero == null)
            {
                return EffectResult.Skipped("the outing's pursuit trains no skills");
            }

            var gained = 0;
            foreach (var skill in skills)
            {
                if (context.World.TryAddSkillXp(hero, skill, _value))
                {
                    gained++;
                }
            }

            return gained > 0 ? EffectResult.Done($"gained {_value} XP in {gained} skills") : EffectResult.Skipped("no pursuit skill could gain XP");
        }

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_fx_activity_skill_xp}{VALUE} XP in each skill you studied", true, ("VALUE", ScriptLine.Signed(_value)));

        /// <summary>One line per skill the course trains, so the conclusion shows each; the summary line before a course is chosen.</summary>
        public IEnumerable<ScriptLine> DescribeLines(ScriptContext context)
        {
            var skills = context.Activities?.RunPursuit?.Skills;
            if (skills == null || skills.Count == 0)
            {
                return new[] { Describe(context)! };
            }

            return skills.Select(skill => new ScriptLine("{=loa_fx_activity_skill_xp_one}{VALUE} {SKILL} XP", true,
                ("VALUE", ScriptLine.Signed(_value)), ("SKILL", "@skill:" + skill))).ToList();
        }
    }

    /// <summary>Ends the outing at once, with no outcome. &lt;Effect type="end_activity"/&gt;</summary>
    [LoaEffect("end_activity")]
    public sealed class EndActivityEffect : IEffect, IDescribedScript
    {
        public EndActivityEffect(ScriptArgs args)
        {
        }

        public EffectResult Apply(ScriptContext context) =>
            context.Activities?.End("ended by " + context.SourceId) == true ? EffectResult.Done("ended the outing") : EffectResult.Skipped("no outing is under way");

        public ScriptLine? Describe(ScriptContext context) => new ScriptLine("{=loa_fx_end_activity}End the outing", false);
    }

    /// <summary>
    /// Gives the trophy of the run's pursuit: its trophy type's artifact of this rarity.
    /// &lt;Effect type="give_activity_trophy" value="masterwork"/&gt;
    /// </summary>
    [LoaEffect("give_activity_trophy")]
    public sealed class GiveActivityTrophyEffect : IEffect, IDescribedScript
    {
        private readonly string _rarity;

        public GiveActivityTrophyEffect(ScriptArgs args)
        {
            _rarity = args.Require("value");
            if (_rarity != "common" && _rarity != "masterwork" && _rarity != "famed" && _rarity != "illustrious")
            {
                args.Error("value must be common, masterwork, famed or illustrious");
            }
        }

        public EffectResult Apply(ScriptContext context)
        {
            if (context.Activities == null || context.Artifacts == null)
            {
                return EffectResult.Skipped("activities or artifacts are off");
            }

            var result = context.Activities.GiveTrophy(_rarity, context.Artifacts, context.SourceId);
            return result == null ? EffectResult.Skipped("no pursuit with a trophy was chosen")
                : result.Ok ? EffectResult.Done("gave a " + _rarity + " trophy")
                : EffectResult.Skipped("the trophy could not be given: " + result.Failure);
        }

        public ScriptLine? Describe(ScriptContext context)
        {
            var pursuit = context.Activities?.RunPursuit;
            return pursuit == null
                ? new ScriptLine("{=loa_fx_trophy_plain}Gain a trophy", true)
                : pursuit.Trophy.Length == 0 ? null
                : new ScriptLine("{=loa_fx_trophy}Gain {ARTIFACT}", true, ("ARTIFACT", "@artifact:" + pursuit.Trophy + "_" + _rarity));
        }
    }

    /// <summary>
    /// Gives the prestige and renown of the run's risk, times the share. &lt;Effect type="add_activity_rewards" [share="2"]/&gt;
    /// </summary>
    [LoaEffect("add_activity_rewards")]
    public sealed class AddActivityRewardsEffect : IEffect, IDescribedScript
    {
        private readonly float _share;

        public AddActivityRewardsEffect(ScriptArgs args)
        {
            _share = args.OptionalFloat("share") ?? 1f;
            if (_share <= 0 || _share > 10)
            {
                args.Error("share must be above 0 and at most 10");
            }
        }

        public EffectResult Apply(ScriptContext context)
        {
            var risk = context.Activities?.RunRisk;
            if (risk == null)
            {
                return EffectResult.Skipped("no pursuit was chosen");
            }

            var prestige = Prestige(risk);
            var renown = risk.Renown * _share;
            var gained = prestige > 0 && context.Prestige != null ? context.Prestige.Gain(prestige, context.Modifiers) : 0f;
            var renowned = renown > 0 && context.Intrigue != null && context.World.MainHeroId is string hero && context.Intrigue.AddRenown(hero, renown, out _);
            return EffectResult.Done($"prestige {gained:0.#}, renown {(renowned ? renown.ToString("0.#", CultureInfo.InvariantCulture) : "none")}");
        }

        public ScriptLine? Describe(ScriptContext context)
        {
            var risk = context.Activities?.RunRisk;
            if (risk == null)
            {
                return new ScriptLine("{=loa_fx_activity_rewards_plain}Prestige and renown for the pursuit", true);
            }

            var prestige = Prestige(risk);
            return new ScriptLine("{=loa_fx_activity_rewards}+{PRESTIGE} prestige and +{RENOWN} renown", true,
                ("PRESTIGE", prestige.ToString(CultureInfo.InvariantCulture)),
                ("RENOWN", (risk.Renown * _share).ToString("0.#", CultureInfo.InvariantCulture)))
            {
                Resource = ScriptResource.Prestige,
                ResourceDelta = prestige,
            };
        }

        private int Prestige(ActivityRisk risk) => (int)Math.Round(risk.Prestige * _share, MidpointRounding.AwayFromZero);
    }

    internal static class ActivityArgs
    {
        public static string[] List(string value) => value.Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries);
    }
}
