namespace LOA.Services.Scripting
{
    /// <summary>
    /// What conditions and effects can read and change in the game, by string id. Adapters/CampaignWorld
    /// is the game's version; tests use a fake. Heroes are named by their StringId.
    /// </summary>
    public interface IGameWorld
    {
        /// <summary>The player's hero id, or null when there is none (no campaign).</summary>
        string? MainHeroId { get; }

        bool HeroExists(string heroId);

        int GetGold(string heroId);

        /// <summary>Gives gold (positive) or takes it (negative). Taking never goes below zero.</summary>
        void ChangeGold(string heroId, int amount);

        /// <summary>The hero's clan id, or null when the hero has no clan.</summary>
        string? GetClanId(string heroId);

        /// <summary>The hero's culture id, or null.</summary>
        string? GetCultureId(string heroId);

        /// <summary>The hero's skill value. False when no skill has that id.</summary>
        bool TryGetSkill(string heroId, string skillId, out int value);

        /// <summary>Awards XP directly to a living hero's skill. False if the hero or skill is unavailable.</summary>
        bool TryAddSkillXp(string heroId, string skillId, int amount);

        /// <summary>Gives a living hero unspent focus points. False if the hero is unavailable.</summary>
        bool TryAddFocusPoints(string heroId, int points);

        /// <summary>Gives a living hero unspent attribute points. False if the hero is unavailable.</summary>
        bool TryAddAttributePoints(string heroId, int points);

        /// <summary>The hero's level in an attribute, e.g. "vigor". False when no attribute has that id.</summary>
        bool TryGetAttribute(string heroId, string attributeId, out int value);

        /// <summary>Raises a living hero's attribute, no higher than the game's maximum. False if it can't rise.</summary>
        bool TryAddAttribute(string heroId, string attributeId, int amount);

        /// <summary>The focus points the hero has in a skill. False when no skill has that id.</summary>
        bool TryGetFocus(string heroId, string skillId, out int value);

        /// <summary>Adds focus to a living hero's skill, no higher than the game's maximum. False if it can't rise.</summary>
        bool TryAddFocus(string heroId, string skillId, int amount);
    }
}
