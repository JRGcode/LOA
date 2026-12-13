using System;
using System.Collections.Generic;
using LOA.Services.Scripting;

namespace LOA.Services.Content
{
    /// <summary>The moments that can fire a random event (C15). followup events only fire from start_event.</summary>
    public static class EventTriggers
    {
        public const string Daily = "daily";
        public const string SettlementEntered = "settlement_entered";
        public const string SeaTravel = "sea_travel";
        public const string TownNight = "town_night";
        public const string RoadNight = "road_night";
        public const string PetDaily = "pet_daily";
        public const string TownWait = "town_wait";
        public const string BattleWon = "battle_won";
        public const string BattleLost = "battle_lost";
        public const string ContractFinished = "contract_finished";
        public const string ProvisionsLow = "provisions_low";
        public const string HeroDeath = "hero_death";
        public const string HeroExecution = "hero_execution";
        public const string Followup = "followup";

        /// <summary>Never rolled: an activity (the hunt) draws its dilemmas from events with this trigger.</summary>
        public const string Activity = "activity";

        public static readonly IReadOnlyList<string> All = new[]
        {
            Daily, SettlementEntered, TownWait, TownNight, RoadNight, PetDaily, SeaTravel, BattleWon, BattleLost, ContractFinished, ProvisionsLow, HeroDeath, HeroExecution, Followup, Activity,
        };

        public static bool IsKnown(string? trigger) => trigger != null && System.Array.IndexOf((string[])All, trigger) >= 0;

        public static bool IsDeathMemory(string? trigger) => trigger == HeroDeath || trigger == HeroExecution;

        /// <summary>True for a trigger that is never rolled on its own: followups and activity dilemmas.</summary>
        public static bool IsNeverRolled(string? trigger) => trigger == Followup || trigger == Activity;
    }

    /// <summary>An &lt;EventCategory&gt;: a group of events that share a cooldown, e.g. travel danger or camp life.</summary>
    public sealed class EventCategoryTemplate
    {
        public EventCategoryTemplate(string id, string? name, int cooldownDays)
        {
            Id = id;
            Name = name;
            CooldownDays = cooldownDays;
        }

        public string Id { get; }

        public string? Name { get; }

        /// <summary>Days after any event of this category fires before another of it can.</summary>
        public int CooldownDays { get; }
    }

    /// <summary>
    /// A hero the event is about, picked when it fires: &lt;Scope name="deserter" pick="companion"&gt;. Each
    /// candidate is tested against the conditions with that candidate as the default scope.
    /// </summary>
    public sealed class EventScopeTemplate
    {
        public EventScopeTemplate(string name, string pick, bool optional, ICondition? filter)
        {
            Name = name;
            Pick = pick;
            Optional = optional;
            Filter = filter;
        }

        public string Name { get; }

        /// <summary>One of <see cref="HeroPicks"/>.</summary>
        public string Pick { get; }

        /// <summary>When true, the event can fire with no hero in this scope; otherwise it needs one.</summary>
        public bool Optional { get; }

        public ICondition? Filter { get; }
    }

    /// <summary>A trait an option expresses, e.g. "mercy" or "-generosity" (against it).</summary>
    public readonly struct TraitTag
    {
        public TraitTag(string trait, int sign)
        {
            Trait = trait;
            Sign = sign < 0 ? -1 : 1;
        }

        public string Trait { get; }

        /// <summary>+1 when the option shows the trait, -1 when it goes against it.</summary>
        public int Sign { get; }

        public override string ToString() => (Sign < 0 ? "-" : string.Empty) + Trait;
    }

    /// <summary>A skill check on an option: &lt;Check skill="charm" difficulty="80" [target="lord"] [traitStep="10"]/&gt;.</summary>
    public sealed class EventCheckTemplate
    {
        public EventCheckTemplate(string skill, int difficulty, string? target, int traitStep, string? subject = null)
        {
            Skill = skill;
            Difficulty = difficulty;
            Target = target;
            TraitStep = traitStep;
            Subject = subject;
            Skills = new[] { skill };
        }

        /// <summary>A skill id, e.g. charm or roguery.</summary>
        public string Skill { get; }
        public IReadOnlyList<string> Skills { get; internal init; }
        public string? Opponent { get; internal init; }
        public string? BonusStat { get; internal init; }

        public int Difficulty { get; }

