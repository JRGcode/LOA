using System.Collections.Generic;
using System.Linq;
using LOA.Services.Scripting;

namespace LOA.Services.Content
{
    /// <summary>The kinds of chain objective this version knows (C17).</summary>
    public static class ChainObjectiveTypes
    {
        /// <summary>Fires an event at once (or after days="N"). Done when the player picks an option; branches use the option.</summary>
        public const string Event = "event";

        /// <summary>A line in the hero's conversation menu opens the event. Done when the player picks an option.</summary>
        public const string TalkTo = "talk_to";

        /// <summary>Done when the player enters the settlement. An event="..." fires on arrival.</summary>
        public const string TravelTo = "travel_to";

        /// <summary>Spawns a party for the chain. Done when it is beaten; failed if it expires or reaches its goal.</summary>
        public const string DefeatParty = "defeat_party";

        /// <summary>Done when its conditions hold, checked when the stage starts and every day: hold gold, own an artifact.</summary>
        public const string Condition = "condition";

        /// <summary>Done after days="N".</summary>
        public const string Wait = "wait";

        public static readonly IReadOnlyList<string> All = new[] { Event, TalkTo, TravelTo, DefeatParty, Condition, Wait };
    }

    /// <summary>How a chain can start without a start_chain effect: &lt;Entry type="event_option" event=".." option=".."/&gt;.</summary>
    public static class ChainEntryTypes
    {
        public const string EventOption = "event_option";
        public const string Decision = "decision";
        public const string Start = "start";

        public static readonly IReadOnlyList<string> All = new[] { EventOption, Decision, Start };
    }

    public sealed class ChainEntryTemplate
    {
        public ChainEntryTemplate(string type, string id, string? option, int line)
        {
            Type = type;
            Id = id;
            Option = option;
            Line = line;
        }

        public string Type { get; }

        /// <summary>The event, decision or start id.</summary>
        public string Id { get; }

        /// <summary>For event_option: the option that starts the chain.</summary>
        public string? Option { get; }

        public int Line { get; }
    }

    /// <summary>
    /// A scope saved for the whole chain: a hero picked at the start (&lt;SaveScope name="oathbreaker" pick="random_lord"&gt;)
    /// or a fixed settlement (&lt;SaveScope name="home" settlement="town:tyal"/&gt;).
    /// </summary>
    public sealed class ChainScopeTemplate
    {
        public ChainScopeTemplate(string name, string? pick, string? settlementId, bool optional, ICondition? filter)
        {
            Name = name;
            Pick = pick;
            SettlementId = settlementId;
            Optional = optional;
            Filter = filter;
        }

        public string Name { get; }

        public string? Pick { get; }

        public string? SettlementId { get; }

        public bool Optional { get; }

        public ICondition? Filter { get; }

        public bool IsSettlement => SettlementId != null;
    }

    public sealed class ChainObjectiveTemplate
    {
        public ChainObjectiveTemplate(string type, string? text, string? eventId, string? scope, string? settlementId, string? spawn, int tier, int days, ICondition? condition)
        {
            Type = type;
            Text = text;
            EventId = eventId;
            Scope = scope;
            SettlementId = settlementId;
            Spawn = spawn;
            Tier = tier;
            Days = days;
            Condition = condition;
        }

        public string Type { get; }

        /// <summary>The objective's journal line, e.g. "{=..}Find the witness in {SETTLEMENT}".</summary>
        public string? Text { get; }

        public string? EventId { get; }

        /// <summary>talk_to: the hero scope. travel_to: a settlement scope. defeat_party: a settlement scope to spawn near.</summary>
        public string? Scope { get; }

        /// <summary>travel_to: a fixed settlement such as "town:tyal".</summary>
        public string? SettlementId { get; }

        public string? Spawn { get; }

        public int Tier { get; }

        /// <summary>wait: days to wait. event: days before it fires. defeat_party: the party's lifetime (0 for the template's).</summary>
        public int Days { get; }

        public ICondition? Condition { get; }

        /// <summary>Whether finishing this objective is choosing an event option, which branches can read.</summary>
        public bool PicksOption => Type == ChainObjectiveTypes.Event || Type == ChainObjectiveTypes.TalkTo
            || (Type == ChainObjectiveTypes.TravelTo && EventId != null);
    }

