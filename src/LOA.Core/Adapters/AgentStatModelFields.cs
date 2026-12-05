using System.Reflection;
using HarmonyLib;
using LOA.Services;
using TaleWorlds.MountAndBlade;

namespace LOA.Adapters
{
    /// <summary>
    /// Reads the AI level multiplier a tournament sets on the outermost AgentStatCalculateModel, so LoaAgentStatModel can
    /// pass it to the model it wraps. SetAILevelMultiplier is not virtual and the field is private
    /// (refs/1.5.7 TaleWorlds.MountAndBlade/AgentStatCalculateModel.cs, _AILevelMultiplier; set by
    /// SandBox.Tournaments.MissionLogics/TournamentBehavior.cs). If the field is gone, tournaments keep the default AI.
    /// </summary>
    internal static class AgentStatModelFields
    {
        private static readonly FieldInfo? AiLevel = AccessTools.Field(typeof(AgentStatCalculateModel), "_AILevelMultiplier");
        private static bool _warned;

        /// <summary>The model's AI level multiplier, or 1 when the field can't be read.</summary>
        public static float AiLevelOf(AgentStatCalculateModel model)
        {
            if (AiLevel == null)
            {
                if (!_warned)
                {
                    _warned = true;
                    LoaLog.Warn("Camp", "AgentStatCalculateModel._AILevelMultiplier is missing in this game version; tournament AI uses the default level");
                }

                return 1f;
            }

            return AiLevel.GetValue(model) is float value ? value : 1f;
        }
    }
}
