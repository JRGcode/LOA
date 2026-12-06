using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;

namespace LOA.Systems.NpcAdventurers
{
    /// <summary>What a company decided to do on its planning day.</summary>
    public enum NpcDecisionKind
    {
        /// <summary>Stay put until the next planning day.</summary>
        Rest,

        /// <summary>Ride to a town to do one of the goal's jobs there (never the player's contract board).</summary>
        Job,

        /// <summary>Ride to a town for no job in particular.</summary>
        Travel,
    }

    /// <summary>A planning day's choice. JobId is set for Job, TownId for Job and Travel.</summary>
    public readonly struct NpcDecision
    {
        public NpcDecision(NpcDecisionKind kind, string? townId = null, string? jobId = null)
        {
            Kind = kind;
            TownId = townId;
            JobId = jobId;
        }

        public NpcDecisionKind Kind { get; }

        public string? TownId { get; }

        public string? JobId { get; }

        public static NpcDecision Rest => new NpcDecision(NpcDecisionKind.Rest);
    }

    /// <summary>A band a company could buy, priced for it.</summary>
    public readonly struct NpcBandChoice
    {
        public NpcBandChoice(string bandId, string troopId, int size, int cost)
        {
            BandId = bandId;
            TroopId = troopId;
            Size = size;
            Cost = cost;
        }

        public string BandId { get; }

        public string TroopId { get; }

        public int Size { get; }

        public int Cost { get; }
    }

    /// <summary>A band a new company could start with: its id, its troop's tier and its size.</summary>
    public readonly struct NpcStarterBand
    {
        public NpcStarterBand(string bandId, int tier, int size)
        {
            BandId = bandId;
            Tier = tier;
            Size = size;
        }

        public string BandId { get; }

        public int Tier { get; }

        public int Size { get; }
    }

    /// <summary>
    /// The daily planner's rules (C25), pure logic over a seeded <see cref="IRandom"/> so tests can check the choices.
    /// Since the notes batch after C25, companies never take the player's contracts: a working company picks one of its
    /// goal's jobs it is strong enough for, by weight, in a town near it or farther off; a wanderer mostly rides from
    /// town to town and now and then takes a job. Bands are bought with spare gold, keeping a reserve.
    /// </summary>
    public static class NpcAdventurerPlanner
    {
        /// <summary>A company takes on a job whose enemy has at most this many times its men.</summary>
        public const float StrengthMargin = 1.2f;

        /// <summary>Gold a company keeps after buying a band.</summary>
        public const int GoldReserve = 500;

        /// <summary>A company stops buying bands at this many men.</summary>
        public const int MaxMen = 80;

        /// <summary>The most bands a company holds. Above the player's base capacity, so companies can stand up to bandits.</summary>
        public const int MaxBands = 5;

        /// <summary>The fewest bands a generated company starts with.</summary>
        public const int MinStartBands = 2;

        /// <summary>The most bands a generated company starts with.</summary>
        public const int MaxStartBands = 4;

        /// <summary>Weights for a starting band's troop tier, by tier (index 0 unused): mostly tiers 2 to 4.</summary>
        private static readonly int[] StartTierWeights = { 0, 10, 30, 30, 20, 10 };


        /// <summary>How many of the nearest towns a company may ride to with no job.</summary>
        public const int NearTowns = 6;

        /// <summary>How many towns past the near ones a "far" job may send a company to.</summary>
        public const int FarTowns = 10;

        /// <summary>The chance a wanderer rests instead of moving on.</summary>
        public const float WanderRestChance = 0.25f;

        /// <summary>The chance a wanderer that moves on takes a job on the way.</summary>
        public const float WanderJobChance = 0.3f;

        /// <summary>How many towns, nearest first, the service passes to <see cref="Choose"/>.</summary>
        public const int TownsToConsider = NearTowns + FarTowns + 1;

