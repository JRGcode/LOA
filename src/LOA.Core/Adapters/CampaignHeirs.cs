using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Systems.Succession;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Core.ImageIdentifiers;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace LOA.Adapters
{
    /// <summary>
    /// The game behind the heir rules (batch 6). Checked against refs/1.5.7:
    /// - Clan.cs GetHeirApparents (who the game lets inherit: not wanderers, notables, the disabled, the unspawned or
    ///   the young) and Heroes (family and companions).
    /// - Hero.cs (CompanionOf, Clan, SetNewOccupation, IsWanderer, Spouse, Father, Mother, Children, Siblings, Age).
    /// - CompanionRolesCampaignBehavior.ClanNameSelectionIsDone, vanilla's companion-to-lord step:
    ///   RemoveCompanionAction.ApplyByByTurningToLord then SetNewOccupation(Occupation.Lord), which keeps them in the party.
    /// - PartyRolesCampaignBehavior, which drops a removed companion's party roles, so they are put back
    ///   (MobileParty.GetHeroPartyRoles, SetPartyScout and the rest).
    /// - GameMenuOverlay and TeleportHeroAction (LeaveSettlementAction.ApplyForCharacterOnly, then
    ///   AddHeroToPartyAction.Apply) for bringing a hero into the player's party.
    /// - MultiSelectionInquiryData, InquiryElement and CharacterImageIdentifier for the picker, as AlleyHelper uses them.
    /// </summary>
    internal sealed class CampaignHeirs : IHeirWorld
    {
        private const string SystemName = SuccessionService.SystemName;

        public string? PlayerHeroId => Campaign.Current == null ? null : Hero.MainHero?.StringId;

        public IReadOnlyList<HeirCandidate> Heroes()
        {
            var list = new List<HeirCandidate>();
            var clan = Campaign.Current == null ? null : Clan.PlayerClan;
            var player = Hero.MainHero;
            if (clan == null || player == null)
            {
                return list;
            }

            var comesOfAge = Campaign.Current!.Models.AgeModel.HeroComesOfAge;
            foreach (var hero in clan.Heroes.Concat(clan.Companions).Distinct())
            {
                if (hero == null || hero == player || !hero.IsAlive || hero.IsNotSpawned || hero.IsNotable
                    || hero.DeathMark != KillCharacterAction.KillCharacterActionDetail.None)
                {
                    continue;
                }

                var party = hero.PartyBelongedTo;
                list.Add(new HeirCandidate(hero.StringId, hero.Name?.ToString() ?? hero.StringId, RelationOf(hero, player), (int)hero.Age, hero.Age >= comesOfAge)
                {
                    IsDisabled = hero.IsDisabled,
                    IsPrisoner = hero.IsPrisoner,
                    InMainParty = party != null && party == MobileParty.MainParty,
                    LeadsParty = party != null && party != MobileParty.MainParty && (party.LeaderHero == hero || party.IsCaravan),
                });
            }

            return list;
        }

        public bool MakeKin(string heroId, out string reason)
        {
            try
            {
                var clan = Clan.PlayerClan;
                var hero = Find(heroId);
                if (hero == null || clan == null)
                {
                    reason = $"no hero {heroId}";
                    return false;
                }

                var party = hero.PartyBelongedTo;
                var roles = party?.GetHeroPartyRoles(hero) ?? new List<PartyRole>();
                if (hero.CompanionOf != null)
                {
                    TurnToLord(hero.CompanionOf, hero);
                }

                if (hero.IsWanderer)
                {
                    hero.SetNewOccupation(Occupation.Lord);
                }

                hero.Clan = clan;
                if (party != null && hero.PartyBelongedTo == party)
                {
                    foreach (var role in roles)
                    {
                        SetRole(party, role, hero);
                    }
                }

                reason = string.Empty;
                return true;
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, $"Failed to bring {heroId} into the family", ex);
                reason = ex.Message;
                return false;
            }
        }

        /// <summary>
        /// RemoveCompanionAction.ApplyByByTurningToLord, safely. The action clears the companion first and then tells
        /// the game; the game's own notification (DefaultNotificationsCampaignBehavior.OnCompanionRemoved) reads the
        /// player's kingdom, which is null for an independent clan, and throws. Left alone that strands the hero: no longer
        /// a companion, not yet a lord, no clan. The companion is already removed when it throws, so the caller goes on.
        /// </summary>
        internal static void TurnToLord(Clan clan, Hero hero)
        {
            try
            {
                RemoveCompanionAction.ApplyByByTurningToLord(clan, hero);
            }
            catch (Exception ex) when (hero.CompanionOf == null)
            {
                LoaLog.Warn(SystemName, $"The game's notification for {hero.StringId} turning to lord failed ({ex.GetType().Name}); carrying on");
            }
        }

        /// <summary>
        /// Puts back a companion an earlier build stranded (see <see cref="TurnToLord"/>): a wanderer in the player's party
        /// with no clan and no companion of. They are made the clan's companion again, so they show in the clan screen and
        /// talk to the player again. Returns how many were restored.
        /// </summary>
        internal static int RepairStrandedCompanions()
        {
            var party = MobileParty.MainParty;
            var clan = Clan.PlayerClan;
            if (party == null || clan == null)
            {
                return 0;
            }

            var fixedCount = 0;
            foreach (var element in party.MemberRoster.GetTroopRoster().ToList())
            {
                var hero = element.Character?.HeroObject;
                if (hero == null || hero == Hero.MainHero || !hero.IsWanderer || hero.CompanionOf != null || hero.Clan != null || hero.IsPrisoner)
                {
                    continue;
                }

                AddCompanionAction.Apply(clan, hero);
                fixedCount++;
                LoaLog.Info(SystemName, $"Restored {hero.StringId} as a companion of the clan");
            }

            return fixedCount;
        }

        public bool JoinMainParty(string heroId, out string reason)
        {
            try
            {
                var hero = Find(heroId);
                var main = MobileParty.MainParty;
                if (hero == null || main == null)
                {
                    reason = $"no hero {heroId}";
                    return false;
                }

                if (!main.IsActive)
                {
                    reason = "the party is not on the map";
                    return false;
                }

                if (hero.PartyBelongedTo == null && hero.CurrentSettlement != null)
                {
                    LeaveSettlementAction.ApplyForCharacterOnly(hero);
                }

                if (!hero.IsActive)
                {
                    hero.ChangeState(Hero.CharacterStates.Active);
                }

                AddHeroToPartyAction.Apply(hero, main, false);
                reason = string.Empty;
                return hero.PartyBelongedTo == main;
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, $"Failed to bring {heroId} into the party", ex);
                reason = ex.Message;
                return false;
            }
        }

        public void AskForHeir(IReadOnlyList<HeirCandidate> choices, string? named, Action<string> chosen)
        {
            try
            {
                var elements = new List<InquiryElement>();
                foreach (var choice in choices)
                {
                    var hero = Find(choice.Id);
                    if (hero == null)
                    {
                        continue;
                    }

                    var title = new TextObject("{=loa_heir_pick_line}{NAME}, {RELATION}, {AGE}");
                    title.SetTextVariable("NAME", hero.Name);
                    title.SetTextVariable("RELATION", RelationText(choice.Relation));
                    title.SetTextVariable("AGE", choice.Age);
                    var hint = choice.IsCompanion
                        ? new TextObject("{=loa_heir_pick_companion}Named heir, this companion swears into your family and will no longer count as a companion.")
                        : choice.IsPrisoner
                            ? new TextObject("{=loa_heir_pick_prisoner}A prisoner now. A captive heir can't reach your camp should you fall.")
                            : choice.LeadsParty
                                ? new TextObject("{=loa_heir_pick_leads}Leads a party of their own. Should you fall, you would play on with that party, not your camp.")
                                : new TextObject("{=loa_heir_pick_family}Should you fall, they join your company and take it up as it stands.");
                    var label = choice.Id == named
                        ? new TextObject("{=loa_heir_pick_current}{LINE} (your heir)").SetTextVariable("LINE", title)
                        : title;
                    elements.Add(new InquiryElement(choice.Id, label.ToString(), new CharacterImageIdentifier(CharacterCode.CreateFrom(hero.CharacterObject)), true, hint.ToString()));
                }

                if (elements.Count == 0)
                {
                    return;
                }

                var data = new MultiSelectionInquiryData(
                    new TextObject("{=loa_heir_pick_title}Name your heir").ToString(),
                    new TextObject("{=loa_heir_pick_text}Who takes up the company if you fall? Your heir inherits your camp, your bands and your men as they stand.").ToString(),
                    elements, true, 1, 1,
                    GameTexts.FindText("str_done").ToString(), GameTexts.FindText("str_cancel").ToString(),
                    picked =>
                    {
                        try
                        {
                            if (picked != null && picked.Count > 0 && picked[0].Identifier is string id)
                            {
                                chosen(id);
                            }
                        }
                        catch (Exception ex)
                        {
                            LoaLog.Error(SystemName, "Failed to name the chosen heir", ex);
                        }
                    },
                    null);
                MBInformationManager.ShowMultiSelectionInquiry(data);
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to show the heir picker", ex);
            }
        }

        private static Hero? Find(string heroId) => Hero.FindFirst(h => h.StringId == heroId);

        private static HeirRelation RelationOf(Hero hero, Hero player)
        {
            if (hero.CompanionOf != null && hero.IsWanderer)
            {
                return HeirRelation.Companion;
            }

            if (player.Spouse == hero)
            {
                return HeirRelation.Spouse;
            }

            if (hero.Father == player || hero.Mother == player)
            {
                return HeirRelation.Child;
            }

            if (player.Father == hero || player.Mother == hero)
            {
                return HeirRelation.Parent;
            }

            if (player.Siblings.Contains(hero))
            {
                return HeirRelation.Sibling;
            }

            return hero.CompanionOf != null ? HeirRelation.Companion : HeirRelation.Kin;
        }

        private static TextObject RelationText(HeirRelation relation) => relation switch
        {
            HeirRelation.Spouse => new TextObject("{=loa_heir_rel_spouse}your spouse"),
            HeirRelation.Child => new TextObject("{=loa_heir_rel_child}your child"),
            HeirRelation.Sibling => new TextObject("{=loa_heir_rel_sibling}your sibling"),
            HeirRelation.Parent => new TextObject("{=loa_heir_rel_parent}your parent"),
            HeirRelation.Companion => new TextObject("{=loa_heir_rel_companion}companion"),
            _ => new TextObject("{=loa_heir_rel_kin}kin"),
        };

        private static void SetRole(MobileParty party, PartyRole role, Hero hero)
        {
            switch (role)
            {
                case PartyRole.Scout: party.SetPartyScout(hero); break;
                case PartyRole.Quartermaster: party.SetPartyQuartermaster(hero); break;
                case PartyRole.Engineer: party.SetPartyEngineer(hero); break;
                case PartyRole.Surgeon: party.SetPartySurgeon(hero); break;
            }
        }
    }
}
