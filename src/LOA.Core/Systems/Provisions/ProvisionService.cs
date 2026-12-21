using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Services.Modifiers;
using LOA.Systems.Bands;

namespace LOA.Systems.Provisions
{
    /// <summary>
    /// Provision rules over the store and the party: capacity, the cost of marching, buying, starving and
    /// converting vanilla food. Holds no state of its own, so LoaServices makes one on demand.
    /// Design: "Troops and rewards", Provisions.
    /// </summary>
    public sealed class ProvisionService
    {
        private readonly ProvisionStore _store;
        private readonly ITroopWorld _troops;
        private readonly ModifierService _modifiers;

        public ProvisionService(ProvisionStore store, ITroopWorld troops, ModifierService modifiers)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _troops = troops ?? throw new ArgumentNullException(nameof(troops));
            _modifiers = modifiers ?? throw new ArgumentNullException(nameof(modifiers));
        }

        public ProvisionStore Store => _store;

        /// <summary>Everyone in the party who eats, heroes included.</summary>
        public int Men => Math.Max(0, _troops.PartyMenCount);

        /// <summary>
        /// What the party eats, in recruits' rations: each regular man by his tier (ProvisionRules.RationsPerMan),
        /// each hero as one. Equal to Men for a company of tier 1 to 3 troops.
        /// </summary>
        public float Rations
        {
            get
            {
                var regulars = 0;
                var rations = 0f;
                foreach (var entry in _troops.PartyTroops())
                {
                    if (entry.Value <= 0)
                    {
                        continue;
                    }

                    var tier = _troops.GetTroop(entry.Key)?.Tier ?? 1;
                    regulars += entry.Value;
                    rations += entry.Value * ProvisionRules.RationsPerMan(tier);
                }

                return rations + Math.Max(0, Men - regulars);
            }
        }

        /// <summary>The rations seasoned troops eat beyond one each, for the tooltip. 0 for a company of recruits.</summary>
        public float ExtraRations => Math.Max(0f, Rations - Men);

        /// <summary>The provisions_capacity modifiers, for the camp header.</summary>
        public StatBreakdown CapacityBreakdown => _modifiers.Calculate(StatKeys.ProvisionsCapacity);

        /// <summary>The provisions_use modifiers, for the camp header.</summary>
        public StatBreakdown UseBreakdown => _modifiers.Calculate(StatKeys.ProvisionsUse);

        /// <summary>The provisions_terrain_cost modifiers: they scale only the extra cost of rough and hard ground.</summary>
        public StatBreakdown TerrainBreakdown => _modifiers.Calculate(StatKeys.ProvisionsTerrainCost);

        /// <summary>How many provisions the party can carry: 57.5 + 3.45 per man, then provisions_capacity.</summary>
        public int Capacity
        {
            get
            {
                var value = CapacityBreakdown.ApplyTo(ProvisionRules.BaseCapacity + (ProvisionRules.CapacityPerMan * Men));
                return float.IsNaN(value) ? (int)ProvisionRules.BaseCapacity : Math.Max(0, (int)Math.Floor(value));
            }
        }

        /// <summary>How many whole provisions fit before the stockpile is full.</summary>
        public int Room => Math.Max(0, (int)Math.Floor(Capacity - _store.Amount));

        /// <summary>A map unit's cost on this ground. Terrain modifiers scale only the part above 1, so roads stay cheap.</summary>
        public float GroundCost(Ground ground)
        {
            var cost = ProvisionRules.GroundCost(ground);
            if (cost <= 1f)
            {
                return cost;
            }

            var extra = TerrainBreakdown.ApplyTo(cost - 1f);
            return 1f + Math.Max(0f, float.IsNaN(extra) ? cost - 1f : extra);
        }

        /// <summary>
        /// What marching this far over this ground costs the party: distance × ground cost × rations × 0.002,
        /// then provisions_use. No cost for no move, or for a jump too long to be a march.
        /// </summary>
        public float TravelCost(float distance, Ground ground, float rations)
        {
            if (float.IsNaN(distance) || distance <= 0f || distance > ProvisionRules.MaxHourlyDistance || !(rations > 0f))
            {
                return 0f;
            }

            return Cost(distance, ground, rations);
        }

        /// <summary>Takes one hour's march from the stockpile. Returns what the march cost, which may be more than was left.</summary>
        public float Charge(float distance, Ground ground)
        {
            var cost = TravelCost(distance, ground, Rations);
            if (cost > 0f)
            {
                _store.Amount -= cost;
            }

            return cost;
        }

        /// <summary>Roughly what a full day's march on open ground costs the party now.</summary>
        public float DailyMarchCost => Cost(ProvisionRules.UnitsPerMarchingDay, Ground.Open, Rations);

        // ---- Town markets ----

        /// <summary>How many whole provisions this town can still sell, from its prosperity and what it has sold.</summary>
        public int TownStockLeft(string townId, float prosperity)
        {
            var stock = ProvisionRules.TownStock(prosperity);
            _store.TownSold.TryGetValue(townId ?? string.Empty, out var sold);
            return Math.Max(0, (int)Math.Floor(stock - sold));
        }

