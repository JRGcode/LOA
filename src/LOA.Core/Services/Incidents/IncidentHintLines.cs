using System.Collections.Generic;

namespace LOA.Services.Incidents
{
    /// <summary>What kind of node a vanilla incident hint is. Mirrors TaleWorlds' IncidentHintType, so tests need no game.</summary>
    public enum HintKind
    {
        Root,
        Effect,
        Group,
        Select,
        SelectBranch,
    }

    /// <summary>One node of a vanilla incident option's hint tree, already turned into plain text.</summary>
    public sealed class HintNode
    {
        public HintNode(string? text, HintKind kind, float chance, IReadOnlyList<HintNode>? children = null)
        {
            Text = text;
            Kind = kind;
            Chance = chance;
            Children = children ?? System.Array.Empty<HintNode>();
        }

        public string? Text { get; }

        public HintKind Kind { get; }

        /// <summary>0 to 1: how likely the effect is to happen. 1 for a sure effect.</summary>
        public float Chance { get; }

        public IReadOnlyList<HintNode> Children { get; }
    }

    /// <summary>
    /// Turns a vanilla incident option's hint tree into the flat effect lines LOA's event window shows under an
    /// option. A group's lines follow its heading indented; a chance below 100% goes in front as "40%:".
    /// </summary>
    public static class IncidentHintLines
    {
        public const string Nothing = "Nothing happens";

        public static IReadOnlyList<string> Flatten(HintNode? root)
        {
            var lines = new List<string>();
            if (root != null)
            {
                Add(root, 0, lines, root.Kind == HintKind.Root);
            }

            return lines;
        }

        private static void Add(HintNode node, int depth, List<string> lines, bool isRoot)
        {
            var next = depth;
            if (!isRoot && !string.IsNullOrWhiteSpace(node.Text))
            {
                var chance = node.Chance > 0f && node.Chance < 0.995f ? System.Math.Round(node.Chance * 100f).ToString("0", System.Globalization.CultureInfo.InvariantCulture) + "%: " : string.Empty;
                lines.Add(new string(' ', depth * 2) + (depth > 0 ? "- " : string.Empty) + chance + node.Text!.Trim());
                next = depth + 1;
            }

            foreach (var child in node.Children)
            {
                Add(child, next, lines, false);
            }
        }
    }
}