        /// <summary>
        /// The planning day's choice for a company with this goal behaviour. <paramref name="towns"/> are the towns
        /// nearest the company, nearest first; <paramref name="jobs"/> are its goal's jobs.
        /// </summary>
        public static NpcDecision Choose(AdventurerBehaviour behaviour, int men, string? currentTownId, IReadOnlyList<AdventurerJobTemplate> jobs,
            IReadOnlyList<string> towns, IRandom random)
        {
            if (random == null)
            {
                throw new ArgumentNullException(nameof(random));
            }

            var all = towns ?? Array.Empty<string>();
            if (behaviour == AdventurerBehaviour.Contracts)
            {
                var job = JobDecision(men, jobs, all, random);
                if (job != null)
                {
                    return job.Value;
                }
            }
            else
            {
                if (random.NextFloat() < WanderRestChance)
                {
                    return NpcDecision.Rest;
                }

                if (random.NextFloat() < WanderJobChance)
                {
                    var job = JobDecision(men, jobs, all, random);
                    if (job != null)
                    {
                        return job.Value;
                    }
                }
            }

            var near = all.Where(t => t != currentTownId).Take(NearTowns).ToList();
            return near.Count == 0 ? NpcDecision.Rest : new NpcDecision(NpcDecisionKind.Travel, near[random.Next(near.Count)]);
        }

        /// <summary>A job and a town for it, or null when the company is strong enough for none or there is no town.</summary>
        private static NpcDecision? JobDecision(int men, IReadOnlyList<AdventurerJobTemplate> jobs, IReadOnlyList<string> towns, IRandom random)
        {
            var job = ChooseJob(men, jobs, random);
            var town = job == null ? null : JobTown(job.Distance, towns, random);
            return job == null || town == null ? (NpcDecision?)null : new NpcDecision(NpcDecisionKind.Job, town, job.Id);
        }

        /// <summary>One of the jobs the company is strong enough for, by weight, or null if there is none.</summary>
        public static AdventurerJobTemplate? ChooseJob(int men, IReadOnlyList<AdventurerJobTemplate> jobs, IRandom random)
        {
            var usable = (jobs ?? Array.Empty<AdventurerJobTemplate>())
                .Where(j => j.Weight > 0 && StrongEnough(men, j.Danger))
                .OrderBy(j => j.Id, StringComparer.Ordinal)
                .ToList();
            var total = usable.Sum(j => j.Weight);
            if (total <= 0)
            {
                return null;
            }

            var roll = random.Next(total);
            foreach (var job in usable)
            {
                roll -= job.Weight;
                if (roll < 0)
                {
                    return job;
                }
            }

            return usable[usable.Count - 1];
        }

        /// <summary>
        /// The town for a job: one of the <see cref="NearTowns"/> nearest for a near job (the one it is in included),
        /// one of the next <see cref="FarTowns"/> for a far job (the near ones if there are no others), or null.
        /// </summary>
        public static string? JobTown(AdventurerJobDistance distance, IReadOnlyList<string> towns, IRandom random)
        {
            var all = towns ?? Array.Empty<string>();
            var choices = distance == AdventurerJobDistance.Far ? all.Skip(NearTowns).Take(FarTowns).ToList() : new List<string>();
            if (choices.Count == 0)
            {
                choices = all.Take(NearTowns).ToList();
            }

            return choices.Count == 0 ? null : choices[random.Next(choices.Count)];
        }

        /// <summary>A job's pay for one company: 75% to 125% of its gold.</summary>
        public static int JobGold(int gold, IRandom random) => (int)Math.Round(Math.Max(0, gold) * (0.75f + 0.5f * random.NextFloat()));

        /// <summary>True if a company with this many men takes on an enemy this size.</summary>
        public static bool StrongEnough(int men, int enemyMen) => enemyMen <= men * StrengthMargin;

        /// <summary>
        /// The band a company buys with spare gold: a random one of those it can afford while keeping
        /// <see cref="GoldReserve"/>, or null when it can't afford one or already has <see cref="MaxMen"/>.
        /// </summary>
        public static NpcBandChoice? ChooseBand(int men, int gold, IReadOnlyList<NpcBandChoice> bands, IRandom random)
        {
            if (men >= MaxMen)
            {
                return null;
            }

            var affordable = (bands ?? Array.Empty<NpcBandChoice>()).Where(b => b.Cost >= 0 && b.Cost <= gold - GoldReserve).ToList();
            return affordable.Count == 0 ? (NpcBandChoice?)null : affordable[random.Next(affordable.Count)];
        }

