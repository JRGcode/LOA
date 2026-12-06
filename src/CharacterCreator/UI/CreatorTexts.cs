using TaleWorlds.Localization;

namespace CharacterCreator.UI
{
    /// <summary>
    /// Every word the creator shows. Ids start with cc_ so the module can be translated on its own, apart from any
    /// mod that uses it.
    /// </summary>
    internal static class CreatorTexts
    {
        public static string Title => T("{=cc_title}Create your hero");
        public static string Culture => T("{=cc_culture}Culture");
        public static string Sex => T("{=cc_sex}Sex");
        public static string Male => T("{=cc_male}Male");
        public static string Female => T("{=cc_female}Female");
        public static string Age => T("{=cc_age}Age");
        public static string Outfit => T("{=cc_outfit}Outfit");
        public static string Appearance => T("{=cc_appearance}Appearance");
        public static string Banner => T("{=cc_banner}Banner");
        public static string Back => T("{=cc_back}Back");
        public static string Begin => T("{=cc_begin}Begin");
        public static string Attributes => T("{=cc_attributes}Attributes and skills");
        public static string Traits => T("{=cc_traits}Traits");
        public static string NoTraits => T("{=cc_no_traits}None yet");
        public static string AddTraitHint => T("{=cc_add_trait_hint}Add a trait");
        public static string TraitBladeTitle => T("{=cc_trait_blade_title}Add a trait");
        public static string TraitBladeHint => T("{=cc_trait_blade_hint}Click a trait to take it, and again to give it back.");
        public static string NoTraitOptions => T("{=cc_no_trait_options}No traits to choose from.");
        public static string RemoveTraitHint => T("{=cc_remove_trait_hint}Click to give this trait back");
        public static string AppearanceHint => T("{=cc_appearance_hint}Open the face and body editor");
        public static string BannerHint => T("{=cc_banner_hint}Open the banner editor");
        public static string CultureHint => T("{=cc_culture_hint}Your people: your face, your clan's name, where you start and the culture's bonuses");
        public static string AgeHint => T("{=cc_age_hint_levels}Older heroes start with more focus points, attribute points and skill levels to spend");
        public static string OutfitHint => T("{=cc_outfit_hint}The clothes and gear you start in");
        public static string NameLabel => T("{=cc_name_label}Name");
        public static string ClanLabel => T("{=cc_clan_label}Clan");
        public static string NameHint => T("{=cc_name_hint}Click to type your hero's name");
        public static string ClanHint => T("{=cc_clan_hint}Click to type your clan's name");
        public static string RandomNameHint => T("{=cc_random_name_hint}A random name from your culture");
        public static string RandomClanHint => T("{=cc_random_clan_hint}A random clan name from your culture");
        public static string RandomBannerHint => T("{=cc_random_banner_hint}A random banner");
        public static string NeedName => T("{=cc_need_name}Give your hero a name.");
        public static string NeedClanName => T("{=cc_need_clan_name}Give your clan a name.");
        public static string StatsOverBudget => T("{=cc_stats_over}Your stats cost more points than you have left. Take some off.");
        public static string StartLabel => T("{=cc_start_label}Start");
        public static string StartDefault => T("{=cc_start_default}Your culture's homeland");
        public static string StartHint => T("{=cc_start_hint}Choose the town your party begins at");
        public static string TownTitle => T("{=cc_town_title}Where you begin");
        public static string TownSearch => T("{=cc_town_search}Search by town, clan, kingdom or culture");
        public static string NoTowns => T("{=cc_no_towns}No town matches.");
        public static string Close => T("{=cc_close}Close");
        public static string Choose => T("{=cc_choose}Choose");
        public static string FocusHeader => T("{=cc_focus_header}Focus");
        public static string LevelsHeader => T("{=cc_levels_header}Levels");
        public static string AddAttributeHint => T("{=cc_add_attribute_hint}Add an attribute point");
        public static string RemoveAttributeHint => T("{=cc_remove_attribute_hint}Take back an attribute point");
        public static string AddFocusHint => T("{=cc_add_focus_hint}Add a focus point");
        public static string RemoveFocusHint => T("{=cc_remove_focus_hint}Take back a focus point");
        public static string RemoveLevelHint => T("{=cc_remove_level_hint}Take back skill levels");
        public static string PickPlaceholder => T("{=cc_pick_placeholder}Choose...");
        public static string AddTileHint => T("{=cc_add_tile_hint}Add one");
        public static string RemoveTileHint => T("{=cc_remove_tile_hint}Click to remove");

        public static string AddLevelHint(int step) =>
            new TextObject("{=cc_add_level_hint}Add {STEP} skill levels").SetTextVariable("STEP", step).ToString();

        public static string FreePoints(int focus, int attributes, int levels) =>
            new TextObject("{=cc_free_stats}Free: {FOCUS} focus points, {ATTRIBUTES} attribute points and {LEVELS} skill levels")
                .SetTextVariable("FOCUS", focus).SetTextVariable("ATTRIBUTES", attributes).SetTextVariable("LEVELS", levels).ToString();

        public static string StatRates(int focus, int attribute, int step, int stepCost) =>
            new TextObject("{=cc_stat_rates}Then each costs points: focus {FOCUS}, attribute {ATTRIBUTE}, +{STEP} skill levels {STEP_COST}")
                .SetTextVariable("FOCUS", focus).SetTextVariable("ATTRIBUTE", attribute)
                .SetTextVariable("STEP", step).SetTextVariable("STEP_COST", stepCost).ToString();

        public static string StatSpend(int points) =>
            new TextObject("{=cc_stat_spend}Stats use {POINTS} points").SetTextVariable("POINTS", points).ToString();

        public static string UnusedLevels(int levels) =>
            new TextObject("{=cc_unused_levels}{LEVELS} free skill levels are not spent yet, and are lost if left").SetTextVariable("LEVELS", levels).ToString();

        public static string Unused(int focus, int attributes) =>
            new TextObject("{=cc_unused}Points left unspent are kept for later: {FOCUS} focus, {ATTRIBUTES} attribute")
                .SetTextVariable("FOCUS", focus).SetTextVariable("ATTRIBUTES", attributes).ToString();

        public static string AgeValue(int age) =>
            new TextObject("{=cc_age_value}{AGE} years").SetTextVariable("AGE", age).ToString();


        public static string OutfitName(string outfit)
        {
            switch (outfit)
            {
                case "guard": return T("{=cc_outfit_guard}Guard");
                case "retainer": return T("{=cc_outfit_retainer}Retainer");
                case "mercenary": return T("{=cc_outfit_mercenary}Mercenary");
                case "infantry": return T("{=cc_outfit_infantry}Footman");
                case "skirmisher": return T("{=cc_outfit_skirmisher}Skirmisher");
                case "kern": return T("{=cc_outfit_kern}Kern");
                case "hunter": return T("{=cc_outfit_hunter}Hunter");
                case "farmer": return T("{=cc_outfit_farmer}Farmer");
                case "herder": return T("{=cc_outfit_herder}Herder");
                case "healer": return T("{=cc_outfit_healer}Healer");
                case "bard": return T("{=cc_outfit_bard}Bard");
                case "merchant_urban": return T("{=cc_outfit_merchant}Merchant");
                case "vagabond_urban": return T("{=cc_outfit_vagabond}Vagabond");
                case "artisan_urban": return T("{=cc_outfit_artisan}Artisan");
                case "physician_urban": return T("{=cc_outfit_physician}Physician");
                default: return outfit;
            }
        }

        private static string T(string text) => new TextObject(text).ToString();
    }
}
