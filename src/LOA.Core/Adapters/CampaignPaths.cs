using LOA.Systems.Paths;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;

namespace LOA.Adapters
{
    /// <summary>
    /// The game calls paths need (C13). Checked in refs/1.5.7: Hero.cs (MainHero, GetAttributeValue(CharacterAttribute))
    /// and TaleWorlds.Core/DefaultCharacterAttributes.cs (the six attributes, created with the ids vigor,
    /// control, endurance, cunning, social and intelligence).
    /// </summary>
    internal sealed class CampaignPaths : IPathWorld
    {
        public int GetAttribute(string attributeId)
        {
            if (Campaign.Current == null || Hero.MainHero == null)
            {
                return 0;
            }

            var attribute = Find(attributeId);
            return attribute == null ? 0 : Hero.MainHero.GetAttributeValue(attribute);
        }

        private static CharacterAttribute? Find(string attributeId)
        {
            switch (attributeId)
            {
                case "vigor":
                    return DefaultCharacterAttributes.Vigor;
                case "control":
                    return DefaultCharacterAttributes.Control;
                case "endurance":
                    return DefaultCharacterAttributes.Endurance;
                case "cunning":
                    return DefaultCharacterAttributes.Cunning;
                case "social":
                    return DefaultCharacterAttributes.Social;
                case "intelligence":
                    return DefaultCharacterAttributes.Intelligence;
                default:
                    return null;
            }
        }
    }
}
