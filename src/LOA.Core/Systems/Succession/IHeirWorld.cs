using System;
using System.Collections.Generic;

namespace LOA.Systems.Succession
{
    /// <summary>How a possible heir is related to the player, for sorting and the picker's text (batch 6).</summary>
    public enum HeirRelation
    {
        Spouse,
        Child,
        Sibling,
        Parent,
        Kin,

        /// <summary>A hired companion. Named as heir, they swear into the family first, so the game counts them.</summary>
        Companion,
    }

    /// <summary>A hero of the player's clan, or one of its companions, as the heir rules see them (batch 6).</summary>
    public sealed class HeirCandidate
    {
        public HeirCandidate(string id, string name, HeirRelation relation, int age, bool isGrown)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Name = name ?? id;
            Relation = relation;
            Age = age;
            IsGrown = isGrown;
        }

        public string Id { get; }

        public string Name { get; }

        public HeirRelation Relation { get; }

        public int Age { get; }

        /// <summary>Old enough to lead the clan, by the game's age model.</summary>
        public bool IsGrown { get; }

        /// <summary>Disabled by the game (gone from the world for a time). Never an heir.</summary>
        public bool IsDisabled { get; set; }

        public bool IsPrisoner { get; set; }

        /// <summary>Already riding in the player's party.</summary>
        public bool InMainParty { get; set; }

        /// <summary>Leads a party of their own, or rides with a caravan. Left where they are at the player's death.</summary>
        public bool LeadsParty { get; set; }

        public bool IsCompanion => Relation == HeirRelation.Companion;
    }

    /// <summary>
    /// The game behind the heir rules (batch 6). Implemented by Adapters/CampaignHeirs; tests use a fake.
    /// </summary>
    public interface IHeirWorld
    {
        /// <summary>The player's hero id, or null when there is no campaign.</summary>
        string? PlayerHeroId { get; }

        /// <summary>
        /// Every living, spawned hero of the player's clan and every companion, but not the player and not notables.
        /// The service decides who can be named.
        /// </summary>
        IReadOnlyList<HeirCandidate> Heroes();

        /// <summary>Makes a companion a member of the player's family, so the game's heir list includes them.</summary>
        bool MakeKin(string heroId, out string reason);

        /// <summary>Brings a hero into the player's party, keeping any party role they held.</summary>
        bool JoinMainParty(string heroId, out string reason);

        /// <summary>Shows the player a picker of these heroes. Calls back with the chosen hero's id, or not at all on cancel.</summary>
        void AskForHeir(IReadOnlyList<HeirCandidate> choices, string? named, Action<string> chosen);
    }
}
