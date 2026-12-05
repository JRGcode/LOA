using System;
using System.Collections.Generic;
using LOA.Services.Content;
using LOA.UI.Events;
using Xunit;

namespace LOA.Tests
{
    /// <summary>Batch 3: &lt;Pose&gt; on events and options, and the event window's page-turn slide.</summary>
    public sealed class EventPoseTests : IDisposable
    {
        private readonly XmlPack _pack = new XmlPack();

        public void Dispose() => _pack.Dispose();

        private static string Event(string attributes, string inner) =>
            $"<Event id=\"a:meet\" title=\"{{=a_t}}Title\" text=\"{{=a_x}}Text\" trigger=\"followup\" {attributes}>{inner}</Event>";

        private const string Scope = "<Scope name=\"stranger\" pick=\"notable_here\"/>";

        [Fact]
        public void PosesLoadOnEventsAndOptions()
        {
            var set = _pack.Load(("Events", Event("actor=\"stranger\"", Scope
                + "<Pose who=\"actor\" pose=\"aggressive\" face=\"convo_annoyed\"/>"
                + "<Option id=\"talk\" text=\"{=a_go}Talk\"><Check skill=\"Charm\" difficulty=\"50\"/>"
                + "<Pose who=\"actor\" reaction=\"positive\" when=\"success\"/><Pose who=\"player\" pose=\"weary\" when=\"failure\"/></Option>")));
            Assert.True(set.ErrorCount == 0, string.Join(Environment.NewLine, set.Issues));
            var template = set.Events.Find("a:meet")!;
            var pose = Assert.Single(template.Poses);
            Assert.Equal(PoseTarget.Actor, pose.Who);
            Assert.Equal("aggressive", pose.Pose);
            Assert.Equal("convo_annoyed", pose.Face);
            Assert.Null(pose.Reaction);
            var option = template.Options[0];
            Assert.Equal(2, option.Poses.Count);
            Assert.Equal(PoseWhen.Success, option.Poses[0].When);
            Assert.Equal(PoseTarget.Player, option.Poses[1].Who);
        }

        [Fact]
        public void APoseWithoutAnythingToDoIsAnError()
        {
            var set = _pack.Load(("Events", Event(string.Empty, "<Option id=\"go\" text=\"{=a_go}Go\"><Pose who=\"player\"/></Option>")));
            Assert.Contains(set.Issues, i => !i.IsWarning && i.Message.Contains("needs a pose, a face, a reaction or an action"));
        }

        [Fact]
        public void WhoMustBePlayerOrActor()
        {
            var set = _pack.Load(("Events", Event(string.Empty, "<Pose who=\"horse\" pose=\"normal\"/><Option id=\"go\" text=\"{=a_go}Go\"/>")));
            Assert.Contains(set.Issues, i => !i.IsWarning && i.Message.Contains("who=\"player\""));
        }

        [Fact]
        public void WhenOnlyGoesOnOptions()
        {
            var set = _pack.Load(("Events", Event(string.Empty, "<Pose who=\"player\" pose=\"normal\" when=\"success\"/><Option id=\"go\" text=\"{=a_go}Go\"/>")));
            Assert.Contains(set.Issues, i => !i.IsWarning && i.Message.Contains("only goes on an option"));
        }

        [Fact]
        public void AnUnknownNameIsOnlyAWarning()
        {
            var set = _pack.Load(("Events", Event(string.Empty, "<Option id=\"go\" text=\"{=a_go}Go\"><Pose who=\"player\" pose=\"dancing\" face=\"convo_grave\"/></Option>")));
            Assert.Equal(0, set.ErrorCount);
            Assert.Contains(set.Issues, i => i.IsWarning && i.Message.Contains("pose=\"dancing\""));
            Assert.DoesNotContain(set.Issues, i => i.Message.Contains("convo_grave"));
            Assert.Single(set.Events.Find("a:meet")!.Options[0].Poses);
        }

        [Fact]
        public void AnActorPoseNeedsAnActor()
        {
            var set = _pack.Load(("Events", Event(string.Empty, "<Pose who=\"actor\" pose=\"normal\"/><Option id=\"go\" text=\"{=a_go}Go\"/>")));
            Assert.Contains(set.Issues, i => i.IsWarning && i.Message.Contains("needs actor="));
        }

        [Theory]
        [InlineData(PoseWhen.Always, false, false, true)]
        [InlineData(PoseWhen.Always, true, false, true)]
        [InlineData(PoseWhen.Success, true, true, true)]
        [InlineData(PoseWhen.Success, true, false, false)]
        [InlineData(PoseWhen.Failure, true, false, true)]
        [InlineData(PoseWhen.Failure, true, true, false)]
        [InlineData(PoseWhen.Success, false, false, false)]
        [InlineData(PoseWhen.Failure, false, false, false)]
        public void AnOptionPoseFollowsTheResult(PoseWhen when, bool hadCheck, bool success, bool applies)
        {
            Assert.Equal(applies, new EventPose(PoseTarget.Player, "normal", null, null, when).AppliesTo(hadCheck, success));
        }

