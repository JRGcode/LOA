using System.Collections.Generic;

namespace LOA.Systems.Intrigue
{
    /// <summary>
    /// The game as intrigue sees it (C21). <c>Adapters/CampaignIntrigue</c> is the real one; tests use a fake. Traits
    /// come from <see cref="LOA.Services.Scripting.IHeroWorld"/>.
    /// </summary>
    public interface IIntrigueWorld
    {
        bool IsAlive(string heroId);

        bool IsLord(string heroId);

        bool IsNotable(string heroId);

        /// <summary>Living lords and notables the player has met, not counting the player's clan.</summary>
        IReadOnlyList<string> MetHeroes();

        /// <summary>Adds crime with the hero's faction; a negative amount clears it.</summary>
        bool AddCrime(string heroId, float amount, out string reason);

        /// <summary>The player's crime rating with the hero's faction; false if they have none.</summary>
        bool TryGetCrime(string heroId, out float crime, out string reason);

        /// <summary>Gives or takes renown from the hero's clan.</summary>
        bool AddRenown(string heroId, float amount, out string reason);
    }
}
