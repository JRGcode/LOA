using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LOA.Services;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using LOA.Services.Scripting;
using LOA.Systems.Artifacts;
using LOA.Systems.Camp;
using LOA.Systems.Events;
using LOA.UI.Camp;
using LOA.UI.Events;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Localization;

namespace LOA.Adapters
{
    /// <summary>
    /// The smith's made-to-order pages (artifact_craft): what kind of piece, which type, how fine, then each bonus
    /// in turn. Every choice turns straight to the next page; naming the last bonus pays and makes the artifact.
    /// </summary>
    internal static class CampaignArtifactCraft
    {
        private const string Art = "LOA/LoaArt/decision/commission_artifact";
        private const string Title = "{=loa_craft_title}Made to Order";
        private const string Back = "back";
        private const string Leave = "leave";
        private const string Random = "random";

        internal static bool Open(ScriptContext context, ArtifactCraftPrices prices)
        {
            var service = context.Artifacts;
            if (service?.Enabled != true || Hero.MainHero == null || Settlement.CurrentSettlement?.IsTown != true)
            {
                return false;
            }

            var order = new Order(context, service, prices);
            var first = order.Page();
            return first != null && EventScreenView.TryOpen(new EventWindowRequest(first.Pending, first.Options, first.Choose,
                CampScreenView.RefreshOpen, order.Page));
        }

        private static string Gold(int gold) => gold.ToString("N0", CultureInfo.CurrentCulture);

        private static string Text(string? id) => id == null ? string.Empty : new TextObject(id).ToString();

        private static string TypeName(ArtifactTypeTemplate type) => Text(type.Name ?? type.Noun ?? type.Id);

        private static string GroupName(string group) => Text(group switch
        {
            ArtifactCraftGroups.Weapons => "{=loa_craft_group_weapons}Weapons",
            ArtifactCraftGroups.Armour => "{=loa_craft_group_armour}Armour",
            ArtifactCraftGroups.Regalia => "{=loa_craft_group_regalia}Regalia and trinkets",
            _ => "{=loa_craft_group_camp}Camp pieces",
        });

        /// <summary>A bonus and the range it rolls at this rarity: "Crossbow damage +6% to +12%".</summary>
        private static string Range(ArtifactRoll roll, ArtifactRarity rarity)
        {
            var size = ArtifactRarities.Size(rarity);
            var low = ArtifactService.RollValue(roll, size, 0f);
            var high = ArtifactService.RollValue(roll, size, 1f);
            string Value(float value) => roll.Kind == ModifierKind.Percent
                ? (value * 100f).ToString("+0.#;-0.#;0", CultureInfo.InvariantCulture) + "%"
                : value.ToString("+0.##;-0.##;0", CultureInfo.InvariantCulture);
            var values = low == high ? Value(low)
                : new TextObject("{=loa_craft_range}{LOW} to {HIGH}").SetTextVariable("LOW", Value(low)).SetTextVariable("HIGH", Value(high)).ToString();
            return new TextObject("{=loa_camp_effect}{STAT} {VALUE}").SetTextVariable("STAT", CampTexts.StatName(roll.Stat))
                .SetTextVariable("VALUE", values).ToString();
        }

        /// <summary>The player's choices so far, and the page they lead to.</summary>
        private sealed class Order
        {
            private readonly ScriptContext _context;
            private readonly ArtifactService _service;
            private readonly ArtifactCraftPrices _prices;
            private readonly List<string?> _picks = new List<string?>();
            private string? _group;
            private ArtifactTypeTemplate? _type;
            private ArtifactRarity? _rarity;
            private bool _done;

            public Order(ScriptContext context, ArtifactService service, ArtifactCraftPrices prices)
            {
                _context = context;
                _service = service;
                _prices = prices;
            }

            private static int Purse => Hero.MainHero?.Gold ?? 0;

            private string Town => Settlement.CurrentSettlement?.Name?.ToString() ?? string.Empty;

            public EventWindowPage? Page()
            {
                if (_done)
                {
                    return null;
                }

                if (_group == null)
                {
                    return GroupPage();
                }

                if (_type == null)
                {
                    return TypePage(_group);
                }

                return _rarity is ArtifactRarity rarity ? BonusPage(_type, rarity) : RarityPage(_type);
            }

