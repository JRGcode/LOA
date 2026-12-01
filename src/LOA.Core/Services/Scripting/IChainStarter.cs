namespace LOA.Services.Scripting
{
    /// <summary>
    /// Starts and asks about chains (C17), for start_chain, chain_active and chain_ended. The chain service in
    /// Systems/Chains is the real one; scripts only see this so Services doesn't depend on a system.
    /// </summary>
    public interface IChainStarter
    {
        /// <summary>Whether a chain with this id is loaded.</summary>
        bool Exists(string chainId);

        /// <summary>Whether the chain is running now.</summary>
        bool IsRunning(string chainId);

        /// <summary>The result the chain last ended with (the ending stage, "expired", "failed" or "stopped"), or null if it never ended.</summary>
        string? EndedWith(string chainId);

        /// <summary>Starts the chain, carrying the context's scopes into it. False, with a reason, if it can't start.</summary>
        bool Start(string chainId, ScriptContext from, out string reason);
    }
}
