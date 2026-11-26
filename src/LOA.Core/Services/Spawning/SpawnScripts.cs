using System.Globalization;
using LOA.Services.Content;
using LOA.Services.Scripting;

namespace LOA.Services.Spawning
{
    /// <summary>
    /// Sends out a faction party from a settlement (C08): a spawn template with allegiance="faction", serving the
    /// settlement's owner clan and spawned at its gate. Owned by "patrol:&lt;settlement&gt;", so it leaves when its
    /// lifetime ends.
    /// &lt;Effect type="spawn_patrol" spawn="loa:faction_patrol" [settlement="town"] [days="10"] [tier="1"]/&gt;
    /// </summary>
    [LoaEffect("spawn_patrol")]
    public sealed class SpawnPatrolEffect : IEffect
    {
        public const string OwnerPrefix = "patrol:";

        private readonly string _spawn;
        private readonly string _settlement;
        private readonly float? _days;
        private readonly int _tier;

        public SpawnPatrolEffect(ScriptArgs args)
        {
            _spawn = args.Require("spawn");
            _settlement = args.SettlementScope();
            _days = args.OptionalFloat("days");
            _tier = args.OptionalInt("tier") ?? 1;
            if ((_days is float d && d <= 0 || _tier < 1) && !args.HasErrors)
            {
                args.Error("days must be more than 0 and tier 1 or more");
            }
        }

        public EffectResult Apply(ScriptContext context)
        {
            if (context.Spawner == null)
            {
                return EffectResult.Skipped("the spawner is not set up in this context");
            }

            if (!context.TryGetSettlement(_settlement, out var id, out var reason))
            {
                return EffectResult.Skipped(reason);
            }

            var template = context.Spawner.Template(_spawn);
            if (template == null)
            {
                return EffectResult.Skipped($"there is no spawn template \"{_spawn}\"");
            }

            if (template.Allegiance != SpawnAllegiance.Faction)
            {
                return EffectResult.Skipped($"{_spawn} isn't a faction party (allegiance=\"faction\")");
            }

            var result = context.Spawner.Spawn(new SpawnRequest(_spawn, OwnerPrefix + id)
            {
                Near = context.Spawner.SettlementPosition(id),
                FactionSettlementId = id,
                LifetimeDays = _days,
                Tier = _tier,
            });
            return result.Ok
                ? EffectResult.Done($"sent {_spawn} ({result.Size} men) out of {id} for {(_days ?? template.LifetimeDays).ToString("0.#", CultureInfo.InvariantCulture)} day(s)")
                : EffectResult.Skipped($"couldn't send {_spawn} out of {id}: {result.Error}");
        }
    }
}
