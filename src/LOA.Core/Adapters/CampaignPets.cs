using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services.Scripting;
using LOA.UI.Camp;
using LOA.UI.Events;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Localization;

namespace LOA.Adapters
{
    internal static class CampaignPets
    {
        private const string Art = "LOA/LoaArt/event/pets";
        private static readonly string[] CatNames =
        {
            "{=loa_pet_name_ash}Ash", "{=loa_pet_name_thimble}Thimble", "{=loa_pet_name_ember}Ember",
            "{=loa_pet_name_ink}Ink", "{=loa_pet_name_bramble}Bramble", "{=loa_pet_name_moth}Moth",
        };
        private static readonly string[] DogNames =
        {
            "{=loa_pet_name_flint}Flint", "{=loa_pet_name_russet}Russet", "{=loa_pet_name_rook}Rook",
            "{=loa_pet_name_tansy}Tansy", "{=loa_pet_name_buck}Buck", "{=loa_pet_name_sable}Sable",
        };

        internal static int HealPlayer(int amount)
        {
            var hero = Hero.MainHero;
            if (hero == null || hero.IsPrisoner)
            {
                return 0;
            }

            var before = hero.HitPoints;
            var recovery = Math.Min(amount, Math.Max(0, hero.MaxHitPoints - before));
            if (recovery > 0)
            {
                hero.Heal(recovery);
            }

            return hero.HitPoints - before;
        }

        internal static bool OpenAdoption(ScriptContext context)
        {
            var pet = context.Pet;
            var random = context.Random;
            if (pet?.Is("none") != true || random == null || context.PlayerParty?.SettlementKind != "town")
            {
                return false;
            }

            string? chosen = null;
            var page = ChoiceDilemma.Page(context, "{=loa_pet_adopt_title}Adopt a Pet",
                "{=loa_pet_adopt_body}The innkeeper beckons you into the yard. A small dog is shadowing her every step, while a cat occupies the warmest stone. \"I found them here and my kitchen has enough mouths already. Would one of them care to travel with you?\"",
                Art, new (string, string, string?, bool)[]
                {
                    ("cat", "{=loa_pet_adopt_cat}Offer the cat a place in camp.", "{=loa_pet_adopt_cat_hint}Name the cat and bring it into camp.", true),
                    ("dog", "{=loa_pet_adopt_dog}Call the dog over.", "{=loa_pet_adopt_dog_hint}Name the dog and bring it into camp.", true),
                    ("later", "{=loa_pet_adopt_later}Leave them with the innkeeper.", null, true),
                }, id => chosen = id == "later" ? null : id);
            return EventScreenView.TryOpen(new EventWindowRequest(page.Pending, page.Options, page.Choose, CampScreenView.RefreshOpen, () =>
            {
                if (chosen == null)
                {
                    return null;
                }

                var kind = chosen;
                chosen = null;
                var pool = (kind == "cat" ? CatNames : DogNames).ToList();
                var names = new Dictionary<string, string>(StringComparer.Ordinal);
                var choices = new List<(string, string, string?, bool)>();
                for (var index = 0; index < 3; index++)
                {
                    var pick = random.Next(pool.Count);
                    var id = "suggestion_" + index;
                    names.Add(id, new TextObject(pool[pick]).ToString());
                    choices.Add((id, pool[pick], null, true));
                    pool.RemoveAt(pick);
                }

                choices.Add(("custom", "{=loa_pet_name_custom}Use the name I entered.", "{=loa_pet_name_custom_hint}Enter a plain name between 1 and 32 characters.", true));
                return ChoiceDilemma.Page(context, "{=loa_pet_name_title}Name Your Pet",
                    "{=loa_pet_name_body}Type a name in the box below, or choose one of the suggestions.", Art, choices, id =>
                    {
                        if (names.TryGetValue(id, out var name))
                        {
                            pet.Adopt(kind, name);
                        }
                    }, submitText: input => pet.Adopt(kind, input));
            }));
        }
    }
}
