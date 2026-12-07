using System;
using System.Collections.Generic;
using LOA.Services.Scripting;

namespace LOA.Systems.Decisions
{
    public sealed class PetState
    {
        public string Kind { get; private set; } = string.Empty;
        public string Name { get; private set; } = string.Empty;
        public bool Missing { get; private set; }

        public bool Is(string value) => value switch
        {
            "none" => Kind.Length == 0,
            "dog_missing" => Kind == "dog" && Missing,
            _ => Kind == value && !Missing,
        };

        public bool Adopt(string kind, string input)
        {
            var name = input.Trim();
            if (!Is("none") || (kind != "dog" && kind != "cat") || name.Length == 0 || name.Length > 32
                || name.IndexOfAny(new[] { '{', '}', '<', '>' }) >= 0 || System.Linq.Enumerable.Any(name, char.IsControl))
            {
                return false;
            }

            Kind = kind;
            Name = name;
            return true;
        }

        public bool ChangeDogState(string action)
        {
            if (action == "missing" && Is("dog"))
            {
                Missing = true;
                return true;
            }

            if (!Is("dog_missing"))
            {
                return false;
            }

            if (action == "leave")
            {
                Kind = string.Empty;
                Name = string.Empty;
            }

            Missing = false;
            return true;
        }

        public List<string> Save() => new List<string> { Kind, Name, Missing ? "1" : "0" };

        public void Load(IReadOnlyList<string>? lines)
        {
            Kind = Name = string.Empty;
            Missing = false;
            if (lines?.Count == 3 && Adopt(lines[0], lines[1]))
            {
                Missing = Kind == "dog" && lines[2] == "1";
            }
        }
    }

    [LoaCondition("pet_state")]
    public sealed class PetStateCondition : ICondition, IDescribedScript
    {
        private readonly string _value;

        public PetStateCondition(ScriptArgs args)
        {
            _value = args.Require("value");
            if (_value != "none" && _value != "cat" && _value != "dog" && _value != "dog_missing" && _value != "adopt")
            {
                args.Error("value must be none, cat, dog, dog_missing or adopt");
            }
        }

        public ConditionResult Evaluate(ScriptContext context) => ConditionResult.Of(_value == "adopt"
            ? context.Pet?.Is("none") == true && context.PlayerParty?.SettlementKind == "town" && context.OpenPetAdoption != null
            : context.Pet?.Is(_value) == true, "the pet's state does not match");

        public ScriptLine Describe(ScriptContext context) => new ScriptLine("{=loa_pet_adopt_town}Visit a town while you have no pet", false);
    }

    [LoaEffect("pet_action")]
    public sealed class PetActionEffect : IEffect, IDescribedScript
    {
        private readonly string _action;

        public PetActionEffect(ScriptArgs args)
        {
            _action = args.Require("value");
            if (_action != "adopt" && _action != "missing" && _action != "return" && _action != "leave")
            {
                args.Error("value must be adopt, missing, return or leave");
            }
        }

        public EffectResult Apply(ScriptContext context)
        {
            var applied = _action == "adopt"
                ? context.OpenPetAdoption?.Invoke(context) == true
                : context.Pet?.ChangeDogState(_action) == true;
            return applied ? EffectResult.Done(_action) : EffectResult.Skipped("the pet action is not available");
        }

        public ScriptLine Describe(ScriptContext context) => _action switch
        {
            "adopt" => new ScriptLine("{=loa_pet_adopt_effect}Choose and name a cat or dog", true),
            "missing" => new ScriptLine("{=loa_pet_missing_effect}Your dog remains missing until it finds its way back", false),
            "return" => new ScriptLine("{=loa_pet_return_effect}Reunite with your dog", true),
            _ => new ScriptLine("{=loa_pet_leave_effect}Lose your dog", false),
        };
    }

    [LoaEffect("heal_player")]
    public sealed class HealPlayerEffect : IEffect, IDescribedScript
    {
        private readonly int _amount;

        public HealPlayerEffect(ScriptArgs args)
        {
            _amount = args.OptionalInt("value") ?? 0;
            if (_amount <= 0)
            {
                args.Error("value must be positive");
            }
        }

        public EffectResult Apply(ScriptContext context)
        {
            var healed = context.HealPlayer?.Invoke(_amount) ?? 0;
            return healed > 0 ? EffectResult.Done($"restored {healed} hit points") : EffectResult.Skipped("the player is uninjured");
        }

        public ScriptLine Describe(ScriptContext context) => new ScriptLine("{=loa_heal_player_effect}Restore up to {HP} hit points", true, ("HP", _amount.ToString()));
    }
}