        /// <summary>A scope whose traits also count, e.g. the lord being persuaded. Null for none.</summary>
        public string? Target { get; }

        /// <summary>Success chance points per trait level. The design's starting point is 10.</summary>
        public int TraitStep { get; }

        /// <summary>The hero whose skill is rolled. Defaults to the player.</summary>
        public string? Subject { get; }
    }

    /// <summary>One choice in an event window.</summary>
    public sealed class EventOptionTemplate
    {
        public EventOptionTemplate(
            string id,
            string text,
            string? tooltip,
            string? resultText,
            string? failText,
            ICondition? showIf,
            ICondition? validIf,
            EventCheckTemplate? check,
            IReadOnlyList<TraitTag> traits,
            int traitXp,
            IReadOnlyList<IEffect> effects,
            IReadOnlyList<IEffect> onFailure)
        {
            Id = id;
            Text = text;
            Tooltip = tooltip;
            ResultText = resultText;
            FailText = failText;
            ShowIf = showIf;
            ValidIf = validIf;
            Check = check;
            Traits = traits;
            TraitXp = traitXp;
            Effects = effects;
            OnFailure = onFailure;
        }

        /// <summary>Unique within the event. Chains branch on it.</summary>
        public string Id { get; }

        public string Text { get; }

        /// <summary>Extra words for the option's tooltip, above the effect lines.</summary>
        public string? Tooltip { get; }

        /// <summary>What the window says after the option is chosen (and the check passes).</summary>
        public string? ResultText { get; }

        /// <summary>What the window says when the check fails.</summary>
        public string? FailText { get; }

        /// <summary>When false the option isn't shown at all.</summary>
        public ICondition? ShowIf { get; }

        /// <summary>When false the option is shown greyed out with the reason.</summary>
        public ICondition? ValidIf { get; }

        public EventCheckTemplate? Check { get; }

        /// <summary>The traits the option expresses: they shift its check and earn trait XP when chosen.</summary>
        public IReadOnlyList<TraitTag> Traits { get; }

        /// <summary>Trait XP for each tagged trait when the option is chosen, in the tag's direction. 0 for none.</summary>
        public int TraitXp { get; }

        /// <summary>Run when the option is chosen, or when its check passes.</summary>
        public IReadOnlyList<IEffect> Effects { get; }

        /// <summary>Run instead of <see cref="Effects"/> when the check fails.</summary>
        public IReadOnlyList<IEffect> OnFailure { get; }

        /// <summary>Batch 3: how the people in the window stand and react on this option's outcome page.</summary>
        public IReadOnlyList<EventPose> Poses { get; internal set; } = Array.Empty<EventPose>();
    }

    /// <summary>Who an &lt;Pose&gt; is for.</summary>
    public enum PoseTarget
    {
        Player,
        Actor,
    }

    /// <summary>When an option's &lt;Pose&gt; applies on its outcome page.</summary>
    public enum PoseWhen
    {
        Always,
        Success,
        Failure,
    }

    /// <summary>
    /// Batch 3: a &lt;Pose&gt; on an event or option. How the 3D player or actor stands (a conversation body pose such as
    /// "aggressive"), their face ("convo_annoyed") and a one-off reaction ("positive" or "negative"), as vanilla
    /// dialogue lines do with [ib:], [if:] and [rb:], or a one-off game action ("act_cheer_1"). On an event it applies
    /// while choosing; on an option, on its outcome page.
    /// </summary>
    public sealed class EventPose
    {
        public EventPose(PoseTarget who, string? pose, string? face, string? reaction, PoseWhen when, string? action = null)
        {
            Who = who;
            Pose = pose;
            Face = face;
            Reaction = reaction;
            When = when;
            Action = action;
        }

        public PoseTarget Who { get; }

        /// <summary>A conversation body pose id, from Sandbox's conversation_animations.xml. Null keeps the hero's own.</summary>
        public string? Pose { get; }

        /// <summary>A facial idle such as "convo_grave". Null keeps the hero's own.</summary>
        public string? Face { get; }

        /// <summary>"positive" or "negative": played once, then back to the pose. Null for none.</summary>
        public string? Reaction { get; }

        /// <summary>An act_ action from the warrior action set, played once in place of the reaction; the reaction
        /// is the fallback when the game doesn't have it. Null for none.</summary>
        public string? Action { get; }

