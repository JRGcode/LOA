using System.Linq;
using CharacterCreator.Api;
using LOA.Services;
using LOA.Systems.Starts;

namespace LOA.Integration.Creator
{
    /// <summary>
    /// LOA's hook into Character Creator, a separate, optional module. A featured start has already chosen the hero,
    /// so the creator steps aside for it; a custom start adds its points to the creator's left column. With the
    /// creator missing, LOA's starts work as before: the game's own creation, then the custom start's popups.
    /// </summary>
    internal sealed class LoaCreatorExtension : ICreatorExtension
    {
        public string Id => "LOA";

        /// <summary>Adds LOA to the creator's extensions. Only <see cref="CreatorHookup"/> calls this.</summary>
        internal static void Register() => CharacterCreatorApi.Register(new LoaCreatorExtension());

        public bool SuppressCreator()
        {
            var pending = StartsBehavior.Current?.Pending;
            return pending?.Choice != null;
        }

        public ICreatorPanel? CreatePanel(CreatorHero hero)
        {
            var pending = StartsBehavior.Current?.Pending;
            var content = LoaServices.Content;
            if (pending == null || pending.Choice != null || !pending.Template.IsCustom || content == null)
            {
                return null;
            }

            // Every leveled trait is offered while trait bonuses are on, the mystery ones too: picking one skips finding it.
            var traits = LoaServices.Settings.TraitBonusesEnabled
                ? content.LeveledTraits.Entries.Select(e => e.Value).ToList()
                : null;
            return new LoaCreatorPanel(new CustomStartPicks(new StartService(content, LoaServices.TroopCulture, LoaServices.SkillExists), pending.Template, hero.CultureId, traits));
        }
    }
}
