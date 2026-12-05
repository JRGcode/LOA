using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace LOA.Services.Content
{
    public sealed class ArtifactCommissionTemplate
    {
        internal ArtifactCommissionTemplate(string id, string type, ArtifactRarity target, string destination, string skill,
            int cost, int premiumPerSkill, int days, IReadOnlyList<CommissionDilemma> dilemmas)
        {
            Id = id;
            Type = type;
            Target = target;
            Destination = destination;
            Skill = skill;
            Cost = cost;
            PremiumPerSkill = premiumPerSkill;
            Days = days;
            Dilemmas = dilemmas;
        }

        public string Id { get; }
        public string Type { get; }
        public ArtifactRarity Target { get; }
        public string Destination { get; }
        public string Skill { get; }
        public int Cost { get; }
        public int PremiumPerSkill { get; }
        public int Days { get; }
        public IReadOnlyList<CommissionDilemma> Dilemmas { get; }
    }

    public readonly struct CommissionDilemma
    {
        internal CommissionDilemma(string eventId, int day)
        {
            EventId = eventId;
            Day = day;
        }

        public string EventId { get; }
        public int Day { get; }
    }

    internal static class ArtifactCommissionDefinitions
    {
        public const string ElementName = "ArtifactCommission";

        private static readonly HashSet<string> Attributes = new HashSet<string>(StringComparer.Ordinal)
        {
            "id", "mode", "type", "target", "destination", "skill", "cost", "premiumPerSkill", "days",
        };

        internal static void Load(XElement element, string file, int line, LoadedPack pack, ContentSet set)
        {
            var issues = new List<ContentIssue>();
            if (!ArtifactDefinitions.ReadHeader(element, ElementName, Attributes, file, line, issues, out var id, out var mode, canMerge: false)
                || mode == ContentMode.Remove)
            {
                ArtifactDefinitions.Apply<ArtifactCommissionTemplate>(set, set.ArtifactCommissions, pack, id, mode, null, file, line, issues);
                return;
            }

            var type = (string?)element.Attribute("type") ?? string.Empty;
            var destination = (string?)element.Attribute("destination") ?? string.Empty;
            var skill = (string?)element.Attribute("skill") ?? string.Empty;
            var valid = ContentIds.IsValid(type) && !string.IsNullOrWhiteSpace(destination) && !string.IsNullOrWhiteSpace(skill);
            valid &= ArtifactRarities.TryParse((string?)element.Attribute("target"), out var target);
            valid &= ReadInteger(element, "cost", 1, 10000000, out var cost);
            valid &= ReadInteger(element, "premiumPerSkill", 0, 10000, out var premium);
            valid &= ReadInteger(element, "days", 3, 365, out var days);

            var dilemmas = new List<CommissionDilemma>();
            foreach (var child in element.Elements())
            {
                var eventId = (string?)child.Attribute("event") ?? string.Empty;
                if (child.Name.LocalName != "Dilemma" || !ContentIds.IsValid(eventId)
                    || !ReadInteger(child, "day", 1, days - 1, out var day)
                    || (dilemmas.Count > 0 && day <= dilemmas[dilemmas.Count - 1].Day))
                {
                    valid = false;
                    break;
                }

                dilemmas.Add(new CommissionDilemma(eventId, day));
            }

            if (!valid || dilemmas.Count < 2 || dilemmas.Count > 10)
            {
                issues.Add(new ContentIssue(file, line, $"Commission '{id}' needs a type, target, destination, skill, valid prices and duration, and 2–10 dilemmas in day order before the return"));
            }

            var template = new ArtifactCommissionTemplate(id, type, target, destination, skill, cost, premium, days, dilemmas);
            ArtifactDefinitions.Apply(set, set.ArtifactCommissions, pack, id, mode, template, file, line, issues);
        }

        internal static void ValidateReferences(ContentSet set)
        {
            foreach (var entry in set.ArtifactCommissions.Entries.ToList())
            {
                var commission = entry.Value;
                if (set.ArtifactTypes.Find(commission.Type)?.Rolls.Count > 0 && commission.Dilemmas.All(d =>
                    set.Events.Find(d.EventId) is EventTemplate e && e.Trigger == EventTriggers.Followup
                    && e.Options.Any(o => o.ShowIf == null && o.ValidIf == null)))
                {
                    continue;
                }

                set.ArtifactCommissions.Remove(entry.Id);
                set.AddIssue(new ContentIssue(entry.File, entry.Line, $"Commission '{entry.Id}' needs a rollable artifact type and follow-up events with a freely available option"));
            }
        }

        private static bool ReadInteger(XElement element, string name, int min, int max, out int value) =>
            int.TryParse((string?)element.Attribute(name), out value) && value >= min && value <= max;
    }
}
