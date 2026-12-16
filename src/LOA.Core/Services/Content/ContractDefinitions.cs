using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using LOA.Services.Scripting;
using LOA.Systems.Contracts;

namespace LOA.Services.Content
{
    /// <summary>
    /// Reads a &lt;Contracts&gt; file: the work town notables and lords post for adventurers.
    /// <code>
    /// &lt;Contracts&gt;
    ///   &lt;Contract id="mypack:clear_the_road" type="beat_parties|deliver|escort|missive" [spawn="mypack:road_raiders"] [item="item:grain"]
    ///             [givers="notable lord criminal"] [target="village|town"] [outcome="{=mypack_contract_outcome}What it does for the town"]
    ///             [icon="General\Icons\Food"] [art="MyPack/Art/clear_the_road"] [reportDays="2"]
    ///             title="{=mypack_contract_title}Clear the road to {VILLAGE}"
    ///             description="{=mypack_contract_description}..." [weight="10"] [days="12"]
    ///             [purposes="loa:mercenary loa:freebooter"] [setting="calradia"] [mode="replace|remove"]&gt;
    ///     &lt;Post chance="0.15"&gt; conditions, checked with settlement="town" &lt;/Post&gt;
    ///     &lt;Ambush spawn="mypack:road_ambushers" [chance="0.25"]/&gt;
    ///     &lt;Tier level="1" [renown="0"] gold="600" [prestige="50"] [relation="5"] [failRelation="-5"] parties="2-3" | amount="20" [rewards="loa:contract_small"]/&gt;
    ///     &lt;OnSuccess&gt; effects &lt;/OnSuccess&gt;
    ///     &lt;OnFail&gt; effects &lt;/OnFail&gt;
    ///   &lt;/Contract&gt;
    /// &lt;/Contracts&gt;
    /// </code>
    /// beat_parties needs spawn and each tier's parties; deliver needs item and each tier's amount. escort (C10) needs
    /// spawn, the caravan, and its target is always a nearby town; missive (C10) takes no spawn and its target is
    /// always a lord. Neither takes parties or amount on its tiers. Any type may have an &lt;Ambush&gt;.
    /// clear_hideout targets an infested hideout near the town. war (with goal="capture_lords|win_battles|raid_villages|score")
    /// targets a kingdom at war with the town's faction, given by lords, and its tiers' parties are how many deeds it
    /// needs. transport and escort_person target another town of the town's faction. None of these takes a spawn or
    /// a target, and only war takes parties.
    /// Contracts can't be merged: replace the whole contract. The spawn id is checked when the board offers it,
    /// as spawns may load after contracts.
    /// </summary>
    internal static class ContractDefinitions
    {
        public const string RootElement = "Contracts";
        public const string ContractElement = "Contract";
        public const string TierElement = "Tier";
        public const string PostElement = "Post";
        public const string SuccessElement = "OnSuccess";
        public const string AcceptElement = "OnAccept";
        public const string FailElement = "OnFail";
        public const string AmbushElement = "Ambush";
        public const float DefaultAmbushChance = 0.25f;
        public const int MaxReportDays = 30;
        public const string ItemPrefix = "item:";

        private static readonly HashSet<string> KnownAttributes = new HashSet<string>(StringComparer.Ordinal)
        {
            "id", "mode", "type", "spawn", "title", "description", "weight", "days", "purposes", "setting", "givers", "target", "item", "outcome", "icon",
            "reportDays", "art", "goal", "longRoutes", "cargo", "cargoAmount", "ownKills", "quiet",
        };

        private static readonly HashSet<string> KnownTierAttributes = new HashSet<string>(StringComparer.Ordinal)
        {
            "level", "renown", "renownGain", "gold", "prestige", "relation", "failRelation", "parties", "amount", "rewards", "gearTier", "artifactChance", "famedChance", "masterworkChance",
        };

