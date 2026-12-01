namespace LOA.Services.Scripting
{
    /// <summary>
    /// Secrets and favours (C21) as scripts see them, for the intrigue conditions and effects. The intrigue service in
    /// Systems/Intrigue is the real one; scripts only see this so Services doesn't depend on a system.
    /// </summary>
    public interface IIntrigue
    {
        /// <summary>Whether the hero owes the player a favour that can be called in now, strong (leverage) only if asked.</summary>
        bool HasFavour(string heroId, bool strongOnly);

        void AddFavour(string heroId, bool strong);

        /// <summary>Spends a weak favour, or rests a strong one.</summary>
        bool UseFavour(string heroId, out string reason);

        /// <summary>Whether the player knows a secret of the hero that is not used up, of this id if given.</summary>
        bool KnowsSecret(string heroId, string? secretId);

        /// <summary>Reveals the hero's secret to the player. False if they have none.</summary>
        bool RevealSecret(string heroId, out string reason);

        /// <summary>Makes the known secret public and runs its OnExpose. The secret is used up.</summary>
        bool Expose(string heroId, out string reason);

        /// <summary>Holds the known secret over the hero: a favour of the secret's strength. The secret is used up.</summary>
        bool MakeFavour(string heroId, out string reason);

        /// <summary>Adds crime with the faction the hero belongs to; a negative amount clears it.</summary>
        bool AddCrime(string heroId, float amount, out string reason);

        /// <summary>The player's crime rating with the faction the hero belongs to.</summary>
        bool TryGetCrime(string heroId, out float crime, out string reason);

        /// <summary>Gives renown to the hero's clan, or takes it away when negative (never below 0).</summary>
        bool AddRenown(string heroId, float amount, out string reason);
    }
}
