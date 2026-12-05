using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;

namespace LOA.Adapters
{
    /// <summary>
    /// Batch 6: keeps the game's cached party size limit honest. Checked against refs/1.5.7
    /// TaleWorlds.CampaignSystem.Party/PartyBase.cs (PartySizeLimit caches the model's answer until
    /// MemberRoster.VersionNo changes), TaleWorlds.CampaignSystem.Roster/TroopRoster.cs (public UpdateVersion) and
    /// GameComponents/DefaultPartyDesertionModel.cs (desertion reads PartyBase.PartySizeLimit). A limit read while a
    /// save loads, before LOA is ready, stays cached at vanilla's number until the roster changes, so troops desert
    /// and the map bar's troop count shows red though LOA's limit fits the party.
    /// </summary>
    internal static class PartySizeCache
    {
        /// <summary>
        /// Asks the size model for the party's limit now and, if the cached one differs, bumps the roster's version so
        /// the next read recomputes it. Returns true when it was stale.
        /// </summary>
        public static bool Refresh(MobileParty? party, out int cached, out int fresh)
        {
            cached = 0;
            fresh = 0;
            var model = Campaign.Current?.Models?.PartySizeLimitModel;
            if (party?.Party == null || model == null)
            {
                return false;
            }

            cached = party.Party.PartySizeLimit;
            fresh = (int)model.GetPartyMemberSizeLimit(party.Party, party.IsCurrentlyAtSea).ResultNumber;
            if (fresh == cached)
            {
                return false;
            }

            party.MemberRoster.UpdateVersion();
            return true;
        }
    }
}
