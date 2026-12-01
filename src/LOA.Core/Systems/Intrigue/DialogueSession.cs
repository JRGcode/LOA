using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Scripting;
using LOA.Systems.Events;

namespace LOA.Systems.Intrigue
{
    /// <summary>One answer the player can give in a dialogue node, as shown.</summary>
    public sealed class DialogueOptionView
    {
        public DialogueOptionView(DialogueOptionTemplate template, EventOptionView view)
        {
            Template = template;
            View = view;
        }

        public DialogueOptionTemplate Template { get; }

        /// <summary>The event window's view of it: enabled, reasons, effects, odds and whether it calls in a favour.</summary>
        public EventOptionView View { get; }

        public string Id => Template.Option.Id;
    }

    /// <summary>What choosing an answer did.</summary>
    public sealed class DialogueStep
    {
        public DialogueStep(string optionId, bool success, bool hadCheck, string? text, IReadOnlyList<ScriptLine> lines, bool over)
        {
            OptionId = optionId;
            Success = success;
            HadCheck = hadCheck;
            Text = text;
            Lines = lines;
            Over = over;
        }

        public string OptionId { get; }

        public bool Success { get; }

        public bool HadCheck { get; }

        /// <summary>The option's result or fail text, or null.</summary>
        public string? Text { get; }

        /// <summary>What the effects that ran do.</summary>
        public IReadOnlyList<ScriptLine> Lines { get; }

        /// <summary>True when the dialogue has ended.</summary>
        public bool Over { get; }
    }

    /// <summary>
    /// A dialogue being played (C22), live in a conversation or as pages of the event window. Plain C#: both the
    /// conversation lines and the event window drive it through <see cref="Options"/> and <see cref="Choose"/>.
    /// </summary>
    public sealed class DialogueSession
    {
        private readonly IRandom _random;
        private readonly IntrigueService? _intrigue;

        public DialogueSession(DialogueTemplate dialogue, ScriptContext context, IRandom random, IntrigueService? intrigue)
        {
            Dialogue = dialogue ?? throw new ArgumentNullException(nameof(dialogue));
            Context = context ?? throw new ArgumentNullException(nameof(context));
            _random = random ?? throw new ArgumentNullException(nameof(random));
            _intrigue = intrigue;
            NodeId = dialogue.Start;
            if (intrigue != null)
            {
                Context.Intrigue ??= intrigue;
            }
        }

        public DialogueTemplate Dialogue { get; }

        public ScriptContext Context { get; }

        public string? NodeId { get; private set; }

        public DialogueNodeTemplate? Node => Dialogue.Node(NodeId);

        public bool IsOver => Node == null;

        /// <summary>The scope who speaks the current node.</summary>
        public string SpeakerScope => Node?.Speaker ?? Dialogue.Speaker;

        /// <summary>The hero who speaks the current node, or null when the scope isn't set.</summary>
        public string? SpeakerId => Context.TryGetHero(SpeakerScope, out var hero, out _) ? hero : null;

        /// <summary>The answers that show in the current node.</summary>
        public List<DialogueOptionView> Options()
        {
            var views = new List<DialogueOptionView>();
            var node = Node;
            if (node == null)
            {
                return views;
            }

            foreach (var template in node.Options)
            {
                var option = template.Option;
                if (option.ShowIf != null && !EffectRunner.Check(option.ShowIf, Context, IntrigueService.SystemName).Passed)
                {
                    continue;
                }

                if (template.Favour != null && !FavourUsable(template.Favour))
                {
                    continue;
                }

                var enabled = option.ValidIf == null || EffectRunner.Check(option.ValidIf, Context, IntrigueService.SystemName).Passed;
                var reasons = enabled ? new List<ScriptLine>() : ScriptDescriber.FailingConditions(option.ValidIf, Context);
                var odds = template.Favour != null ? null : Odds(template);
                views.Add(new DialogueOptionView(template,
                    new EventOptionView(option, enabled, reasons, ScriptDescriber.Effects(option.Effects, Context), odds, template.Favour != null)));
            }

            return views;
        }

        /// <summary>The odds of an answer's check, or null when it has none.</summary>
        public EventOdds? Odds(DialogueOptionTemplate template)
        {
            var option = template.Option;
            return option.Check == null ? null : EventService.CheckOdds(option.Check, option.Traits, Context);
        }

        /// <summary>Gives an answer: calls in its favour or rolls its check, runs its effects and moves to the next node.</summary>
        public DialogueStep? Choose(string optionId)
        {
            var view = Options().FirstOrDefault(o => o.Id == optionId);
            if (view == null || !view.View.Enabled)
            {
                LoaLog.Warn(IntrigueService.SystemName, $"Option {optionId} of {Dialogue.Id} node {NodeId} can't be chosen now");
                return null;
            }

            var template = view.Template;
            var option = template.Option;
            if (template.Favour != null && Context.TryGetHero(template.Favour, out var owing, out _))
            {
                _intrigue?.UseFavour(owing, out _);
            }

            var odds = view.View.Odds;
            var success = odds == null || _random.Next(100) < odds.Chance;
            if (option.TraitXp > 0 && Context.Heroes != null)
            {
                foreach (var tag in option.Traits)
                {
                    try
                    {
                        Context.Heroes.AddPlayerTraitXp(tag.Trait, option.TraitXp * tag.Sign);
                    }
                    catch (Exception ex)
                    {
                        LoaLog.Warn(IntrigueService.SystemName, $"Could not give {tag} trait XP for {Dialogue.Id}: {ex.Message}");
                    }
                }
            }

            var effects = success ? option.Effects : option.OnFailure;
            var lines = ScriptDescriber.Effects(effects, Context);
            EffectRunner.Run(effects, Context, IntrigueService.SystemName);
            var text = success ? option.ResultText : option.FailText ?? option.ResultText;
            NodeId = success ? template.Next : template.FailNext ?? template.Next;
            LoaLog.Info(IntrigueService.SystemName,
                $"{Dialogue.Id}: chose {optionId}{(odds == null ? string.Empty : success ? " and passed" : " and failed")}, now at {NodeId ?? "the end"}");
            return new DialogueStep(optionId, success, odds != null, text, lines, IsOver);
        }

        /// <summary>Ends the dialogue at once, as when the window or the conversation closes.</summary>
        public void Close() => NodeId = null;

        private bool FavourUsable(string scope) =>
            _intrigue != null && Context.TryGetHero(scope, out var hero, out _) && _intrigue.HasFavour(hero, false);
    }
}