    /// <summary>Where a stage goes next and what happens on the way: &lt;OnSuccess next=".."&gt; effects &lt;/OnSuccess&gt;.</summary>
    public sealed class ChainExitTemplate
    {
        public ChainExitTemplate(string? next, IReadOnlyList<IEffect> effects)
        {
            Next = next;
            Effects = effects;
        }

        /// <summary>The next stage, or null to end the chain here.</summary>
        public string? Next { get; }

        public IReadOnlyList<IEffect> Effects { get; }
    }

    /// <summary>&lt;Branch option="blackmail" [result="success|failure"] next="blackmail_scheme"&gt; effects &lt;/Branch&gt;.</summary>
    public sealed class ChainBranchTemplate
    {
        public ChainBranchTemplate(string option, bool? success, string next, IReadOnlyList<IEffect> effects)
        {
            Option = option;
            Success = success;
            Next = next;
            Effects = effects;
        }

        public string Option { get; }

        /// <summary>Null for either result of the option's check; true or false for just one.</summary>
        public bool? Success { get; }

        public string Next { get; }

        public IReadOnlyList<IEffect> Effects { get; }

        public bool Matches(string option, bool success) => Option == option && (Success == null || Success.Value == success);
    }

    public sealed class ChainStageTemplate
    {
        public ChainStageTemplate(
            string id,
            string? text,
            int days,
            IReadOnlyList<IEffect> onStart,
            IReadOnlyList<ChainObjectiveTemplate> objectives,
            ChainExitTemplate? onSuccess,
            ChainExitTemplate? onExpire,
            ChainExitTemplate? onFail,
            IReadOnlyList<ChainBranchTemplate> branches,
            int line)
        {
            Id = id;
            Text = text;
            Days = days;
            OnStart = onStart;
            Objectives = objectives;
            OnSuccess = onSuccess;
            OnExpire = onExpire;
            OnFail = onFail;
            Branches = branches;
            Line = line;
        }

        public string Id { get; }

        /// <summary>The journal text while the chain is on this stage. On an ending, the outcome the player reads.</summary>
        public string? Text { get; }

        /// <summary>Days before the stage expires, 0 for never.</summary>
        public int Days { get; }

        public IReadOnlyList<IEffect> OnStart { get; }

        public IReadOnlyList<ChainObjectiveTemplate> Objectives { get; }

        public ChainExitTemplate? OnSuccess { get; }

        public ChainExitTemplate? OnExpire { get; }

        public ChainExitTemplate? OnFail { get; }

        public IReadOnlyList<ChainBranchTemplate> Branches { get; }

        public int Line { get; }

        /// <summary>A stage with no objectives is an ending: its OnStart effects are the outcome, and the chain ends.</summary>
        public bool IsEnding => Objectives.Count == 0;

        /// <summary>Every stage id this stage can lead to.</summary>
        public IEnumerable<string> NextStages =>
            Branches.Select(b => b.Next)
                .Concat(new[] { OnSuccess?.Next, OnExpire?.Next, OnFail?.Next }.Where(n => n != null).Select(n => n!));
    }

    /// <summary>A &lt;Chain&gt; (C17): an authored, multi-stage story that ends in a written outcome.</summary>
    public sealed class ChainTemplate : ISettingTagged
    {
        public ChainTemplate(
            string id,
            string journalTitle,
            string? journalText,
            string? setting,
            bool repeatable,
            IReadOnlyList<ChainEntryTemplate> entries,
            IReadOnlyList<ChainScopeTemplate> scopes,
            IReadOnlyList<ChainStageTemplate> stages,
            IReadOnlyList<ScriptReference> references,
            string file)
        {
            Id = id;
            JournalTitle = journalTitle;
            JournalText = journalText;
            Setting = setting;
            Repeatable = repeatable;
            Entries = entries;
            Scopes = scopes;
            Stages = stages;
            References = references;
            File = file;
        }

        public string Id { get; }

        public string JournalTitle { get; }

        public string? JournalText { get; }

        public string? Setting { get; }

        /// <summary>When false (the default) a chain that has ended can't start again.</summary>
        public bool Repeatable { get; }

        public IReadOnlyList<ChainEntryTemplate> Entries { get; }

        public IReadOnlyList<ChainScopeTemplate> Scopes { get; }

        /// <summary>In file order. The first is where the chain starts.</summary>
        public IReadOnlyList<ChainStageTemplate> Stages { get; }

        public IReadOnlyList<ScriptReference> References { get; }

        public string File { get; }

        public ChainStageTemplate? Stage(string id) => Stages.FirstOrDefault(s => s.Id == id);
    }
}
