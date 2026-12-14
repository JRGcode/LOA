using System.Globalization;
using LOA.Services.Scripting;

namespace LOA.Systems.Events
{
    /// <summary>
    /// Adds crime rating with the faction that governs the town in scope.
    /// &lt;Effect type="add_town_crime" value="15"/&gt;
    /// </summary>
    [LoaEffect("add_town_crime")]
    public sealed class AddTownCrimeEffect : IEffect, IDescribedScript
    {
        private readonly float _value;

        public AddTownCrimeEffect(ScriptArgs args)
        {
            _value = args.RequireFloat("value");
            if ((_value <= 0 || _value > 100) && !args.HasErrors)
            {
                args.Error("value must be above 0 and at most 100");
            }
        }

        public EffectResult Apply(ScriptContext context) =>
            context.SettlementScopes.TryGetValue(ScriptContext.DefaultSettlementScope, out var town)
                && context.AddTownCrime?.Invoke(town, _value) == true
                ? EffectResult.Done($"crime {_value} at {town}")
                : EffectResult.Skipped("there is no faction to take offence");

        public ScriptLine? Describe(ScriptContext context) => new ScriptLine(
            "{=loa_fx_town_crime}Adds {VALUE} crime rating with the faction that governs {TOWN}", false,
            ("VALUE", _value.ToString("0.#", CultureInfo.InvariantCulture)), ("TOWN", "@town:" + ScriptContext.DefaultSettlementScope));
    }

    /// <summary>
    /// Leaves the hideout the player is at to its bandits, failing any contract to clear it.
    /// &lt;Effect type="leave_hideout"/&gt;
    /// </summary>
    [LoaEffect("leave_hideout")]
    public sealed class LeaveHideoutEffect : IEffect, IDescribedScript
    {
        public LeaveHideoutEffect(ScriptArgs args)
        {
        }

        public EffectResult Apply(ScriptContext context) => context.LeaveHideout?.Invoke() == true
            ? EffectResult.Done("left the hideout alone")
            : EffectResult.Skipped("the player is not at a hideout");

        public ScriptLine? Describe(ScriptContext context) =>
            new ScriptLine("{=loa_fx_leave_hideout}You leave; a contract to clear this hideout fails", false);
    }
}
