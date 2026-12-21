#if !GAME_1_4
using System;
using System.Collections.Generic;
using HarmonyLib;
using LOA.Services;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Incidents;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Localization;

namespace LOA.Integration.Patches
{
    /// <summary>
    /// While bands shape the player's party (an adventurer clan with Bands on), vanilla's map incidents must not kill,
    /// add, remove, upgrade or demote the party's troops: the bands own those numbers and tiers. The incidents
    /// themselves stay as they are, with the same options, conditions and hints; only these troop effects do nothing,
    /// and the result screen says the bands held instead.
    /// Why a patch: an incident's effects are closures built by the static factories of CampaignIncidentEffects and
    /// run straight from Incident.InvokeOption. No campaign model computes them and no campaign event fires before
    /// they change the roster, so nothing else can stop them. Each postfix only replaces the factory's result with an
    /// IncidentEffect that keeps the original's condition, hint and chance and runs the original consequence when the
    /// bands don't shape the party; no original method is skipped.
    /// Checked against refs/1.5.7 TaleWorlds.CampaignSystem/TaleWorlds.CampaignSystem.Incidents/IncidentEffect.cs
    /// (private _consequence and _hint, ChanceToOccur, WithChance), CampaignIncidentEffects.cs (the factories below)
    /// and TaleWorlds.CampaignSystem.CampaignBehaviors/IncidentsCampaignBehaviour.cs (its Custom effects never change
    /// the player's member roster; Group and Select run the wrapped inner effects). Wound and heal effects, prisoner
    /// effects and troop XP are left alone: they change no troop's number or tier.
    /// </summary>
    internal static class IncidentTroopEffectsPatch
    {
        private const string SystemName = "Bands";
        private static AccessTools.FieldRef<IncidentEffect, Func<List<TextObject>>>? _consequence;
        private static AccessTools.FieldRef<IncidentEffect, Func<IncidentEffect, IncidentHint>>? _hint;
        private static bool _loggedFailure;

        /// <summary>The CampaignIncidentEffects factories whose effects change the main party's troop numbers or tiers.</summary>
        internal static readonly (string Name, Type[] Parameters)[] Targets =
        {
            ("KillTroopsRandomlyOrderedByTier", new[] { typeof(Func<TroopRosterElement, bool>), typeof(Func<int>) }),
            ("KillTroopsRandomly", new[] { typeof(Func<TroopRosterElement, bool>), typeof(Func<int>), typeof(bool) }),
            ("KillTroopsRandomlyByChance", new[] { typeof(float) }),
            ("KillTroop", new[] { typeof(Func<CharacterObject>), typeof(int) }),
            ("ChangeTroopAmount", new[] { typeof(Func<CharacterObject>), typeof(int), typeof(Func<IncidentEffect, IncidentHint>), typeof(Func<List<TextObject>>) }),
            ("UpgradeTroop", new[] { typeof(Func<CharacterObject>), typeof(Func<CharacterObject, bool>), typeof(int), typeof(Func<long>) }),
            ("UpgradeTroop", new[] { typeof(Func<CharacterObject>), typeof(Func<CharacterObject>), typeof(int), typeof(Func<long>) }),
            ("DemoteTroopsRandomlyWithPredicate", new[] { typeof(Func<TroopRosterElement, bool>), typeof(Func<CharacterObject, bool>), typeof(int), typeof(bool) }),
            // These wound and may kill. Holding the whole effect is the plain reading of "troops are unchanged".
            ("WoundTroopsRandomlyWithChanceOfDeath", new[] { typeof(float), typeof(float) }),
            ("WoundTroopsRandomlyWithChanceOfDeath", new[] { typeof(int), typeof(float) }),
        };

        public static void Apply(Harmony harmony)
        {
            if (!Bind(out var problem))
            {
                LoaLog.Warn(SystemName, $"IncidentEffect's fields are not as expected in this game version; incidents can change band troops ({problem})");
                return;
            }

            var patched = 0;
            foreach (var (name, parameters) in Targets)
            {
                var target = AccessTools.Method(typeof(CampaignIncidentEffects), name, parameters);
                if (LoaPatches.TryPostfix(harmony, SystemName, target, $"CampaignIncidentEffects.{name}({parameters.Length} args)", typeof(IncidentTroopEffectsPatch), nameof(Postfix)))
                {
                    patched++;
                }
            }

            LoaLog.Info(SystemName, $"Incident troop effects held while bands shape the party: {patched} of {Targets.Length} patched");
        }

        public static void Postfix(ref IncidentEffect __result)
        {
            var original = __result;
            if (original == null || _consequence == null || _hint == null)
            {
                return;
            }

            try
            {
                __result = Wrap(original, Upkeep.BandsShapePlayer);
            }
            catch (Exception ex)
            {
                if (!_loggedFailure)
                {
                    _loggedFailure = true;
                    LoaLog.Error(SystemName, "Failed to guard an incident's troop effect; it runs as vanilla wrote it", ex);
                }
            }
        }

        /// <summary>Reads IncidentEffect's private delegates. False, with the reason, if this game version lacks them.</summary>
        internal static bool Bind(out string? problem)
        {
            problem = null;
            try
            {
                _consequence ??= AccessTools.FieldRefAccess<IncidentEffect, Func<List<TextObject>>>("_consequence");
                _hint ??= AccessTools.FieldRefAccess<IncidentEffect, Func<IncidentEffect, IncidentHint>>("_hint");
                return true;
            }
            catch (Exception ex)
            {
                problem = ex.Message;
                return false;
            }
        }

        /// <summary>
        /// The same effect, with its consequence skipped while <paramref name="held"/> is true. Its condition, hint and
        /// chance are the original's. The hint is called with the new effect, so a later WithChance on it still shows in
        /// the hint's text. Needs <see cref="Bind"/> first.
        /// </summary>
        internal static IncidentEffect Wrap(IncidentEffect original, Func<bool> held)
        {
            var consequence = _consequence!(original);
            var hint = _hint!(original);
            return new IncidentEffect(original.Condition, () => IncidentTroopGuard.Run(held, consequence, HeldLine), hint)
                .WithChance(original.ChanceToOccur);
        }

        private static TextObject HeldLine() =>
            new TextObject("{=loa_incident_bands_hold}Your bands hold their ranks: the company's troops are unchanged.");
    }
}
#endif