        public PoseWhen When { get; }

        /// <summary>True if an option's pose applies to an outcome with this result.</summary>
        public bool AppliesTo(bool hadCheck, bool success) =>
            When == PoseWhen.Always || (hadCheck && (When == PoseWhen.Success) == success);
    }

    /// <summary>An &lt;Event&gt;: a CK3-style pop-up with a story and 1 to 4 options (C15).</summary>
    public sealed class EventTemplate : ISettingTagged
    {
        public EventTemplate(
            string id,
            string? category,
            string trigger,
            int weight,
            int cooldownDays,
            string title,
            string text,
            string? art,
            string? icon,
            string? actor,
            string? setting,
            ICondition? showIf,
            IReadOnlyList<EventScopeTemplate> scopes,
            IReadOnlyList<EventOptionTemplate> options,
            IReadOnlyList<ScriptReference> references)
        {
            Id = id;
            Category = category;
            Trigger = trigger;
            Weight = weight;
            CooldownDays = cooldownDays;
            Title = title;
            Text = text;
            Art = art;
            Icon = icon;
            Actor = actor;
            Setting = setting;
            ShowIf = showIf;
            Scopes = scopes;
            Options = options;
            References = references;
        }

        public string Id { get; }

        public string? Category { get; }

        /// <summary>One of <see cref="EventTriggers"/>.</summary>
        public string Trigger { get; }

        /// <summary>Its chance against the other events the same trigger can fire.</summary>
        public int Weight { get; }

        public int CooldownDays { get; }

        public string Title { get; }

        public string Text { get; }

        /// <summary>A background picture, "Module/path" without .png, as camp art. Null for the default.</summary>
        public string? Art { get; }
        public string? FallbackArt { get; internal set; }
        public string? WaitForSettlement { get; internal set; }

        /// <summary>The round icon by the title, same form as <see cref="Art"/>.</summary>
        public string? Icon { get; }

        /// <summary>The scope whose hero stands on the right of the window, across from the player.</summary>
        public string? Actor { get; }

        public string? Setting { get; }

        public ICondition? ShowIf { get; }

        public IReadOnlyList<EventScopeTemplate> Scopes { get; }

        public IReadOnlyList<EventOptionTemplate> Options { get; }

        /// <summary>Scripted blocks and events it names, checked once every pack has loaded.</summary>
        public IReadOnlyList<ScriptReference> References { get; }

        /// <summary>Batch 3: how the people in the window stand while the player chooses.</summary>
        public IReadOnlyList<EventPose> Poses { get; internal set; } = Array.Empty<EventPose>();

        /// <summary>Batch 6: when the 3D player and actor stand in front of the event's art.</summary>
        public EventFigures Figures { get; internal set; } = EventFigures.Auto;

        public bool IsRandom => !EventTriggers.IsNeverRolled(Trigger);
    }

    /// <summary>
    /// Batch 6: when the 3D figures stand in front of an event's art, from figures="..." on the event. Auto keeps the
    /// first rule: in front of the placeholder art, or of any art when the event has an actor. Player always shows the
    /// player, and the actor beside them when there is one. None shows no one, for art that fills the frame.
    /// </summary>
    public enum EventFigures
    {
        Auto,
        Player,
        None,
    }

    /// <summary>Batch 6: the rule behind <see cref="EventFigures"/>, kept out of the view model so tests can reach it.</summary>
    public static class EventFigureRule
    {
        public static readonly IReadOnlyList<string> Names = new[] { "auto", "player", "none" };

        public static bool TryParse(string? value, out EventFigures figures)
        {
            switch (value)
            {
                case null:
                case "auto":
                    figures = EventFigures.Auto;
                    return true;
                case "player":
                    figures = EventFigures.Player;
                    return true;
                case "none":
                    figures = EventFigures.None;
                    return true;
                default:
                    figures = EventFigures.Auto;
                    return false;
            }
        }

        /// <summary>Whether the figures show. A preview picture (an artifact being made) always hides them.</summary>
        public static bool Show(EventFigures figures, bool hasPreviewArt, bool defaultArt, bool hasActor)
        {
            if (hasPreviewArt)
            {
                return false;
            }

            return figures switch
            {
                EventFigures.Player => true,
                EventFigures.None => false,
                _ => defaultArt || hasActor,
            };
        }
    }
}