        /// <summary>A troop tier for one starting band, from 1 to 5, mostly 2 to 4.</summary>
        public static int RollStartTier(IRandom random)
        {
            if (random == null)
            {
                throw new ArgumentNullException(nameof(random));
            }

            var roll = random.Next(StartTierWeights.Sum());
            for (var tier = 1; tier < StartTierWeights.Length; tier++)
            {
                roll -= StartTierWeights[tier];
                if (roll < 0)
                {
                    return tier;
                }
            }

            return StartTierWeights.Length - 1;
        }

        /// <summary>
        /// The bands a generated company starts with: <see cref="MinStartBands"/> to <see cref="MaxStartBands"/> of them,
        /// each at a rolled tier (or the nearest tier on offer), stopping before the company passes <see cref="MaxMen"/>.
        /// The same band may come up twice. Empty if nothing is on offer.
        /// </summary>
        public static IReadOnlyList<string> ChooseStartingBands(IReadOnlyList<NpcStarterBand> available, IRandom random)
        {
            if (random == null)
            {
                throw new ArgumentNullException(nameof(random));
            }

            var chosen = new List<string>();
            var pool = (available ?? Array.Empty<NpcStarterBand>()).Where(b => b.Size > 0)
                .OrderBy(b => b.BandId, StringComparer.Ordinal).ToList();
            if (pool.Count == 0)
            {
                return chosen;
            }

            var count = MinStartBands + random.Next(MaxStartBands - MinStartBands + 1);
            var men = 0;
            for (var i = 0; i < count; i++)
            {
                var tier = RollStartTier(random);
                var gap = pool.Min(b => Math.Abs(b.Tier - tier));
                var options = pool.Where(b => Math.Abs(b.Tier - tier) == gap).ToList();
                var pick = options[random.Next(options.Count)];
                if (men + pick.Size > MaxMen)
                {
                    break;
                }

                men += pick.Size;
                chosen.Add(pick.BandId);
            }

            return chosen;
        }

        /// <summary>The chance a company carries out a job against an enemy this size: 0.9 with no enemy, else 0.1 to 0.95.</summary>
        public static float SuccessChance(int men, int enemyMen)
        {
            if (enemyMen <= 0)
            {
                return 0.9f;
            }

            var ratio = men / (float)enemyMen;
            return Math.Max(0.1f, Math.Min(0.95f, 0.25f + 0.45f * ratio));
        }

        /// <summary>Days a contract keeps a company busy: 2 plus its tier, plus up to 2 more.</summary>
        public static int WorkDays(int tier, IRandom random) => 2 + Math.Max(1, tier) + random.Next(3);

        /// <summary>Days until a company plans again: 2 to 4, so companies don't all plan on the same day.</summary>
        public static int PlanGap(IRandom random) => 2 + random.Next(3);

        /// <summary>What the player pays to hire a company: 200 plus 25 a man, a quarter more per point of rivalry, to the nearest 50.</summary>
        public static int HireCost(int men, int rivalry)
        {
            var cost = (200 + 25 * Math.Max(0, men)) * (1f + 0.25f * Math.Max(0, rivalry));
            return (int)Math.Round(cost / 50f) * 50;
        }

        /// <summary>Picks a goal for a generated company by weight, or null if no goal has weight.</summary>
        public static AdventurerGoalTemplate? ChooseGoal(IReadOnlyList<AdventurerGoalTemplate> goals, IRandom random)
        {
            var weighted = (goals ?? Array.Empty<AdventurerGoalTemplate>()).Where(g => g.Weight > 0).OrderBy(g => g.Id, StringComparer.Ordinal).ToList();
            var total = weighted.Sum(g => g.Weight);
            if (total <= 0)
            {
                return null;
            }

            var roll = random.Next(total);
            foreach (var goal in weighted)
            {
                roll -= goal.Weight;
                if (roll < 0)
                {
                    return goal;
                }
            }

            return weighted[weighted.Count - 1];
        }
    }
}
