using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;

namespace LOA.Systems.Artifacts
{
    internal sealed class ArtifactCommissionState
    {
        public const int RequestLimit = 3;
        private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

        public double NextOfferDay { get; set; } = -1;
        public ArtifactExpedition? Active { get; set; }
        public ArtifactInstance? ReturnedArtifact { get; set; }
        public List<ArtifactCommissionRequest> Requests { get; } = new List<ArtifactCommissionRequest>();

        public void ExpireRequests(double now) => Requests.RemoveAll(request => request.ExpiresDay <= now);

        public List<string> SaveRequests() => Requests.Select(request => string.Join("|", request.TemplateId, request.HeroId,
            request.TavernTownId ?? string.Empty, request.Skill.ToString(Culture), request.ExpiresDay.ToString("R", Culture))).ToList();

        public void LoadRequests(IEnumerable<string>? lines)
        {
            Requests.Clear();
            foreach (var line in lines ?? Enumerable.Empty<string>())
            {
                if (Requests.Count == RequestLimit)
                {
                    break;
                }

                var fields = (line ?? string.Empty).Split('|');
                if (fields.Length != 5 || !ContentIds.IsValid(fields[0]) || fields[1].Length == 0
                    || !int.TryParse(fields[3], NumberStyles.Integer, Culture, out var skill) || skill < 0 || skill > 300
                    || !ReadNumber(fields[4], out var expires) || Requests.Any(request => request.HeroId == fields[1]))
                {
                    continue;
                }

                Requests.Add(new ArtifactCommissionRequest(fields[0], fields[1], fields[2].Length == 0 ? null : fields[2], skill, expires));
            }
        }

        public ArtifactResult ResolveReturn(ArtifactService artifacts, ArtifactInstance expected, int? quotedPrice)
        {
            if (!ReferenceEquals(ReturnedArtifact, expected))
            {
                return ArtifactResult.Fail(ArtifactFailure.NotFound);
            }

            var result = quotedPrice.HasValue ? artifacts.SellCommission(expected, quotedPrice.Value) : artifacts.KeepCommission(expected);
            if (result.Ok)
            {
                ReturnedArtifact = null;
            }

            return result;
        }

        public List<string> Save()
        {
            var lines = new List<string> { NextOfferDay.ToString("R", Culture) };
            if (Active is ArtifactExpedition trip)
            {
                lines.Add(string.Join("|", trip.TemplateId, trip.HeroId, trip.Type, ArtifactRarities.Name(trip.Target), trip.Days.ToString(Culture),
                    trip.Elapsed.ToString("R", Culture), trip.LastTick.ToString("R", Culture), trip.Paused ? "1" : "0",
                    trip.Skill.ToString(Culture), string.Join(",", trip.Outcomes),
                    string.Join(",", trip.Dilemmas.Select(d => d.Day.ToString(Culture) + "=" + d.EventId)), trip.TravelerAway ? "1" : "0",
                    trip.ReturnTownId ?? string.Empty));
                if (ReturnedArtifact != null)
                {
                    lines.Add(ArtifactState.SaveArtifact(ReturnedArtifact));
                }
            }

            return lines;
        }

        public bool Load(List<string>? lines)
        {
            Active = null;
            ReturnedArtifact = null;
            NextOfferDay = -1;
            if (lines == null || lines.Count == 0)
            {
                return true;
            }

            if (!ReadNumber(lines[0], out var nextOffer) || lines.Count > 3)
            {
                return false;
            }

            NextOfferDay = nextOffer;
            if (lines.Count == 1)
            {
                return true;
            }

            var fields = lines[1].Split('|');
            if (fields.Length < 11 || fields.Length > 13 || !ContentIds.IsValid(fields[0]) || fields[1].Length == 0 || !ContentIds.IsValid(fields[2])
                || !ArtifactRarities.TryParse(fields[3], out var target) || !int.TryParse(fields[4], out var days) || days < 3 || days > 365
                || !ReadNumber(fields[5], out var elapsed) || elapsed < 0 || elapsed > days
                || !ReadNumber(fields[6], out var lastTick) || (fields[7] != "0" && fields[7] != "1")
                || !int.TryParse(fields[8], out var skill) || skill < 0 || skill > 300
                || (fields.Length >= 12 && fields[11] != "0" && fields[11] != "1"))
            {
                return false;
            }

            var dilemmas = new List<CommissionDilemma>();
            foreach (var item in fields[10].Split(','))
            {
                var parts = item.Split('=');
                if (parts.Length != 2 || !int.TryParse(parts[0], out var day) || day < 1 || day >= days || !ContentIds.IsValid(parts[1])
                    || (dilemmas.Count > 0 && day <= dilemmas[dilemmas.Count - 1].Day))
                {
                    return false;
                }

                dilemmas.Add(new CommissionDilemma(parts[1], day));
            }

            if (dilemmas.Count < 2 || dilemmas.Count > 10)
            {
                return false;
            }

            var trip = new ArtifactExpedition(fields[0], fields[1], fields[2], target, days, skill, dilemmas, lastTick)
            {
                Elapsed = elapsed,
                Paused = fields[7] == "1",
                TravelerAway = fields.Length >= 12 && fields[11] == "1",
                ReturnTownId = fields.Length == 13 && fields[12].Length > 0 ? fields[12] : null,
            };
            foreach (var item in fields[9].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!int.TryParse(item, out var delta) || delta < -2 || delta > 2 || trip.Outcomes.Count >= dilemmas.Count
                    || dilemmas[trip.Outcomes.Count].Day > elapsed)
                {
                    return false;
                }

                trip.Outcomes.Add(delta);
            }

