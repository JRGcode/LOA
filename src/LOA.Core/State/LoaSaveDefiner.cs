using TaleWorlds.SaveSystem;

namespace LOA.State
{
    /// <summary>
    /// Registers LOA's saved types with the game. Every saved class gets <see cref="BaseId"/> plus a
    /// number that is never reused or changed; record each one in State/SaveIds.md.
    /// Checked against refs/1.5.7/TaleWorlds.SaveSystem/TaleWorlds.SaveSystem/SaveableTypeDefiner.cs.
    /// </summary>
    public sealed class LoaSaveDefiner : SaveableTypeDefiner
    {
        /// <summary>LOA's save id base. Never change it: old saves would stop loading.</summary>
        public const int BaseId = 4_731_100;

        public LoaSaveDefiner()
            : base(BaseId)
        {
        }

        protected override void DefineClassTypes()
        {
            // AddClassDefinition(typeof(BandState), 1); and so on, as systems add saved state.
        }

        protected override void DefineContainerDefinitions()
        {
            // ConstructContainerDefinition(typeof(List<BandState>)); and so on.
        }
    }
}
