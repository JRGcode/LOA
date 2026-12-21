using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Incidents;
using LOA.Services.Scripting;
using LOA.Systems.Events;
using LOA.UI.Camp;
using LOA.UI.Events;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Incidents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Localization;

namespace LOA.Adapters
{
    /// <summary>
    /// Shows the game's own map incidents (the popups with a title, text and options when you leave a town, finish a
    /// battle, or sail) in LOA's event window instead of the game's. The incident is the game's: its title, text,
    /// options, hints and effects are read from the Incident object at run time, and a chosen option runs through
    /// Incident.InvokeOption, so cooldowns, conditions and consequences are the game's. Only the window is LOA's.
    /// Checked against refs/1.5.7: Incidents/Incident.cs (Title, Description, NumOfOptions, GetOptionText,
    /// GetOptionHint, InvokeOption), IncidentHint.cs, GameState/MapState.cs (StartIncident), Campaign.cs (checks
    /// CanIncidentBeInvoked before StartIncident), and SandBox.ViewModelCollection MapIncidentVM.ExecuteConfirm, which
    /// does the same InvokeOption and shows each result text.
    /// </summary>
    internal static class CampaignIncidents
    {
        private const string SystemName = "Events";
        private const string SceneArt = "LOA/LoaArt/event/scene/";

        private static readonly Dictionary<string, string> ArtByType = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["TroopSettlementRelation"] = "tavern",
            ["FoodConsumption"] = "stores",
            ["PlightOfCivilians"] = "village",
            ["PartyCampLife"] = "camp_day",
            ["AnimalIllness"] = "horse_lines",
            ["Illness"] = "sickroom",
            ["HuntingForaging"] = "woodland_hunt",
            ["PostBattle"] = "battlefield_after",
            ["HardTravel"] = "road_danger",
            ["Profit"] = "market",
            ["DreamsSongsAndSigns"] = "campfire_night",
            ["FiefManagement"] = "lords_hall",
            ["Siege"] = "walls_and_gate",
            ["Workshop"] = "workbench",
            ["HarborWaterfront"] = "at_sea",
            ["LifeAtSea"] = "at_sea",
            ["NauticalHazard"] = "at_sea",
            ["River"] = "river_ford",
        };

        private static bool _loggedFailure;

        /// <summary>True if LOA's window took the incident, so the game's popup must not open.</summary>
        public static bool TryShow(Incident incident)
        {
            if (incident == null || !LoaServices.IsReady || !LoaServices.Settings.VanillaIncidentsInLoa)
            {
                return false;
            }

            try
            {
                var choices = new List<(string Id, string Text, string? Hint, bool Enabled)>();
                var views = new List<EventOptionView>();
                var options = new List<EventOptionTemplate>();
                for (var i = 0; i < incident.NumOfOptions; i++)
                {
                    var option = new EventOptionTemplate(i.ToString(), incident.GetOptionText(i).ToString(), null, null, null,
                        null, null, null, Array.Empty<TraitTag>(), 0, Array.Empty<IEffect>(), Array.Empty<IEffect>());
                    options.Add(option);
#if GAME_1_4
                    // 1.4.x gives an option's hint as a flat list of lines, not the 1.5 tree.
                    var effects = (incident.GetOptionHint(i) ?? new List<TextObject>()).Where(t => t != null)
                        .Select(t => new ScriptLine(Escape(t.ToString()), true)).ToList();
#else
                    var effects = IncidentHintLines.Flatten(ToNode(incident.GetOptionHint(i)))
                        .Select(line => new ScriptLine(Escape(line), true)).ToList();
#endif
                    views.Add(new EventOptionView(option, true, Array.Empty<ScriptLine>(), effects, null));
                }

                var art = SceneArt + (ArtByType.TryGetValue(IncidentTypeName(incident), out var scene) ? scene
                    : MobileParty.MainParty?.IsCurrentlyAtSea == true ? "at_sea" : "road");
                var context = LoaServices.NewScriptContext("loa:incident_" + incident.StringId);
                var template = new EventTemplate(context.SourceId, null, EventTriggers.Followup, 0, 0, Escape(incident.Title.ToString()),
                    Escape(incident.Description.ToString()), art, null, null, null, null, Array.Empty<EventScopeTemplate>(),
                    options.ToArray(), Array.Empty<ScriptReference>());
                var pending = new PendingEvent(template, context, null, false);
                EventOutcome? Choose(string id) => Resolve(incident, template.Id, id);
                return EventScreenView.TryOpen(new EventWindowRequest(pending, views, Choose, CampScreenView.RefreshOpen));
            }
            catch (Exception ex)
            {
                if (!_loggedFailure)
                {
                    _loggedFailure = true;
                    LoaLog.Error(SystemName, "Failed to show a game incident in LOA's window; the game's own popup is used", ex);
                }

                return false;
            }
        }

        private static EventOutcome? Resolve(Incident incident, string eventId, string optionId)
        {
            var lines = new List<ScriptLine>();
            try
            {
                if (int.TryParse(optionId, out var index) && index >= 0 && index < incident.NumOfOptions)
                {
                    lines.AddRange(incident.InvokeOption(index).Where(t => t != null).Select(t => new ScriptLine(Escape(t.ToString()), true)));
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, $"Game incident {incident.StringId} failed when option {optionId} ran", ex);
            }

            return new EventOutcome(eventId, optionId, true, false, null, lines, null,
                new Dictionary<string, string>(), new Dictionary<string, string>());
        }

#if !GAME_1_4
        private static HintNode? ToNode(IncidentHint? hint) => hint == null ? null
            : new HintNode(hint.Text?.ToString(), (HintKind)(int)hint.Type, hint.Chance, hint.Children?.Select(ToNode).Where(n => n != null).Select(n => n!).ToList());
#endif

        private static string IncidentTypeName(Incident incident) =>
#if GAME_1_4
            incident.Type.ToString();
#else
            incident.TypeId ?? string.Empty;
#endif

        // The game's text is already filled in. Braces left in it must not be read as a LOA variable or text id.
        private static string Escape(string text) => text.Replace("{", "(").Replace("}", ")");
    }
}