            Active = trip;
            if (lines.Count == 3)
            {
                var preview = new ArtifactState();
                if (trip.TravelerAway || !trip.ReadyToReturn || preview.Load(new[] { lines[2] }) != 0
                    || preview.Artifacts.Count != 1 || preview.Artifacts[0].TypeId != trip.Type || preview.Artifacts[0].Equipped)
                {
                    return false;
                }

                ReturnedArtifact = preview.Artifacts[0];
            }

            return true;
        }

        private static bool ReadNumber(string value, out double result) =>
            double.TryParse(value, NumberStyles.Float, Culture, out result) && !double.IsNaN(result) && !double.IsInfinity(result);
    }

    internal sealed class ArtifactCommissionRequest
    {
        public ArtifactCommissionRequest(string templateId, string heroId, string? tavernTownId, int skill, double expiresDay)
        {
            TemplateId = templateId;
            HeroId = heroId;
            TavernTownId = tavernTownId;
            Skill = skill;
            ExpiresDay = expiresDay;
        }

        public string TemplateId { get; }
        public string HeroId { get; }
        public string? TavernTownId { get; }
        public int Skill { get; }
        public double ExpiresDay { get; }
    }

    internal sealed class ArtifactExpedition
    {
        public ArtifactExpedition(string templateId, string heroId, string type, ArtifactRarity target, int days, int skill,
            IReadOnlyList<CommissionDilemma> dilemmas, double now)
        {
            TemplateId = templateId;
            HeroId = heroId;
            Type = type;
            Target = target;
            Days = days;
            Skill = skill;
            Dilemmas = dilemmas;
            LastTick = now;
        }

        public string TemplateId { get; }
        public string HeroId { get; }
        public string Type { get; }
        public ArtifactRarity Target { get; }
        public int Days { get; }
        public int Skill { get; }
        public IReadOnlyList<CommissionDilemma> Dilemmas { get; }
        public List<int> Outcomes { get; } = new List<int>();
        public double Elapsed { get; set; }
        public double LastTick { get; set; }
        public bool Paused { get; set; }
        public bool TravelerAway { get; set; }
        public string? ReturnTownId { get; set; }
        public bool AwaitingDilemma => Outcomes.Count < Dilemmas.Count && Elapsed >= Dilemmas[Outcomes.Count].Day;
        public bool ReadyToReturn => Outcomes.Count == Dilemmas.Count && Elapsed >= Days;

        public void Tick(double now, bool paused)
        {
            if (!Paused && !paused)
            {
                Elapsed = Math.Min(Days, Elapsed + Math.Max(0, now - LastTick));
            }

            Paused = paused;
            LastTick = now;
        }

        public double Remaining(double now) => Math.Max(0, Days - Elapsed - (Paused ? 0 : Math.Max(0, now - LastTick)));

        public ArtifactRarity RollRarity(IRandom random) => RarityAt(random.Next(100));

        internal ArtifactRarity RarityAt(int roll)
        {
            var prospect = roll + Skill / 20 + 14 * Outcomes.Sum();
            var offset = prospect < 0 ? -2 : prospect < 35 ? -1 : prospect < 95 ? 0 : prospect < 127 ? 1 : 2;
            return (ArtifactRarity)Math.Max((int)ArtifactRarity.Common, Math.Min((int)ArtifactRarity.Illustrious, (int)Target + offset));
        }

        internal static int Quote(ArtifactCommissionTemplate template, int skill) =>
            template.Cost + Math.Min(300, Math.Max(0, skill)) * template.PremiumPerSkill;
    }
}
