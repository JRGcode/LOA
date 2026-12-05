using LOA.Services.Scripting;

namespace LOA.Systems.Decisions
{
    [LoaCondition("companion_search")]
    public sealed class CompanionSearchCondition : ICondition, IDescribedScript
    {
        private readonly string _state;

        public CompanionSearchCondition(ScriptArgs args)
        {
            _state = args.Require("value");
            if (_state != "invite" && _state != "active" && _state != "review")
            {
                args.Error("value must be invite, active or review");
            }
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            var search = context.CompanionSearch;
            var passed = _state switch
            {
                "invite" => search?.CanSearch == true,
                "active" => search?.HasShortlist == true,
                "review" => search?.CanReview == true,
                _ => false,
            };
            return ConditionResult.Of(passed, $"companion search is not available for {_state}");
        }

        public ScriptLine Describe(ScriptContext context) => _state == "review"
            ? new ScriptLine("{=loa_cond_companion_search_review}Return to the interviewing town with an open companion slot while candidates are still there", false)
            : new ScriptLine("{=loa_cond_companion_search_invite}Visit a town with an open companion slot and three available wanderer templates", false);
    }

    [LoaEffect("companion_search")]
    public sealed class CompanionSearchEffect : IEffect, IDescribedScript
    {
        private readonly bool _invite;

        public CompanionSearchEffect(ScriptArgs args)
        {
            var value = args.Require("value");
            _invite = value == "invite";
            if (!_invite && value != "review")
            {
                args.Error("value must be invite or review");
            }
        }

        public EffectResult Apply(ScriptContext context)
        {
            var search = context.CompanionSearch;
            var opened = _invite ? search?.Invite() : search?.Review();
            return opened == true ? EffectResult.Done("opened the companion shortlist") : EffectResult.Skipped("companion search unavailable");
        }

        public ScriptLine Describe(ScriptContext context) => _invite
            ? new ScriptLine("{=loa_fx_companion_search_invite}Three candidates arrive in town. You can hire one through the shortlist.", true)
            : new ScriptLine("{=loa_fx_companion_search_review}Review the remaining candidates and their hiring fees", true);
    }
}