        [Fact]
        public void EveryShippedPoseNameIsKnown()
        {
            // LOA's own events should only use names the game ships with.
            Assert.Contains("aggressive", EventPoses.BodyPoses);
            Assert.Contains("negative", EventPoses.Reactions);
            Assert.Contains("convo_annoyed", EventPoses.Faces);
        }

        // ----- Raw actions (action="act_...") -----

        [Fact]
        public void AnActionAloneIsEnoughForAPose()
        {
            var set = _pack.Load(("Events", Event(string.Empty, "<Option id=\"go\" text=\"{=a_go}Go\"><Pose who=\"player\" action=\"act_cheer_1\"/></Option>")));
            Assert.True(set.Issues.Count == 0, string.Join(Environment.NewLine, set.Issues));
            var pose = Assert.Single(set.Events.Find("a:meet")!.Options[0].Poses);
            Assert.Equal("act_cheer_1", pose.Action);
            Assert.Null(pose.Reaction);
        }

        [Fact]
        public void AnActionLoadsBesideTheOtherParts()
        {
            var set = _pack.Load(("Events", Event("actor=\"stranger\"", Scope
                + "<Pose who=\"actor\" pose=\"demure\" face=\"convo_grateful\" reaction=\"positive\" action=\"act_main_story_conspirator_kneel_down_1\"/>"
                + "<Option id=\"go\" text=\"{=a_go}Go\"/>")));
            Assert.True(set.ErrorCount == 0, string.Join(Environment.NewLine, set.Issues));
            var pose = Assert.Single(set.Events.Find("a:meet")!.Poses);
            Assert.Equal("demure", pose.Pose);
            Assert.Equal("positive", pose.Reaction);
            Assert.Equal("act_main_story_conspirator_kneel_down_1", pose.Action);
        }

        [Theory]
        [InlineData("cheer_1")]
        [InlineData("act_Cheer_1")]
        [InlineData("act_")]
        [InlineData("act_cheer 1")]
        [InlineData("anim_cheer_1")]
        public void AnActionMustLookLikeAGameAction(string action)
        {
            var set = _pack.Load(("Events", Event(string.Empty, $"<Option id=\"go\" text=\"{{=a_go}}Go\"><Pose who=\"player\" pose=\"normal\" action=\"{action}\"/></Option>")));
            // An error in a pose is an error in its event, which is skipped like any other bad content.
            Assert.Contains(set.Issues, i => !i.IsWarning && i.Message.Contains("must be a game action name"));
        }

        private static EventPose Pose(string? reaction, string? action) =>
            new EventPose(PoseTarget.Player, "normal", null, reaction, PoseWhen.Always, action);

        private static string? Reactions(string reaction) =>
            reaction == "positive" ? "act_conversation_normal_positive" : null;

        [Fact]
        public void AnActionTheGameHasIsPlayed()
        {
            var warnings = new List<string>();
            var played = EventPoses.ChooseOneShot(Pose("positive", "act_cheer_1"), "normal", name => name == "act_cheer_1", Reactions, warnings);
            Assert.Equal("act_cheer_1", played);
            Assert.Empty(warnings);
        }

        [Fact]
        public void AMissingActionFallsBackToTheReaction()
        {
            var warnings = new List<string>();
            var played = EventPoses.ChooseOneShot(Pose("positive", "act_dance_99"), "normal", _ => false, Reactions, warnings);
            Assert.Equal("act_conversation_normal_positive", played);
            var warning = Assert.Single(warnings);
            Assert.Contains("act_dance_99", warning);
            Assert.Contains("playing reaction \"positive\" instead", warning);
        }

        [Fact]
        public void AMissingActionWithoutAReactionPlaysNothing()
        {
            var warnings = new List<string>();
            Assert.Null(EventPoses.ChooseOneShot(Pose(null, "act_dance_99"), "normal", _ => false, Reactions, warnings));
            Assert.Contains("skipped", Assert.Single(warnings));
        }

        [Fact]
        public void AMissingActionAndAMissingReactionWarnTwice()
        {
            var warnings = new List<string>();
            Assert.Null(EventPoses.ChooseOneShot(Pose("shrug", "act_dance_99"), "normal", _ => false, Reactions, warnings));
            Assert.Equal(2, warnings.Count);
        }

