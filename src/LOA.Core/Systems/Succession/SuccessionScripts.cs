using LOA.Services.Scripting;

namespace LOA.Systems.Succession
{
    /// <summary>
    /// Holds when the Heirs switch is on (batch 6). For a ShowIf, so the heir decision hides when it is off.
    /// &lt;Condition type="heirs_enabled"/&gt;
    /// </summary>
    [LoaCondition("heirs_enabled")]
    public sealed class HeirsEnabledCondition : ICondition, IDescribedScript
    {
        public HeirsEnabledCondition(ScriptArgs args)
        {
        }

        public ConditionResult Evaluate(ScriptContext context) =>
            ConditionResult.Of(context.Succession?.Enabled == true, SuccessionService.Explain(HeirBlock.Off));

        public ScriptLine? Describe(ScriptContext context) => SuccessionService.Line(HeirBlock.Off);
    }

    /// <summary>
    /// Holds when the player could name an heir now: the switch is on and a grown family member or companion lives (batch 6).
    /// &lt;Condition type="has_heir_candidates"/&gt;
    /// </summary>
    [LoaCondition("has_heir_candidates")]
    public sealed class HasHeirCandidatesCondition : ICondition, IDescribedScript
    {
        public HasHeirCandidatesCondition(ScriptArgs args)
        {
        }

        public ConditionResult Evaluate(ScriptContext context)
        {
            var block = context.Succession?.CanName() ?? HeirBlock.NoGame;
            return ConditionResult.Of(block == HeirBlock.None, SuccessionService.Explain(block));
        }

        public ScriptLine? Describe(ScriptContext context) => SuccessionService.Line(context.Succession?.CanName() ?? HeirBlock.NoGame);
    }

    /// <summary>
    /// Opens a picker of the family's grown members and the companions, and names the chosen one heir (batch 6). A
    /// companion swears into the family. Should the player die, the heir joins the party first and inherits the camp.
    /// &lt;Effect type="name_heir"/&gt;
    /// </summary>
    [LoaEffect("name_heir")]
    public sealed class NameHeirEffect : IEffect, IDescribedScript
    {
        public NameHeirEffect(ScriptArgs args)
        {
        }

        public EffectResult Apply(ScriptContext context) =>
            context.Succession?.AskToName() ?? EffectResult.Skipped("heirs are not set up in this context");

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_fx_name_heir}Choose who inherits the company if you fall. A companion you choose swears into your family", true);
    }
}