        public static void Load(XElement root, string file, LoadedPack pack, ContentSet set, ScriptParser parser)
        {
            foreach (var element in root.Elements())
            {
                var line = ScriptParser.LineOf(element);
                var name = element.Name.LocalName;
                if (name != ContractElement)
                {
                    set.AddIssue(new ContentIssue(file, line, $"<{name}> can't go in <{RootElement}>. Use <{ContractElement}>"));
                    continue;
                }

                var issues = new List<ContentIssue>();
                var firstReference = parser.References.Count;
                var template = Read(element, file, line, issues, parser, out var id, out var mode);
                set.AddIssues(issues);
                if (id.Length == 0 || (template == null && mode != ContentMode.Remove) || issues.Any(i => !i.IsWarning))
                {
                    continue;
                }

                if (template != null)
                {
                    var references = parser.References.Skip(firstReference).ToList();
                    foreach (var eventId in new[] { template.PursuitEventId, template.StopEventId }.OfType<string>())
                    {
                        references.Add(new ScriptReference(ScriptReferenceKind.Event, eventId, file, line));
                    }

                    template.References = references;
                }

                if (set.Contracts.Apply(set, pack, id, mode, template, file, line))
                {
                    pack.DefinitionCount++;
                }
            }
        }

        private const string TypeNames = "beat_parties, deliver, escort, missive, clear_hideout, war, transport, escort_person, task, defend_raid, scholar_tour, prison_break, village_rescue, pirate_bounty, party_bounty, win_tournament, win_board_game, take_alley, smith_weapon, trade_profit, scout_army, disguise_contact or house_job";

        private static string TypeName(ContractType type) => type switch
        {
            ContractType.TradeProfit => "trade_profit",
            ContractType.ScoutArmy => "scout_army",
            _ => "deliver",
        };

        /// <summary>The target a type always has, or null if content can choose it.</summary>
        public static ContractTarget? ImpliedTarget(ContractType type)
        {
            switch (type)
            {
                case ContractType.Escort: return ContractTarget.OtherTown;
                case ContractType.Missive: return ContractTarget.Lord;
                case ContractType.Hideout: return ContractTarget.Hideout;
                case ContractType.War: return ContractTarget.Faction;
                case ContractType.DefendRaid: return ContractTarget.Village;
                case ContractType.ScholarTour: return ContractTarget.Town;
                case ContractType.PrisonBreak: return ContractTarget.Castle;
                case ContractType.VillageRescue: return ContractTarget.Village;
                case ContractType.PirateBounty:
                case ContractType.PartyBounty: return ContractTarget.PirateParty;
                case ContractType.Transport:
                case ContractType.Vip:
                    return ContractTarget.FactionTown;
                case ContractType.Tournament: return ContractTarget.TournamentTown;
                case ContractType.BoardGame:
                case ContractType.TakeAlley:
                case ContractType.TradeProfit:
                case ContractType.HouseJob:
                case ContractType.Smith: return ContractTarget.Town;
                case ContractType.ScoutArmy: return ContractTarget.Lord;
                case ContractType.Disguise: return ContractTarget.OtherTown;
                default: return null;
            }
        }

        /// <summary>Reads a type name as content writes it.</summary>
        public static bool TryType(string text, out ContractType type)
        {
            switch (text)
            {
                case "beat_parties":
                case "clear_the_road":
                    type = ContractType.BeatParties;
                    return true;
                case "deliver":
                    type = ContractType.Deliver;
                    return true;
                case "escort":
                    type = ContractType.Escort;
                    return true;
                case "missive":
                    type = ContractType.Missive;
                    return true;
                case "clear_hideout":
                    type = ContractType.Hideout;
                    return true;
                case "war":
                    type = ContractType.War;
                    return true;
                case "transport":
                    type = ContractType.Transport;
                    return true;
                case "escort_person":
                    type = ContractType.Vip;
                    return true;
                case "defend_raid":
                    type = ContractType.DefendRaid;
                    return true;
                case "scholar_tour":
                    type = ContractType.ScholarTour;
                    return true;
                case "prison_break":
                    type = ContractType.PrisonBreak;
                    return true;
                case "village_rescue":
                    type = ContractType.VillageRescue;
                    return true;
                case "pirate_bounty":
                    type = ContractType.PirateBounty;
                    return true;
                case "party_bounty":
                    type = ContractType.PartyBounty;
                    return true;
                case "task":
                    type = ContractType.Task;
                    return true;
                case "win_board_game":
                    type = ContractType.BoardGame;
                    return true;
                case "take_alley":
                    type = ContractType.TakeAlley;
                    return true;
                case "smith_weapon":
                    type = ContractType.Smith;
                    return true;
                case "win_tournament":
                    type = ContractType.Tournament;
                    return true;
                case "trade_profit":
                    type = ContractType.TradeProfit;
                    return true;
                case "scout_army":
                    type = ContractType.ScoutArmy;
                    return true;
                case "disguise_contact":
                    type = ContractType.Disguise;
                    return true;
                case "house_job":
                    type = ContractType.HouseJob;
                    return true;
                default:
                    type = ContractType.BeatParties;
                    return false;
            }
        }