            private EventWindowPage? GroupPage()
            {
                var types = _service.CraftableTypes();
                var choices = ArtifactCraftGroups.All.Where(group => types.Any(type => ArtifactCraftGroups.Of(type.Slot) == group))
                    .Select(group => (group, GroupName(group),
                        (string?)string.Join(", ", types.Where(type => ArtifactCraftGroups.Of(type.Slot) == group).Select(TypeName)
                            .OrderBy(name => name, StringComparer.CurrentCulture)), true))
                    .ToList();
                if (choices.Count == 0)
                {
                    return null;
                }

                choices.Add((Leave, Text("{=loa_craft_leave}Thank the smith and leave."), null, true));
                var body = new TextObject("{=loa_craft_group_body}The master smith of {TOWN} clears a space on the bench. \"Tell me what you want made and I'll tell you what it costs. Name every quality you want worked into it and the price climbs. Leave some to me and you pay less, but you get what I judge best.\"")
                    .SetTextVariable("TOWN", Town).ToString();
                return ChoiceDilemma.Page(_context, Title, body, Art, choices, id =>
                {
                    if (id == Leave)
                    {
                        _done = true;
                    }
                    else
                    {
                        _group = id;
                    }
                });
            }

            private EventWindowPage TypePage(string group)
            {
                var types = _service.CraftableTypes().Where(type => ArtifactCraftGroups.Of(type.Slot) == group)
                    .OrderBy(TypeName, StringComparer.CurrentCulture).ToList();
                var choices = types.Select(type => (type.Id, TypeName(type),
                        (string?)new TextObject("{=loa_craft_type_hint}It can carry: {BONUSES}")
                            .SetTextVariable("BONUSES", string.Join(", ", ArtifactService.CraftPool(type, ArtifactRarity.Illustrious)
                                .Select(roll => CampTexts.StatName(roll.Stat)))).ToString(), true))
                    .ToList();
                choices.Add((Back, Text("{=loa_craft_back}Go back."), null, true));
                var body = new TextObject("{=loa_craft_type_body}The smith lays out patterns and old pieces brought in for repair. \"{GROUP}, then. Which one?\"")
                    .SetTextVariable("GROUP", GroupName(group)).ToString();
                return ChoiceDilemma.Page(_context, Title, body, Art, choices, id =>
                {
                    if (id == Back)
                    {
                        _group = null;
                    }
                    else
                    {
                        _type = types.FirstOrDefault(type => type.Id == id);
                    }
                });
            }

            private EventWindowPage RarityPage(ArtifactTypeTemplate type)
            {
                var purse = Purse;
                var choices = ArtifactRarities.All.Select(rarity =>
                {
                    var price = _prices.BasePrice(rarity);
                    var slots = ArtifactService.CraftSlots(type, rarity);
                    var text = new TextObject("{=loa_craft_rarity_option}{RARITY}: {COUNT} {?PLURAL}qualities{?}quality{\\?}, from {GOLD} denars")
                        .SetTextVariable("RARITY", ArtifactTexts.RarityName(rarity))
                        .SetTextVariable("COUNT", slots)
                        .SetTextVariable("PLURAL", slots == 1 ? 0 : 1)
                        .SetTextVariable("GOLD", Gold(price)).ToString();
                    var hint = new TextObject("{=loa_craft_rarity_hint}Each quality is {SIZE} times the size it has on a common piece. Every quality you name adds {BONUS} denars.")
                        .SetTextVariable("SIZE", ArtifactRarities.Size(rarity).ToString("0.#", CultureInfo.CurrentCulture))
                        .SetTextVariable("BONUS", Gold(_prices.BonusPrice(rarity))).ToString();
                    if (price > purse)
                    {
                        hint += "\n" + new TextObject("{=loa_craft_short}You have {GOLD} denars.").SetTextVariable("GOLD", Gold(purse));
                    }

                    return (ArtifactRarities.Name(rarity), text, (string?)hint, price <= purse && slots > 0);
                }).ToList();
                choices.Add((Back, Text("{=loa_craft_back}Go back."), null, true));
                var body = new TextObject("{=loa_craft_rarity_body}\"A {TYPE}. And how fine? A plain piece carries one quality. Each step up carries one more, and every quality comes out stronger. The materials cost what they cost.\"")
                    .SetTextVariable("TYPE", TypeName(type).ToLower(CultureInfo.CurrentCulture)).ToString();
                return ChoiceDilemma.Page(_context, Title, body, Art, choices, id =>
                {
                    if (id == Back)
                    {
                        _type = null;
                    }
                    else if (ArtifactRarities.TryParse(id, out var rarity))
                    {
                        _rarity = rarity;
                        _picks.Clear();
                    }
                });
            }

