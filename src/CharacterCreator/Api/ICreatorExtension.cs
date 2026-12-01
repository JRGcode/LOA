namespace CharacterCreator.Api
{
    /// <summary>
    /// A mod's hook into Character Creator. Register one with <see cref="CharacterCreatorApi.Register"/> in your
    /// module's OnSubModuleLoad. Each time a new campaign's character creation starts, every extension is asked in
    /// the order they were registered.
    /// </summary>
    public interface ICreatorExtension
    {
        /// <summary>A short id for logs, such as your module id.</summary>
        string Id { get; }

        /// <summary>
        /// True to leave the game's own creation in place this time, for example when your mod has already chosen
        /// the hero. One extension saying true is enough.
        /// </summary>
        bool SuppressCreator();

        /// <summary>
        /// The picks this mod adds to the left column, or null for none. Called once per creation, after the
        /// starting culture is chosen.
        /// </summary>
        ICreatorPanel? CreatePanel(CreatorHero hero);
    }
}