        private static ContractTemplate? Read(XElement element, string file, int line, List<ContentIssue> issues, ScriptParser parser, out string id, out ContentMode mode)
        {
            id = Attr(element, "id") ?? string.Empty;
            mode = ContentMode.Replace;

            if (id.Length == 0)
            {
                issues.Add(new ContentIssue(file, line, "<Contract> needs an id, e.g. id=\"mypack:clear_the_road\""));
                return null;
            }

            if (!ContentIds.IsValid(id))
            {
                issues.Add(new ContentIssue(file, line, $"id \"{id}\" must be namespace:name in lower case with underscores, e.g. \"mypack:clear_the_road\""));
                id = string.Empty;
                return null;
            }

            var where = $"<Contract id=\"{id}\">";
            foreach (var attribute in element.Attributes().Where(a => !a.IsNamespaceDeclaration))
            {
                if (!KnownAttributes.Contains(attribute.Name.LocalName))
                {
                    issues.Add(new ContentIssue(file, line, $"{where}: unknown attribute {attribute.Name.LocalName}"));
                }
            }

            var modeText = Attr(element, "mode");
            switch (modeText)
            {
                case null:
                case "replace":
                    break;
                case "remove":
                    mode = ContentMode.Remove;
                    return null;
                default:
                    issues.Add(new ContentIssue(file, line, $"mode=\"{modeText}\" must be replace or remove"));
                    return null;
            }

            var type = ContractType.BeatParties;
            var typeText = Attr(element, "type");
            if (typeText == null)
            {
                issues.Add(new ContentIssue(file, line, $"{where} needs a type: {TypeNames}"));
            }
            else if (!TryType(typeText, out type))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: type=\"{typeText}\" is not a contract type this version knows. It knows {TypeNames}"));
            }

            var spawn = Attr(element, "spawn");
            var item = Attr(element, "item");
            if (type == ContractType.Deliver)
            {
                if (spawn != null)
                {
                    issues.Add(new ContentIssue(file, line, $"{where}: a deliver contract takes no spawn"));
                }

                if (item == null)
                {
                    issues.Add(new ContentIssue(file, line, $"{where} needs item=\"item:...\", the goods to bring"));
                }
                else if (!item.StartsWith(ItemPrefix, StringComparison.Ordinal) || item.Length == ItemPrefix.Length || !ContractState.IsSaveableId(item))
                {
                    issues.Add(new ContentIssue(file, line, $"{where}: item=\"{item}\" must be a game item id, e.g. \"item:grain\""));
                }
            }
            else if (ContractTemplate.TakesNoSpawn(type))
            {
                if (spawn != null)
                {
                    issues.Add(new ContentIssue(file, line, $"{where}: a {typeText} contract takes no spawn. Use <{AmbushElement}> for parties that try to stop the player"));
                }

                if (item != null)
                {
                    issues.Add(new ContentIssue(file, line, $"{where}: only a deliver contract takes an item"));
                }
            }
            else
            {
                if (item != null)
                {
                    issues.Add(new ContentIssue(file, line, $"{where}: only a deliver contract takes an item"));
                }

                if (spawn == null)
                {
                    issues.Add(new ContentIssue(file, line, $"{where} needs spawn=\"...\", the spawn template its parties come from"));
                }
                else if (!ContentIds.IsValid(spawn))
                {
                    issues.Add(new ContentIssue(file, line, $"{where}: spawn=\"{spawn}\" must be a spawn id, e.g. \"loa:road_raiders\""));
                }
            }

            var givers = ContractGivers.None;
            foreach (var giver in (Attr(element, "givers") ?? (type == ContractType.War ? "lord" : "notable")).Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                switch (giver)
                {
                    case "notable": givers |= ContractGivers.Notable; break;
                    case "lord": givers |= ContractGivers.Lord; break;
                    case "criminal": givers |= ContractGivers.Criminal; break;
                    default:
                        issues.Add(new ContentIssue(file, line, $"{where}: givers holds \"{giver}\". Use notable, lord, criminal or a mix"));
                        break;
                }
            }

            if (givers == ContractGivers.None)
            {
                givers = ContractGivers.Notable;
            }

            var target = type == ContractType.Task ? ContractTarget.Town : ContractTarget.Village;
            var targetText = Attr(element, "target");
            var implied = ImpliedTarget(type);
            if (implied != null)
            {
                // The type sets the target: a nearby town for an escort, a lord for a missive, and so on.
                target = implied.Value;
                if (targetText != null)
                {
                    issues.Add(new ContentIssue(file, line, $"{where}: a {typeText} contract's target is set by its type, so it takes no target"));
                }
            }
            else if (targetText == "town")
            {
                target = ContractTarget.Town;
            }
            else if (targetText == "village")
            {
                target = ContractTarget.Village;
            }
            else if (targetText == "castle" && (type == ContractType.Task || type == ContractType.Deliver))
            {
                target = ContractTarget.Castle;
            }
            else if (targetText != null)
            {
                issues.Add(new ContentIssue(file, line, $"{where}: target=\"{targetText}\" must be village or town (or castle for tasks and deliveries)"));
            }

            var goal = WarGoal.WinBattles;
            var goalText = Attr(element, "goal");
            var cargo = (Attr(element, "cargo") ?? string.Empty).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(item => item.StartsWith("item:", StringComparison.Ordinal) ? item.Substring(5) : item).ToList();
            var cargoAmount = EventDefinitions.Int(element, "cargoAmount", 10, 1, 1000, where, file, line, issues);
            if (cargo.Count > 0 && type != ContractType.Transport)
            {
                issues.Add(new ContentIssue(file, line, $"{where}: only a transport contract takes cargo"));
            }

            if (type == ContractType.War)
            {
                switch (goalText)
                {
                    case "capture_lords": goal = WarGoal.CaptureLords; break;
                    case "win_battles": goal = WarGoal.WinBattles; break;
                    case "raid_villages": goal = WarGoal.RaidVillages; break;
                    case "score": goal = WarGoal.Score; break;
                    case null:
                        issues.Add(new ContentIssue(file, line, $"{where} needs goal=\"capture_lords\", \"win_battles\", \"raid_villages\" or \"score\""));
                        break;
                    default:
                        issues.Add(new ContentIssue(file, line, $"{where}: goal=\"{goalText}\" must be capture_lords, win_battles, raid_villages or score"));
                        break;
                }
            }
            else if (goalText != null)
            {
                issues.Add(new ContentIssue(file, line, $"{where}: only a war contract takes a goal"));
            }

            var reportDays = ReadInt(element, "reportDays", 0, 0, MaxReportDays, where, file, line, issues);
            var longRoutesText = Attr(element, "longRoutes");
            var longRoutes = false;
            if (longRoutesText != null && (!bool.TryParse(longRoutesText, out longRoutes)
                || (type != ContractType.Escort && type != ContractType.Transport && type != ContractType.Vip)))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: longRoutes must be true or false on an escort, transport or escort_person contract"));
            }

            var ownKillsText = Attr(element, "ownKills");
            var ownKills = false;
            if (ownKillsText != null && (!bool.TryParse(ownKillsText, out ownKills) || type != ContractType.BeatParties))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: ownKills must be true or false on a beat_parties contract"));
            }

            var quietText = Attr(element, "quiet");
            var quiet = false;
            if (quietText != null && (!bool.TryParse(quietText, out quiet) || type != ContractType.Hideout))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: quiet must be true or false on a clear_hideout contract"));
            }

            var title = Text(element, "title", where, file, line, issues);
            var description = Text(element, "description", where, file, line, issues);
            var outcome = Attr(element, "outcome") == null ? null : Text(element, "outcome", where, file, line, issues);
            var icon = Attr(element, "icon");
            if (icon != null && !IsSpriteName(icon))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: icon=\"{icon}\" must be a sprite name: letters, digits, _, @, . and \\ only"));
            }

            var art = ContentArt.Read(element, where, file, line, issues);

            var weight = ReadInt(element, "weight", ContractTemplate.DefaultWeight, 1, 1000, where, file, line, issues);
            var days = ReadFloat(element, "days", ContractTemplate.DefaultDays, 1f, 120f, where, file, line, issues);

            var purposes = new List<string>();
            foreach (var purpose in (Attr(element, "purposes") ?? string.Empty).Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (ContentIds.IsValid(purpose))
                {
                    purposes.Add(purpose);
                }
                else
                {
                    issues.Add(new ContentIssue(file, line, $"{where}: purposes holds \"{purpose}\", which is not a purpose id, e.g. \"loa:mercenary\""));
                }
            }

            var tiers = new List<ContractTier>();
            var postChance = ContractTemplate.DefaultPostChance;
            ICondition? postCondition = null;
            IReadOnlyList<IEffect>? onAccept = null;
            IReadOnlyList<IEffect>? onSuccess = null;
            IReadOnlyList<IEffect>? onFail = null;
            IReadOnlyList<IEffect>? onExceptional = null;
            string? stopEvent = null;
            string? pursuitSpawn = null;
            string? pursuitEvent = null;
            string? tourTask = null;
            string? tourProgress = null;
            string? ambushSpawn = null;
            var ambushChance = 0f;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var child in element.Elements())
            {
                var childLine = ScriptParser.LineOf(child);
                var childName = child.Name.LocalName;
                if (childName == "Tour" || childName == "Scene")
                {
                    stopEvent = Attr(child, "event");
                    var expected = childName == "Tour" ? ContractType.ScholarTour
                        : type == ContractType.HouseJob ? ContractType.HouseJob : ContractType.VillageRescue;
                    if (childName == "Tour")
                    {
                        tourTask = Attr(child, "task");
                        tourProgress = Attr(child, "progress");
                    }

                    if (!seen.Add(childName) || type != expected || !ContentIds.IsValid(stopEvent ?? string.Empty)
                        || child.HasElements || child.Attributes().Any(a => a.Name.LocalName != "event"
                            && (childName != "Tour" || (a.Name.LocalName != "task" && a.Name.LocalName != "progress"))))
                    {
                        issues.Add(new ContentIssue(file, childLine, $"{where}: <{childName}> requires one event id for {expected}"));
                    }

                    continue;
                }

                if (childName == "Pursuit")
                {
                    pursuitSpawn = Attr(child, "spawn");
                    pursuitEvent = Attr(child, "event");
                    if (!seen.Add(childName) || type != ContractType.Vip || !ContentIds.IsValid(pursuitSpawn ?? string.Empty)
                        || !ContentIds.IsValid(pursuitEvent ?? string.Empty) || child.HasElements
                        || child.Attributes().Any(a => a.Name.LocalName != "spawn" && a.Name.LocalName != "event"))
                    {
                        issues.Add(new ContentIssue(file, childLine, $"{where}: <Pursuit> requires one escort_person pursuit with spawn and event ids"));
                    }

                    continue;
                }

                if (childName == AmbushElement)
                {
                    if (!seen.Add(childName))
                    {
                        issues.Add(new ContentIssue(file, childLine, $"{where} has <{childName}> twice"));
                        continue;
                    }

                    ReadAmbush(child, spawn, where, file, childLine, issues, out ambushSpawn, out ambushChance);
                    continue;
                }

                if (childName == PostElement || childName == AcceptElement || childName == SuccessElement || childName == FailElement || childName == "OnExceptional")
                {
                    if (!seen.Add(childName))
                    {
                        issues.Add(new ContentIssue(file, childLine, $"{where} has <{childName}> twice"));
                        continue;
                    }

                    if (childName == PostElement)
                    {
                        foreach (var attribute in child.Attributes().Where(a => !a.IsNamespaceDeclaration && a.Name.LocalName != "chance"))
                        {
                            issues.Add(new ContentIssue(file, childLine, $"{where}: <{PostElement}> has an unknown attribute {attribute.Name.LocalName}"));
                        }

                        postChance = ReadFloat(child, "chance", ContractTemplate.DefaultPostChance, 0.001f, 1f, $"{where} <{PostElement}>", file, childLine, issues);
                        postCondition = parser.ParseConditionBlock(child, file, issues);
                    }
                    else if (childName == AcceptElement)
                    {
                        onAccept = parser.ParseEffectBlock(child, file, issues);
                    }
                    else if (childName == SuccessElement)
                    {
                        onSuccess = parser.ParseEffectBlock(child, file, issues);
                    }
                    else if (childName == "OnExceptional")
                    {
                        onExceptional = parser.ParseEffectBlock(child, file, issues);
                    }
                    else
                    {
                        onFail = parser.ParseEffectBlock(child, file, issues);
                    }

                    continue;
                }

                if (childName != TierElement)
                {
                    issues.Add(new ContentIssue(file, childLine, $"<{childName}> can't go in <{ContractElement}>. Use <{TierElement}>, <{PostElement}>, <{AmbushElement}>, <{AcceptElement}>, <{SuccessElement}> or <{FailElement}>"));
                    continue;
                }

                var tier = ReadTier(child, type, goal, where, file, childLine, issues);
                if (tier == null)
                {
                    continue;
                }

                if (tiers.Any(t => t.Level == tier.Level))
                {
                    issues.Add(new ContentIssue(file, childLine, $"{where} has tier {tier.Level} twice"));
                    continue;
                }

                tiers.Add(tier);
            }

            if ((type == ContractType.ScholarTour || type == ContractType.VillageRescue || type == ContractType.HouseJob) && stopEvent == null)
            {
                issues.Add(new ContentIssue(file, line, $"{where} requires its scene event"));
            }

            if (tiers.Count == 0)
            {
                issues.Add(new ContentIssue(file, line, ContractTemplate.UsesAmount(type)
                    ? $"{where} needs at least one <Tier level=\"1\" gold=\"...\" amount=\"...\"/>"
                    : !ContractTemplate.IsSingleJob(type)
                        ? $"{where} needs at least one <Tier level=\"1\" gold=\"...\" parties=\"...\"/>"
                        : $"{where} needs at least one <Tier level=\"1\" gold=\"...\"/>"));
            }

            if (issues.Any(i => !i.IsWarning))
            {
                return null;
            }

            return new ContractTemplate(id, type, title!, description!, spawn ?? string.Empty, weight, days, purposes, tiers, Attr(element, "setting"), file, line)
            {
                Givers = givers,
                Target = target,
                Goal = goal,
                Cargo = cargo,
                CargoAmount = cargoAmount,
                Outcome = outcome,
                Icon = icon,
                Art = art,
                ItemId = item?.Substring(ItemPrefix.Length),
                PostChance = postChance,
                PostCondition = postCondition is AllCondition all && all.Children.Count == 0 ? null : postCondition,
                OnAccept = onAccept ?? Array.Empty<IEffect>(),
                OnSuccess = onSuccess ?? Array.Empty<IEffect>(),
                OnFail = onFail ?? Array.Empty<IEffect>(),
                OnExceptional = onExceptional ?? Array.Empty<IEffect>(),
                StopEventId = stopEvent,
                TourTask = tourTask,
                TourProgress = tourProgress,
                AmbushSpawnId = ambushSpawn,
                PursuitSpawnId = pursuitSpawn,
                PursuitEventId = pursuitEvent,
                AmbushChance = ambushChance,
                ReportDays = reportDays,
                LongRoutes = longRoutes,
                OwnKills = ownKills,
                Quiet = quiet,
            };
        }

        /// <summary>Reads &lt;Ambush spawn="..." [chance="0.25"]/&gt;. Its spawn must differ from the main spawn, so the two can be told apart.</summary>
        private static void ReadAmbush(XElement element, string? mainSpawn, string where, string file, int line, List<ContentIssue> issues, out string? spawn, out float chance)
        {
            var ambushWhere = $"{where} <{AmbushElement}>";
            foreach (var attribute in element.Attributes().Where(a => !a.IsNamespaceDeclaration && a.Name.LocalName != "spawn" && a.Name.LocalName != "chance"))
            {
                issues.Add(new ContentIssue(file, line, $"{ambushWhere} has an unknown attribute {attribute.Name.LocalName}"));
            }

            if (element.HasElements)
            {
                issues.Add(new ContentIssue(file, line, $"{ambushWhere} takes no children"));
            }

            chance = ReadFloat(element, "chance", DefaultAmbushChance, 0.001f, 1f, ambushWhere, file, line, issues);
            spawn = Attr(element, "spawn");
            if (spawn == null)
            {
                issues.Add(new ContentIssue(file, line, $"{ambushWhere} needs spawn=\"...\", the spawn template of the ambushers"));
            }
            else if (!ContentIds.IsValid(spawn))
            {
                issues.Add(new ContentIssue(file, line, $"{ambushWhere}: spawn=\"{spawn}\" must be a spawn id, e.g. \"loa:road_ambushers\""));
                spawn = null;
            }
            else if (spawn == mainSpawn)
            {
                issues.Add(new ContentIssue(file, line, $"{ambushWhere}: spawn=\"{spawn}\" is the contract's own spawn. Ambushers need a spawn of their own"));
                spawn = null;
            }
        }

        /// <summary>A Gauntlet sprite name, such as General\Icons\Food: no spaces, quotes or slashes the other way.</summary>
        internal static bool IsSpriteName(string name) =>
            name.Length > 0 && name.Length <= 200 && name.All(c => char.IsLetterOrDigit(c) || c == '_' || c == '@' || c == '.' || c == '\\' || c == '-');

        // A score contract's parties is war score, not parties, so it may ask for more (batch 2 note 12).
        private static int MaxPartiesFor(ContractType type, WarGoal goal) =>
            type == ContractType.War && goal == WarGoal.Score ? ContractTemplate.MaxScore : ContractTemplate.MaxParties;

        private static ContractTier? ReadTier(XElement element, ContractType type, WarGoal goal, string where, string file, int line, List<ContentIssue> issues)
        {
            var count = issues.Count;
            foreach (var attribute in element.Attributes().Where(a => !a.IsNamespaceDeclaration))
            {
                if (!KnownTierAttributes.Contains(attribute.Name.LocalName))
                {
                    issues.Add(new ContentIssue(file, line, $"{where}: <Tier> has an unknown attribute {attribute.Name.LocalName}"));
                }
            }

            var tierWhere = $"{where} <Tier>";
            if (Attr(element, "level") == null)
            {
                issues.Add(new ContentIssue(file, line, $"{tierWhere} needs level=\"1\" to \"{ContractTemplate.MaxTierLevel}\""));
            }

            if (Attr(element, "gold") == null)
            {
                issues.Add(new ContentIssue(file, line, $"{tierWhere} needs gold=\"...\""));
            }

            var level = ReadInt(element, "level", 1, 1, ContractTemplate.MaxTierLevel, tierWhere, file, line, issues);
            var renown = ReadInt(element, "renown", 0, 0, 100000, tierWhere, file, line, issues);
            var renownGain = ReadInt(element, "renownGain", ContractTier.DefaultRenownGain(level), 0, 1000, tierWhere, file, line, issues);
            var gold = ReadInt(element, "gold", 0, 0, 1000000, tierWhere, file, line, issues);
            var prestige = ReadInt(element, "prestige", 0, 0, 10000, tierWhere, file, line, issues);
            var relation = ReadInt(element, "relation", 0, 0, 100, tierWhere, file, line, issues);
            var failRelation = ReadInt(element, "failRelation", 0, -100, 0, tierWhere, file, line, issues);

            var minParties = 0;
            var maxParties = 0;
            var amount = 0;
            var partiesText = Attr(element, "parties");
            if (ContractTemplate.UsesAmount(type))
            {
                if (partiesText != null)
                {
                    issues.Add(new ContentIssue(file, line, $"{tierWhere}: a {TypeName(type)} contract takes amount, not parties"));
                }

                if (Attr(element, "amount") == null)
                {
                    issues.Add(new ContentIssue(file, line, type == ContractType.TradeProfit ? $"{tierWhere} needs amount=\"...\", the denars of trading profit to make"
                        : type == ContractType.ScoutArmy ? $"{tierWhere} needs amount=\"...\", the hours to keep the army in sight"
                        : $"{tierWhere} needs amount=\"...\", how many of the item to bring"));
                }

                amount = ReadInt(element, "amount", 1, 1, type == ContractType.TradeProfit ? 1000000 : 10000, tierWhere, file, line, issues);
            }
            else if (Attr(element, "amount") != null)
            {
                issues.Add(new ContentIssue(file, line, $"{tierWhere}: only deliver, trade_profit and scout_army contracts take an amount"));
            }
            else if (ContractTemplate.IsSingleJob(type))
            {
                if (partiesText != null)
                {
                    issues.Add(new ContentIssue(file, line, $"{tierWhere}: only beat_parties and war contracts take parties"));
                }

                minParties = maxParties = 1;
            }
            else if (partiesText == null)
            {
                issues.Add(new ContentIssue(file, line, $"{tierWhere} needs parties=\"2\" or parties=\"2-3\""));
            }
            else if (!TryRange(partiesText, out minParties, out maxParties) || minParties < 1 || maxParties > MaxPartiesFor(type, goal) || minParties > maxParties)
            {
                issues.Add(new ContentIssue(file, line, $"{tierWhere}: parties=\"{partiesText}\" must be a number or a range like 2-3, from 1 to {MaxPartiesFor(type, goal)}"));
            }

            var rewards = Attr(element, "rewards");
            if (rewards != null && !ContentIds.IsValid(rewards))
            {
                issues.Add(new ContentIssue(file, line, $"{tierWhere}: rewards=\"{rewards}\" must be a reward table id, e.g. \"loa:contract_small\""));
            }

            var gearTier = ReadInt(element, "gearTier", 0, 0, LOA.Systems.Rewards.GearSlots.MaxTier, where, file, line, issues);
            var artifactChance = ReadFloat(element, "artifactChance", 0f, 0f, 1f, where, file, line, issues);
            var famedChance = ReadFloat(element, "famedChance", 0f, 0f, 1f, where, file, line, issues);
            var masterworkChance = ReadFloat(element, "masterworkChance", 0f, 0f, 1f, where, file, line, issues);
            if (famedChance + masterworkChance > 1f)
            {
                issues.Add(new ContentIssue(file, line, $"{where}: famedChance and masterworkChance must sum to at most 1"));
            }

            return issues.Count > count && issues.Skip(count).Any(i => !i.IsWarning)
                ? null
                : new ContractTier(level, renown, gold, prestige, relation, failRelation, minParties, maxParties, amount)
                {
                    RewardTableId = rewards, GearTier = gearTier, RenownGain = renownGain, ArtifactChance = artifactChance, FamedChance = famedChance, MasterworkChance = masterworkChance,
                };
        }

        private static bool TryRange(string text, out int min, out int max)
        {
            var dash = text.IndexOf('-');
            if (dash < 0)
            {
                var ok = int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out min);
                max = min;
                return ok;
            }

            max = 0;
            return int.TryParse(text.Substring(0, dash), NumberStyles.Integer, CultureInfo.InvariantCulture, out min)
                && int.TryParse(text.Substring(dash + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out max);
        }

        private static string? Text(XElement element, string name, string where, string file, int line, List<ContentIssue> issues)
        {
            var text = Attr(element, name);
            if (text == null)
            {
                issues.Add(new ContentIssue(file, line, $"{where} needs {name}=\"...\""));
                return null;
            }

            if (!text.StartsWith("{=", StringComparison.Ordinal))
            {
                issues.Add(new ContentIssue(file, line, $"{where}: {name} should have a text id so it can be translated, e.g. {name}=\"{{=mypack_contract_{name}}}{text}\"", isWarning: true));
            }

            return text;
        }

        private static int ReadInt(XElement element, string name, int fallback, int min, int max, string where, string file, int line, List<ContentIssue> issues)
        {
            var text = Attr(element, name);
            if (text == null)
            {
                return fallback;
            }

            if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) || value < min || value > max)
            {
                issues.Add(new ContentIssue(file, line, $"{where}: {name}=\"{text}\" must be a whole number from {min} to {max}"));
                return fallback;
            }

            return value;
        }

        private static float ReadFloat(XElement element, string name, float fallback, float min, float max, string where, string file, int line, List<ContentIssue> issues)
        {
            var text = Attr(element, name);
            if (text == null)
            {
                return fallback;
            }

            if (!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) || value < min || value > max)
            {
                issues.Add(new ContentIssue(file, line, $"{where}: {name}=\"{text}\" must be a number from {min.ToString(CultureInfo.InvariantCulture)} to {max.ToString(CultureInfo.InvariantCulture)}"));
                return fallback;
            }

            return value;
        }

        private static string? Attr(XElement element, string name)
        {
            var value = ((string?)element.Attribute(name))?.Trim();
            return string.IsNullOrEmpty(value) ? null : value;
        }
    }
}