            private EventWindowPage BonusPage(ArtifactTypeTemplate type, ArtifactRarity rarity)
            {
                var slots = ArtifactService.CraftSlots(type, rarity);
                var last = _picks.Count == slots - 1;
                var named = _picks.Count(pick => pick != null);
                var price = _prices.Price(rarity, named);
                var withPick = _prices.Price(rarity, named + 1);
                var purse = Purse;
                var pool = ArtifactService.CraftPool(type, rarity).Where(roll => !_picks.Contains(roll.Stat)).ToList();

                string Pay(int gold) => new TextObject("{=loa_craft_pay}pay {GOLD} denars").SetTextVariable("GOLD", Gold(gold)).ToString();
                var choices = new List<(string, string, string?, bool)>
                {
                    (Random, last
                        ? new TextObject("{=loa_craft_random_last}Leave the last one to the smith, and {PAY}.").SetTextVariable("PAY", Pay(price)).ToString()
                        : Text("{=loa_craft_random}Leave this one to the smith (no extra cost)."),
                        Text("{=loa_craft_random_hint}The smith picks a quality you haven't named."), price <= purse),
                };
                choices.AddRange(pool.Select(roll => (roll.Stat,
                    last
                        ? new TextObject("{=loa_craft_bonus_last}{BONUS}, and {PAY}.").SetTextVariable("BONUS", Range(roll, rarity)).SetTextVariable("PAY", Pay(withPick)).ToString()
                        : new TextObject("{=loa_craft_bonus_option}{BONUS} (+{GOLD} denars)").SetTextVariable("BONUS", Range(roll, rarity))
                            .SetTextVariable("GOLD", Gold(_prices.BonusPrice(rarity))).ToString(),
                    (string?)(withPick > purse
                        ? new TextObject("{=loa_craft_short}You have {GOLD} denars.").SetTextVariable("GOLD", Gold(purse)).ToString()
                        : null),
                    withPick <= purse)));
                choices.Add((Back, Text("{=loa_craft_back}Go back."), null, true));

                var chosen = _picks.Count == 0 ? Text("{=loa_craft_chosen_none}nothing yet")
                    : string.Join(", ", _picks.Select(pick => pick == null ? Text("{=loa_craft_chosen_smith}the smith's choice") : CampTexts.StatName(pick)));
                var body = new TextObject("{=loa_craft_bonus_body}Quality {NUMBER} of {COUNT} for your {RARITY} {TYPE}. \"Name it, or leave it to me.\"\n\nChosen so far: {CHOSEN}\nPrice so far: {GOLD} denars")
                    .SetTextVariable("NUMBER", _picks.Count + 1)
                    .SetTextVariable("COUNT", slots)
                    .SetTextVariable("RARITY", ArtifactTexts.RarityName(rarity).ToLower(CultureInfo.CurrentCulture))
                    .SetTextVariable("TYPE", TypeName(type).ToLower(CultureInfo.CurrentCulture))
                    .SetTextVariable("CHOSEN", chosen)
                    .SetTextVariable("GOLD", Gold(price)).ToString();

                var page = ChoiceDilemma.Page(_context, Title, body, Art, choices, _ => { });
                return new EventWindowPage(page.Pending, page.Options, id => Choose(page.Pending, type, rarity, slots, id));
            }

            private EventOutcome? Choose(PendingEvent page, ArtifactTypeTemplate type, ArtifactRarity rarity, int slots, string id)
            {
                if (id == Back)
                {
                    if (_picks.Count == 0)
                    {
                        _rarity = null;
                    }
                    else
                    {
                        _picks.RemoveAt(_picks.Count - 1);
                    }

                    return null;
                }

                _picks.Add(id == Random ? null : id);
                if (_picks.Count < slots)
                {
                    return null;
                }

                _done = true;
                var result = _service.Craft(type.Id, rarity, _picks, _prices,
                    new TextObject("{=loa_craft_source}Made to order by the smith of {TOWN}").SetTextVariable("TOWN", Town).ToString());
                string text;
                if (result.Artifact is ArtifactInstance artifact)
                {
                    text = new TextObject("{=loa_craft_done}You count out {GOLD} denars. The smith has a near-finished piece on the rack and works it to your order by evening. You leave with {NAME}, a {RARITY} artifact. Equip it from the camp screen's Artifacts tab.\n\n{BONUSES}")
                        .SetTextVariable("GOLD", Gold(result.Gold))
                        .SetTextVariable("NAME", _service.NameOf(artifact))
                        .SetTextVariable("RARITY", ArtifactTexts.RarityName(artifact.Rarity).ToLower(CultureInfo.CurrentCulture))
                        .SetTextVariable("BONUSES", CampTexts.BulletedEffects(artifact.Bonuses)).ToString();
                    LoaLog.Info(ArtifactService.SystemName, $"Crafted {artifact.Id} ({type.Id}, {ArtifactRarities.Name(rarity)}) for {result.Gold} denars");
                }
                else
                {
                    text = Text("{=loa_craft_failed}The smith won't start without the full price, and the order comes to nothing.");
                    LoaLog.Warn(ArtifactService.SystemName, $"Crafting a {ArtifactRarities.Name(rarity)} {type.Id} failed: {result.Failure}");
                }

                return new EventOutcome(page.Template.Id, id, result.Ok, false, text, Array.Empty<ScriptLine>(), page.Owner,
                    _context.HeroScopes.ToDictionary(p => p.Key, p => p.Value), _context.SettlementScopes.ToDictionary(p => p.Key, p => p.Value));
            }
        }
    }
}