        /// <summary>Records provisions bought from a town, so its stock drops until it restocks.</summary>
        public void SellFromTown(string townId, int count)
        {
            if (string.IsNullOrEmpty(townId) || count <= 0)
            {
                return;
            }

            _store.TownSold.TryGetValue(townId, out var sold);
            _store.TownSold[townId] = sold + count;
        }

        /// <summary>
        /// A day passes: every town restocks a seventh of its full stock. Towns that are full again, or that the
        /// lookup no longer knows (null prosperity), are dropped.
        /// </summary>
        public void RestockTowns(Func<string, float?> prosperityOf)
        {
            foreach (var townId in _store.TownSold.Keys.ToList())
            {
                var prosperity = prosperityOf(townId);
                if (prosperity == null)
                {
                    _store.TownSold.Remove(townId);
                    continue;
                }

                var left = _store.TownSold[townId] - (ProvisionRules.TownStock(prosperity.Value) / ProvisionRules.TownRestockDays);
                if (left <= 0f)
                {
                    _store.TownSold.Remove(townId);
                }
                else
                {
                    _store.TownSold[townId] = left;
                }
            }
        }

        /// <summary>The stockpile in days of marching on open ground, with the fraction, or 0 if nothing is used.</summary>
        public float DaysOfSupply
        {
            get
            {
                var daily = DailyMarchCost;
                return daily <= 0f ? 0f : _store.Amount / daily;
            }
        }

        /// <summary>Roughly how many days of marching on open ground the stockpile lasts, or -1 if nothing is used.</summary>
        public int DaysLeft
        {
            get
            {
                var daily = DailyMarchCost;
                return daily <= 0f ? -1 : (int)Math.Floor(_store.Amount / daily);
            }
        }

        /// <summary>Adds provisions up to capacity. Returns how many were added.</summary>
        public int Add(int amount)
        {
            var added = Math.Min(Math.Max(0, amount), Room);
            _store.Amount += added;
            return added;
        }

        /// <summary>Adds provisions past capacity (rewards, the console). Never takes any away.</summary>
        public void AddOverCapacity(float amount)
        {
            if (amount > 0f)
            {
                _store.Amount += amount;
            }
        }

        /// <summary>Takes whole provisions, all or none. False if there aren't enough.</summary>
        public bool TryTake(int amount)
        {
            if (amount <= 0)
            {
                return true;
            }

            if (_store.Amount < amount)
            {
                return false;
            }

            _store.Amount -= amount;
            return true;
        }

        /// <summary>
        /// One day without provisions: 4% of the regular men die, at least one, picked at random man by man.
        /// Nothing happens while any provisions are left. Returns the dead per troop id.
        /// </summary>
        public IReadOnlyDictionary<string, int> Starve(IRandom random)
        {
            if (random == null)
            {
                throw new ArgumentNullException(nameof(random));
            }

            var dead = new Dictionary<string, int>(StringComparer.Ordinal);
            if (!_store.IsEmpty)
            {
                return dead;
            }

            var troops = _troops.PartyTroops().Where(t => t.Value > 0).ToDictionary(t => t.Key, t => t.Value, StringComparer.Ordinal);
            var regulars = troops.Values.Sum();
            var deaths = ProvisionRules.StarvationDeaths(regulars);
            for (var i = 0; i < deaths && regulars > 0; i++)
            {
                var pick = random.Next(regulars);
                foreach (var troop in troops.OrderBy(t => t.Key, StringComparer.Ordinal))
                {
                    if (pick < troop.Value)
                    {
                        troops[troop.Key] = troop.Value - 1;
                        dead[troop.Key] = (dead.TryGetValue(troop.Key, out var n) ? n : 0) + 1;
                        regulars--;
                        break;
                    }

                    pick -= troop.Value;
                }
            }

            foreach (var troop in dead.Keys.ToList())
            {
                dead[troop] = _troops.RemoveFromParty(troop, dead[troop]);
            }

            return dead;
        }

        /// <summary>
        /// Turns the party's food items into provisions, once per campaign. The caller removes the items.
        /// Returns the provisions added; 0 if this already happened. May go past capacity, so no food is lost.
        /// </summary>
        public int ConvertFood(int foodItems)
        {
            if (_store.Converted)
            {
                return 0;
            }

            _store.Converted = true;
            var added = Math.Max(0, foodItems) * ProvisionRules.ProvisionsPerFoodItem;
            AddOverCapacity(added);
            return added;
        }

        /// <summary>
        /// Turns the stockpile back into food items once provisions stop applying (the clan lands, or the switch
        /// goes off), so the party has food to eat again. Empties the store and clears the pooled flag, so the
        /// food is pooled again if the clan takes to the road. Returns the food items the caller adds; whole
        /// provisions only, a part-provision left over is dropped.
        /// </summary>
        public int ReturnAsFood()
        {
            var items = _store.Whole / ProvisionRules.ProvisionsPerFoodItem;
            _store.Amount = 0f;
            _store.Converted = false;
            return Math.Max(0, items);
        }

        private float Cost(float distance, Ground ground, float rations)
        {
            if (!(rations > 0f))
            {
                return 0f;
            }

            var raw = distance * GroundCost(ground) * rations * ProvisionRules.UsePerManPerUnit;
            var cost = UseBreakdown.ApplyTo(raw);
            return float.IsNaN(cost) ? raw : Math.Max(0f, cost);
        }
    }
}
