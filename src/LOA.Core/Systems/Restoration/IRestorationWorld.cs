using System;
using System.Collections.Generic;

namespace LOA.Systems.Restoration
{
    /// <summary>A realm or clan, other than the player's, that holds towns or castles of a culture (batch 6).</summary>
    public sealed class CultureHolder
    {
        public CultureHolder(string id, string name, int fiefs, bool atWarWithPlayer)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Name = name ?? id;
            Fiefs = fiefs;
            AtWarWithPlayer = atWarWithPlayer;
        }

        /// <summary>The faction's string id.</summary>
        public string Id { get; }

        public string Name { get; }

        /// <summary>How many of the culture's towns and castles it holds.</summary>
        public int Fiefs { get; }

        public bool AtWarWithPlayer { get; set; }
    }

    /// <summary>A noble clan of a culture that could take the crown of its restored realm (batch 6).</summary>
    public sealed class RestorerClan
    {
        public RestorerClan(string id, string name)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Name = name ?? id;
        }

        public string Id { get; }

        public string Name { get; }
    }

    /// <summary>
    /// The kingdoms, clans and towns behind the culture restoration decisions (batch 6). Adapters/CampaignRestoration in
    /// game; a fake in tests. Culture ids are the game's, such as "battania".
    /// </summary>
    public interface IRestorationWorld
    {
        /// <summary>False outside a campaign.</summary>
        bool HasGame { get; }

        bool CultureExists(string culture);

        /// <summary>How many kingdoms of this culture still stand, the player's own included.</summary>
        int KingdomsOfCulture(string culture);

        /// <summary>How many of this culture's towns and castles the player's clan holds.</summary>
        int PlayerFiefsOfCulture(string culture);

        /// <summary>Every faction, other than the player's, that holds towns or castles of this culture.</summary>
        IReadOnlyList<CultureHolder> Holders(string culture);

        /// <summary>The worthiest noble clan of this culture that could rule a restored realm, or null. Never the player's.</summary>
        RestorerClan? Restorer(string culture);

        /// <summary>Puts the player's faction at war with this one. False, with a reason, if it can't.</summary>
        bool DeclareWar(string factionId, out string reason);

        /// <summary>
        /// Founds a realm of this culture ruled by the restorer clan, named <paramref name="realmName"/> (a text with an
        /// id), and gives it the player clan's towns and castles of the culture. The new realm makes peace with the
        /// player, takes up the player's war on <paramref name="enemies"/>, and its ruler's relation with the player
        /// changes by <paramref name="relation"/>. False, with a reason, if it can't.
        /// </summary>
        bool Restore(string culture, string restorerId, string realmName, IReadOnlyCollection<string> enemies, int relation,
            out string kingdomName, out int fiefsGiven, out string reason);
    }
}