        [Fact]
        public void WithoutAnActionTheReactionPlaysAsBefore()
        {
            var warnings = new List<string>();
            var asked = false;
            var played = EventPoses.ChooseOneShot(Pose("positive", null), "normal", _ => asked = true, Reactions, warnings);
            Assert.Equal("act_conversation_normal_positive", played);
            Assert.False(asked);
            Assert.Empty(warnings);
        }

        [Fact]
        public void AnUnknownReactionIsSkippedWithAWarning()
        {
            var warnings = new List<string>();
            Assert.Null(EventPoses.ChooseOneShot(Pose("shrug", null), "normal", _ => true, Reactions, warnings));
            Assert.Contains("isn't in pose \"normal\"", Assert.Single(warnings));
        }

        [Fact]
        public void APoseWithNeitherPlaysNothing()
        {
            var warnings = new List<string>();
            Assert.Null(EventPoses.ChooseOneShot(Pose(null, null), "normal", _ => true, Reactions, warnings));
            Assert.Empty(warnings);
        }

        // ----- The page-turn slide -----

        [Fact]
        public void TheFirstPageUsesTheIncomingSlide()
        {
            var slide = new SlideTransition();
            slide.Enter(1000);
            Assert.Equal(SlideTransition.Distance, slide.Offset(1000));
            Assert.False(slide.Start(() => throw new InvalidOperationException(), 1001));
            Assert.InRange(slide.Offset(1000 + SlideTransition.InMs / 2), 1f, SlideTransition.Distance - 1f);
            Assert.Equal(0f, slide.Offset(1000 + SlideTransition.InMs));
            Assert.False(slide.IsRunning);
        }

        [Fact]
        public void TheFinalPageSlidesOutAndStaysOffScreen()
        {
            var slide = new SlideTransition();
            Assert.True(slide.Leave(1000));
            Assert.True(slide.IsRunning);
            Assert.False(slide.Leave(1001));
            Assert.False(slide.HasExited);
            Assert.Equal(0f, slide.Offset(1000));
            Assert.InRange(slide.Offset(1000 + SlideTransition.OutMs / 2), -SlideTransition.Distance + 1f, -1f);
            Assert.Equal(-SlideTransition.Distance, slide.Offset(1000 + SlideTransition.OutMs));
            Assert.True(slide.HasExited);
            Assert.False(slide.IsRunning);
            Assert.Equal(-SlideTransition.Distance, slide.Offset(1000 + SlideTransition.OutMs + SlideTransition.InMs));
        }

        [Fact]
        public void TheSlideGoesOutSwapsThenComesBack()
        {
            var slide = new SlideTransition();
            var swaps = 0;
            Assert.True(slide.Start(() => swaps++, 1000));
            Assert.Equal(0f, slide.Offset(1000));
            Assert.True(slide.Offset(1000 + SlideTransition.OutMs / 2) < 0f);
            Assert.Equal(0, swaps);
            Assert.Equal(SlideTransition.Distance, slide.Offset(1000 + SlideTransition.OutMs));
            Assert.Equal(1, swaps);
            var start = 1000 + SlideTransition.OutMs;
            var mid = slide.Offset(start + SlideTransition.InMs / 2);
            Assert.True(mid > 0f && mid < SlideTransition.Distance);
            Assert.True(slide.IsRunning);
            Assert.Equal(0f, slide.Offset(start + SlideTransition.InMs));
            Assert.False(slide.IsRunning);
            Assert.Equal(1, swaps);
        }

        [Fact]
        public void ASecondTurnWaitsForTheFirst()
        {
            var slide = new SlideTransition();
            Assert.True(slide.Start(() => { }, 0));
            Assert.False(slide.Start(() => { }, 10));
        }

        [Fact]
        public void TheSlideSurvivesTheClockWrapping()
        {
            var slide = new SlideTransition();
            var swapped = false;
            slide.Start(() => swapped = true, int.MaxValue - 10);
            slide.Offset(unchecked(int.MaxValue - 10 + SlideTransition.OutMs));
            Assert.True(swapped);
        }

        [Fact]
        public void FinishRunsAPendingSwap()
        {
            var slide = new SlideTransition();
            var swaps = 0;
            slide.Start(() => swaps++, 0);
            slide.Finish();
            Assert.Equal(1, swaps);
            Assert.False(slide.IsRunning);
            Assert.True(slide.Start(() => swaps++, 5));
        }

        [Fact]
        public void TheSlideMovesSmoothly()
        {
            var slide = new SlideTransition();
            slide.Start(() => { }, 0);
            var last = 0f;
            for (var t = 0; t < SlideTransition.OutMs; t += 10)
            {
                var offset = slide.Offset(t);
                Assert.True(offset <= last, $"out at {t}ms went back");
                last = offset;
            }
        }
    }
}
