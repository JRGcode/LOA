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
        private const string Make = "make";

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

                if (_rarity is not ArtifactRarity rarity)
                {
                    return RarityPage(_type);
                }

                return _picks.Count < ArtifactService.CraftSlots(_type, rarity) ? BonusPage(_type, rarity) : ConfirmPage(_type, rarity);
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
                var body = new TextObject("{=loa_craft_group_body}The master smith of {TOWN} sets aside a half-finished piece and wipes the bench. \"Tell me what you have in mind. The finer the work, the dearer the materials. Every quality you insist upon costs extra. Let me choose a few and I can give you a better price.\"")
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
                var body = new TextObject("{=loa_craft_type_body}The smith spreads out patterns alongside a few pieces brought for repair. \"{GROUP}? Have a look at these and show me what you want.\"")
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
                var body = new TextObject("{=loa_craft_rarity_body}\"A {TYPE}, then. I could keep it plain with one quality. Each grade above that gives another, and all of them will be stronger. How fine can you afford to make it?\"")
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
                var price = _prices.Price(rarity, _picks.Count(pick => pick != null));
                var withPick = price + _prices.BonusPrice(rarity);
                var purse = Purse;
                var pool = ArtifactService.CraftPool(type, rarity).Where(roll => !_picks.Contains(roll.Stat)).ToList();

                var choices = new List<(string, string, string?, bool)>
                {
                    (Random, Text("{=loa_craft_random}Leave this one to the smith (no extra cost)."),
                        Text("{=loa_craft_random_hint}The smith picks a quality you haven't named."), true),
                };
                choices.AddRange(pool.Select(roll => (roll.Stat,
                    new TextObject("{=loa_craft_bonus_option}{BONUS} (+{GOLD} denars)").SetTextVariable("BONUS", Range(roll, rarity))
                        .SetTextVariable("GOLD", Gold(_prices.BonusPrice(rarity))).ToString(),
                    (string?)(withPick > purse
                        ? new TextObject("{=loa_craft_short}You have {GOLD} denars.").SetTextVariable("GOLD", Gold(purse)).ToString()
                        : null),
                    withPick <= purse)));
                choices.Add((Back, Text("{=loa_craft_back}Go back."), null, true));

                var chosen = _picks.Count == 0 ? Text("{=loa_craft_chosen_none}nothing yet")
                    : string.Join(", ", _picks.Select(pick => pick == null ? Text("{=loa_craft_chosen_smith}the smith's choice") : CampTexts.StatName(pick)));
                var body = new TextObject("{=loa_craft_bonus_body}Quality {NUMBER} of {COUNT} for your {RARITY} {TYPE}. \"Have you a particular quality in mind, or shall I choose this one?\"\n\nChosen so far: {CHOSEN}\nPrice so far: {GOLD} denars")
                    .SetTextVariable("NUMBER", _picks.Count + 1)
                    .SetTextVariable("COUNT", slots)
                    .SetTextVariable("RARITY", ArtifactTexts.RarityName(rarity).ToLower(CultureInfo.CurrentCulture))
                    .SetTextVariable("TYPE", TypeName(type).ToLower(CultureInfo.CurrentCulture))
                    .SetTextVariable("CHOSEN", chosen)
                    .SetTextVariable("GOLD", Gold(price)).ToString();

                return ChoiceDilemma.Page(_context, Title, body, Art, choices, id =>
                {
                    if (id != Back)
                    {
                        _picks.Add(id == Random ? null : id);
                    }
                    else if (_picks.Count == 0)
                    {
                        _rarity = null;
                    }
                    else
                    {
                        _picks.RemoveAt(_picks.Count - 1);
                    }
                });
            }

            /// <summary>The whole order, its price and the choice to pay, change the last quality, or walk away.</summary>
            private EventWindowPage ConfirmPage(ArtifactTypeTemplate type, ArtifactRarity rarity)
            {
                var price = _prices.Price(rarity, _picks.Count(pick => pick != null));
                var purse = Purse;
                var lines = _picks.Select(pick =>
                {
                    var roll = pick == null ? null : ArtifactService.CraftPool(type, rarity).FirstOrDefault(candidate => candidate.Stat == pick);
                    return "• " + (roll == null
                        ? Text("{=loa_craft_confirm_smith}A quality of the smith's choosing")
                        : Range(roll, rarity));
                });
                var body = new TextObject("{=loa_craft_confirm_body}The smith chalks the details onto a board and reads them back to you. \"A {RARITY} {TYPE}, with these qualities:\n\n{BONUSES}\n\nEach quality comes out somewhere in the range shown. {GOLD} denars, paid now. Shall I start?\"")
                    .SetTextVariable("RARITY", ArtifactTexts.RarityName(rarity).ToLower(CultureInfo.CurrentCulture))
                    .SetTextVariable("TYPE", TypeName(type).ToLower(CultureInfo.CurrentCulture))
                    .SetTextVariable("BONUSES", string.Join("\n", lines))
                    .SetTextVariable("GOLD", Gold(price)).ToString();
                var choices = new List<(string, string, string?, bool)>
                {
                    (Make, new TextObject("{=loa_craft_confirm_make}Have it made, and pay {GOLD} denars.").SetTextVariable("GOLD", Gold(price)).ToString(),
                        price > purse ? new TextObject("{=loa_craft_short}You have {GOLD} denars.").SetTextVariable("GOLD", Gold(purse)).ToString() : null,
                        price <= purse),
                    (Back, Text("{=loa_craft_confirm_back}Change the last quality."), null, true),
                    (Leave, Text("{=loa_craft_confirm_leave}Call off the order and leave."), null, true),
                };

                var page = ChoiceDilemma.Page(_context, Title, body, Art, choices, _ => { });
                return new EventWindowPage(page.Pending, page.Options, id => Confirm(page.Pending, type, rarity, id));
            }

            private EventOutcome? Confirm(PendingEvent page, ArtifactTypeTemplate type, ArtifactRarity rarity, string id)
            {
                if (id == Back)
                {
                    _picks.RemoveAt(_picks.Count - 1);
                    return null;
                }

                _done = true;
                if (id != Make)
                {
                    return null;
                }

                var result = _service.Craft(type.Id, rarity, _picks, _prices,
                    new TextObject("{=loa_craft_source}Made to order by the smith of {TOWN}").SetTextVariable("TOWN", Town).ToString());
                string text;
                if (result.Artifact is ArtifactInstance artifact)
                {
                    text = new TextObject("{=loa_craft_done}You count out {GOLD} denars. By evening the smith has finished the piece that was waiting on the rack. You collect {NAME}, a {RARITY} artifact, which you can equip from the camp screen's Artifacts tab.\n\n{BONUSES}")
                        .SetTextVariable("GOLD", Gold(result.Gold))
                        .SetTextVariable("NAME", _service.NameOf(artifact))
                        .SetTextVariable("RARITY", ArtifactTexts.RarityName(artifact.Rarity).ToLower(CultureInfo.CurrentCulture))
                        .SetTextVariable("BONUSES", CampTexts.BulletedEffects(artifact.Bonuses)).ToString();
                    LoaLog.Info(ArtifactService.SystemName, $"Crafted {artifact.Id} ({type.Id}, {ArtifactRarities.Name(rarity)}) for {result.Gold} denars");
                }
                else
                {
                    text = Text("{=loa_craft_failed}The smith pushes the order back across the bench. You'll need to bring the full price before any work can begin.");
                    LoaLog.Warn(ArtifactService.SystemName, $"Crafting a {ArtifactRarities.Name(rarity)} {type.Id} failed: {result.Failure}");
                }

                return new EventOutcome(page.Template.Id, id, result.Ok, false, text, Array.Empty<ScriptLine>(), page.Owner,
                    _context.HeroScopes.ToDictionary(p => p.Key, p => p.Value), _context.SettlementScopes.ToDictionary(p => p.Key, p => p.Value));
            }
        }
    }
}
