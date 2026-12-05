using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace LOA.Services.Content
{
    /// <summary>
    /// Batch 3: reads &lt;Pose&gt; on events and options, and the names it accepts. The body poses and reactions are the
    /// ids vanilla dialogue uses with [ib:] and [rb:] (keys of Sandbox's conversation_animations.xml, which the game
    /// loads into ConversationAnimationManager.ConversationAnims); the faces are the facial idles vanilla uses with [if:]
    /// and CharacterHelper. Checked against refs/1.5.7. An overhaul may add its own, so an unknown name is a warning:
    /// the window looks every pose and reaction up again in game and skips any the game doesn't have.
    /// <code>
    /// &lt;Pose who="player|actor" [pose="aggressive"] [face="convo_annoyed"] [reaction="positive|negative"] [action="act_cheer_1"] [when="always|success|failure"]/&gt;
    /// </code>
    /// An action is any act_ name from the game's warrior action set, the one the event window's figures use. There are
    /// thousands and overhauls add more, so the loader only checks its form; the window checks it against the person's
    /// action set in game (see <see cref="ChooseOneShot"/>).
    /// </summary>
    internal static class EventPoses
    {
        public const string PoseElement = "Pose";

        public static readonly IReadOnlyCollection<string> BodyPoses = new HashSet<string>(StringComparer.Ordinal)
        {
            "normal", "normal2", "aggressive", "aggressive2", "closed", "closed2", "confident", "confident2", "confident3",
            "demure", "demure2", "hip", "hip2", "nervous", "nervous2", "warrior", "warrior2", "weary", "weary2",
        };

        public static readonly IReadOnlyCollection<string> Reactions = new HashSet<string>(StringComparer.Ordinal) { "positive", "negative" };

        public static readonly IReadOnlyCollection<string> Faces = new HashSet<string>(StringComparer.Ordinal)
        {
            "convo_normal", "convo_thinking", "convo_stern", "convo_very_stern", "convo_calm_friendly", "convo_grave",
            "convo_nonchalant", "convo_relaxed_happy", "convo_undecided_open", "convo_undecided_closed", "convo_pondering",
            "convo_mocking_aristocratic", "convo_mocking_teasing", "convo_mocking_revenge", "convo_furious", "convo_angry",
            "convo_annoyed", "convo_irritable", "convo_insulted", "convo_aggressive", "convo_bared_teeth", "convo_astonished",
            "convo_shocked", "convo_disbelief", "convo_dismayed", "convo_worried", "convo_nervous", "convo_nervous2",
            "convo_focused_happy", "convo_excited", "convo_approving", "convo_happy", "convo_huge_smile", "convo_merry",
            "convo_delighted", "convo_grateful", "convo_innocent_smile", "convo_evil_smile", "convo_predatory",
            "convo_contemptuous", "convo_confused_annoyed", "convo_confused_normal", "convo_bemused", "convo_bored",
            "convo_bored2", "convo_beaten", "idle_angry", "idle_happy",
        };

        private static readonly HashSet<string> KnownAttributes = new HashSet<string>(StringComparer.Ordinal)
        {
            "who", "pose", "face", "reaction", "action", "when",
        };

        /// <summary>The form of an action name: act_ and then lower case letters, digits and underscores, as in
        /// Native's action_sets.xml.</summary>
        private static readonly Regex ActionName = new Regex("^act_[a-z0-9_]+$", RegexOptions.CultureInvariant);

        /// <summary>
        /// Reads one &lt;Pose&gt;. <paramref name="onOption"/> allows when=""; on an event the pose is for the choosing
        /// page, so there is no result yet. Null, with an issue, when it can't be used.
        /// </summary>
        public static EventPose? Read(XElement element, string where, string file, int line, List<ContentIssue> issues, bool onOption)
        {
            foreach (var attribute in element.Attributes().Where(a => !a.IsNamespaceDeclaration))
            {
                if (!KnownAttributes.Contains(attribute.Name.LocalName))
                {
                    issues.Add(new ContentIssue(file, line, $"{where} <{PoseElement}>: unknown attribute {attribute.Name.LocalName}"));
                }
            }

            PoseTarget who;
            switch (Attr(element, "who"))
            {
                case "player":
                    who = PoseTarget.Player;
                    break;
                case "actor":
                    who = PoseTarget.Actor;
                    break;
                default:
                    issues.Add(new ContentIssue(file, line, $"{where} <{PoseElement}> needs who=\"player\" or who=\"actor\""));
                    return null;
            }

            var when = PoseWhen.Always;
            var whenText = Attr(element, "when");
            if (whenText != null)
            {
                if (!onOption)
                {
                    issues.Add(new ContentIssue(file, line, $"{where} <{PoseElement}>: when=\"...\" only goes on an option's pose, which shows on its outcome"));
                }
                else if (whenText == "success")
                {
                    when = PoseWhen.Success;
                }
                else if (whenText == "failure")
                {
                    when = PoseWhen.Failure;
                }
                else if (whenText != "always")
                {
                    issues.Add(new ContentIssue(file, line, $"{where} <{PoseElement}>: when=\"{whenText}\" must be always, success or failure"));
                    return null;
                }
            }

            var pose = Attr(element, "pose");
            var face = Attr(element, "face");
            var reaction = Attr(element, "reaction");
            var action = Attr(element, "action");
            if (action != null && !ActionName.IsMatch(action))
            {
                issues.Add(new ContentIssue(file, line,
                    $"{where} <{PoseElement}>: action=\"{action}\" must be a game action name such as act_cheer_1: act_, then lower case letters, digits and underscores"));
                return null;
            }

            if (pose == null && face == null && reaction == null && action == null)
            {
                issues.Add(new ContentIssue(file, line, $"{where} <{PoseElement}> needs a pose, a face, a reaction or an action"));
                return null;
            }

            Warn(pose, BodyPoses, "pose", where, file, line, issues);
            Warn(face, Faces, "face", where, file, line, issues);
            Warn(reaction, Reactions, "reaction", where, file, line, issues);
            return new EventPose(who, pose, face, reaction, when, action);
        }

        /// <summary>
        /// Picks the one-off animation a pose plays on top of its idle: the action if the person's action set has it,
        /// otherwise the reaction, if there is one and the body pose has it. Both are custom animations on the same
        /// figure, so only one can play. The game lookups come in as functions so this can be tested without the game.
        /// </summary>
        /// <param name="hasAction">True if the person's warrior action set has this act_ name.</param>
        /// <param name="findReaction">The act_ name for a reaction in the body pose being used, or null.</param>
        /// <param name="warnings">Gets a line for each name the game didn't have.</param>
        public static string? ChooseOneShot(EventPose pose, string? bodyPose, Func<string, bool> hasAction, Func<string, string?> findReaction, List<string> warnings)
        {
            if (pose.Action != null)
            {
                if (hasAction(pose.Action))
                {
                    return pose.Action;
                }

                warnings.Add(pose.Reaction != null
                    ? $"Action \"{pose.Action}\" isn't in this person's action set; playing reaction \"{pose.Reaction}\" instead"
                    : $"Action \"{pose.Action}\" isn't in this person's action set; skipped");
            }

            if (pose.Reaction == null)
            {
                return null;
            }

            var reaction = findReaction(pose.Reaction);
            if (string.IsNullOrEmpty(reaction))
            {
                warnings.Add($"Reaction \"{pose.Reaction}\" isn't in pose \"{bodyPose}\"; skipped");
                return null;
            }

            return reaction;
        }

        private static void Warn(string? value, IReadOnlyCollection<string> known, string attribute, string where, string file, int line, List<ContentIssue> issues)
        {
            if (value != null && !((HashSet<string>)known).Contains(value))
            {
                issues.Add(new ContentIssue(file, line,
                    $"{where} <{PoseElement}>: {attribute}=\"{value}\" isn't one the game ships with. It is skipped in game unless a mod adds it",
                    isWarning: true));
            }
        }

        private static string? Attr(XElement element, string name)
        {
            var value = element.Attribute(name)?.Value?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }
    }
}
