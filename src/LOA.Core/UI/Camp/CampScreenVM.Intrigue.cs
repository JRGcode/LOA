using System;
using System.Globalization;
using System.Linq;
using LOA.Adapters;
using LOA.Services;
using LOA.Services.Scripting;
using LOA.Systems.Intrigue;
using LOA.UI.Events;
using TaleWorlds.Core.ViewModelCollection.ImageIdentifiers;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace LOA.UI.Camp
{
    /// <summary>
    /// C21: the camp screen's Intrigue tab. On the left, the secrets the player knows and has not used, each with
    /// Expose (its OnExpose runs) and Hold it over them (they owe a favour of the secret's strength). On the right,
    /// the favours lords and notables owe, and how long leverage rests. Favours are called in by talking to the hero,
    /// so this tab only lists them. The rail button hides when intrigue is switched off.
    /// </summary>
    public sealed partial class CampScreenVM
    {
        private const int IntrigueTab = 7;

        private bool _intrigueOn;
        private string _intrigueText = string.Empty;
        private MBBindingList<CampSecretVM> _secrets = new MBBindingList<CampSecretVM>();
        private bool _hasSecrets;
        private MBBindingList<CampFavourVM> _favours = new MBBindingList<CampFavourVM>();
        private bool _hasFavours;

        // ---- Tab and fixed labels ----

        [DataSourceProperty] public bool IsIntrigueTab => _tab == IntrigueTab;
        [DataSourceProperty] public string IntrigueTabText => new TextObject("{=loa_camp_screen_tab_intrigue}Intrigue").ToString();
        [DataSourceProperty] public HintViewModel IntrigueTabHint => Hint(IntrigueTabText);
        [DataSourceProperty] public string IntrigueTabArt => CampArt.TabIntrigue;
        [DataSourceProperty] public string IntrigueHeaderText => new TextObject("{=loa_camp_screen_intrigue_header}Intrigue").ToString();
        [DataSourceProperty] public string SecretsHeaderText => new TextObject("{=loa_camp_screen_secrets_header}Secrets you know").ToString();
        [DataSourceProperty] public string FavoursHeaderText => new TextObject("{=loa_camp_screen_favours_header}Favours owed to you").ToString();
        [DataSourceProperty] public string NoSecretsText => new TextObject("{=loa_camp_screen_secrets_none}No secrets have come to your attention yet. A spymaster in camp can help uncover them.").ToString();
        [DataSourceProperty] public string NoFavoursText => new TextObject("{=loa_camp_screen_favours_none}Nobody owes you a favour yet. Help lords or notables with quests, or use what you know of their secrets as leverage.").ToString();
        [DataSourceProperty] public string IntrigueOffText => new TextObject("{=loa_camp_screen_intrigue_off}Intrigue is switched off in Mod Options.").ToString();

        public void ExecuteShowIntrigue() => ShowTab(IntrigueTab);

        // ---- Lists ----

        [DataSourceProperty] public bool IntrigueOn { get => _intrigueOn; set => Set(ref _intrigueOn, value, nameof(IntrigueOn)); }
        [DataSourceProperty] public string IntrigueText { get => _intrigueText; set => Set(ref _intrigueText, value, nameof(IntrigueText)); }
        [DataSourceProperty] public MBBindingList<CampSecretVM> Secrets { get => _secrets; set => Set(ref _secrets, value, nameof(Secrets)); }
        [DataSourceProperty] public bool HasSecrets { get => _hasSecrets; set => Set(ref _hasSecrets, value, nameof(HasSecrets)); }
        [DataSourceProperty] public MBBindingList<CampFavourVM> Favours { get => _favours; set => Set(ref _favours, value, nameof(Favours)); }
        [DataSourceProperty] public bool HasFavours { get => _hasFavours; set => Set(ref _hasFavours, value, nameof(HasFavours)); }

        private void RaiseIntrigueTab() => OnPropertyChanged(nameof(IsIntrigueTab));

        private void RefreshIntrigue()
        {
            var intrigue = LoaServices.IntrigueOrNull;
            IntrigueOn = intrigue?.IsEnabled == true;
            var secrets = new MBBindingList<CampSecretVM>();
            var favours = new MBBindingList<CampFavourVM>();
            if (intrigue != null)
            {
                var blocked = PersonalBlocked;
                foreach (var record in intrigue.State.Secrets.Values
                    .Where(r => r.Known && !r.Used && r.SecretId != null)
                    .OrderBy(r => NameOf(r.HeroId), StringComparer.CurrentCulture))
                {
                    var secret = intrigue.FindSecret(record.SecretId);
                    if (secret != null)
                    {
                        secrets.Add(new CampSecretVM(this, intrigue, record.HeroId, secret, blocked));
                    }
                }

                foreach (var favour in intrigue.State.Favours.Values.Where(f => !intrigue.IsExpired(f)).OrderBy(f => NameOf(f.HeroId), StringComparer.CurrentCulture))
                {
                    favours.Add(new CampFavourVM(favour, intrigue));
                }
            }

            Secrets = secrets;
            HasSecrets = secrets.Count > 0;
            Favours = favours;
            HasFavours = favours.Count > 0;
            IntrigueText = new TextObject("{=loa_camp_screen_intrigue_text}{SECRETS} secret(s) known, {FAVOURS} favour(s) owed. Call in a favour by talking to whoever owes it.")
                .SetTextVariable("SECRETS", secrets.Count)
                .SetTextVariable("FAVOURS", favours.Count).ToString();
        }

        internal static string NameOf(string heroId) => LoaServices.PartyHeroes?.NameOf(heroId) ?? heroId;

        /// <summary>Exposes a secret or holds it over its keeper from its row, then rebuilds the screen.</summary>
        internal void UseSecret(string heroId, bool expose)
        {
            ActPersonal(() =>
            {
                var intrigue = LoaServices.Intrigue;
                var done = expose ? intrigue.Expose(heroId, out var reason) : intrigue.MakeFavour(heroId, out reason);
                if (!done)
                {
                    LoaLog.Info(IntrigueService.SystemName, $"Could not {(expose ? "expose" : "hold")} {heroId}'s secret: {reason}");
                }
            });
        }
    }

    /// <summary>One known secret: whose it is, what it is, and its Expose and Hold buttons.</summary>
    public sealed class CampSecretVM : LoaViewModel
    {
        private readonly CampScreenVM _screen;
        private readonly string _heroId;

        internal CampSecretVM(CampScreenVM screen, IntrigueService intrigue, string heroId, LOA.Services.Content.SecretTemplate secret, string? blocked)
        {
            _screen = screen;
            _heroId = heroId;
            var code = CampaignPartyHeroes.CodeOf(heroId);
            Image = code == null ? null : new CharacterImageIdentifierVM(code);
            NameText = CampScreenVM.NameOf(heroId);
            SecretNameText = new TextObject(secret.Name).ToString();
            SecretText = new TextObject(secret.Text).SetTextVariable("TARGET", NameText).ToString();
            CanAct = blocked == null;
            ExposeText = new TextObject("{=loa_camp_screen_secret_expose}Expose").ToString();
            var lines = ScriptDescriber.Effects(secret.OnExpose, intrigue.TargetContext("loa:intrigue:" + secret.Id, heroId));
            ExposeHint = Hint(blocked ?? new TextObject("{=loa_camp_screen_secret_expose_tip}Reveal the secret publicly. {EFFECTS}")
                .SetTextVariable("EFFECTS", lines.Count == 0 ? ScriptLineText.NothingHappens : ScriptLineText.RenderAll(lines, null, coloured: false)).ToString());
            HoldText = new TextObject("{=loa_camp_screen_secret_hold}Hold it over them").ToString();
            HoldHint = Hint(blocked ?? (secret.StrongFavour
                ? new TextObject("{=loa_camp_screen_secret_hold_major}Keep the secret quiet in return for a major favour from {HERO}. You can make larger requests and call this favour in again every {DAYS} days.")
                    .SetTextVariable("HERO", NameText).SetTextVariable("DAYS", IntrigueService.StrongFavourRestDays.ToString("0", CultureInfo.InvariantCulture)).ToString()
                : new TextObject("{=loa_camp_screen_secret_hold_minor_expires}Offer your silence in exchange for one minor favour from {HERO}. You have {DAYS} days to call it in.")
                    .SetTextVariable("HERO", NameText).SetTextVariable("DAYS", IntrigueService.MinorFavourDays).ToString()));
        }

        [DataSourceProperty] public CharacterImageIdentifierVM? Image { get; }
        [DataSourceProperty] public bool HasImage => Image != null;
        [DataSourceProperty] public string NameText { get; }
        [DataSourceProperty] public string SecretNameText { get; }
        [DataSourceProperty] public string SecretText { get; }
        [DataSourceProperty] public bool CanAct { get; }
        [DataSourceProperty] public string ExposeText { get; }
        [DataSourceProperty] public HintViewModel ExposeHint { get; }
        [DataSourceProperty] public string HoldText { get; }
        [DataSourceProperty] public HintViewModel HoldHint { get; }

        public void ExecuteExpose() => _screen.UseSecret(_heroId, true);

        public void ExecuteHold() => _screen.UseSecret(_heroId, false);
    }

    /// <summary>One favour owed: who owes it, weak or leverage, and whether it can be called in now.</summary>
    public sealed class CampFavourVM : LoaViewModel
    {
        private readonly string _heroId;

        internal CampFavourVM(FavourRecord favour, IntrigueService intrigue)
        {
            _heroId = favour.HeroId;
            PortraitHint = Hint(new TextObject("{=loa_camp_screen_favour_encyclopedia}Open their encyclopedia page, to find them.").ToString());
            var code = CampaignPartyHeroes.CodeOf(favour.HeroId);
            Image = code == null ? null : new CharacterImageIdentifierVM(code);
            NameText = CampScreenVM.NameOf(favour.HeroId);
            PlaceText = CampaignPartyHeroes.LastKnownPlaceOf(favour.HeroId) ?? string.Empty;
            KindText = favour.Strong
                ? new TextObject("{=loa_camp_screen_favour_major}Major favour").ToString()
                : new TextObject("{=loa_camp_screen_favour_minor}Minor favour").ToString();
            var rest = intrigue.RestDays(favour);
            IsReady = rest == 0;
            HasExpiry = !favour.Strong;
            var daysLeft = intrigue.DaysUntilExpiry(favour);
            DaysLeftText = HasExpiry ? new TextObject("{=loa_camp_screen_favour_days_left}{DAYS} {?SINGULAR}day{?}days{\\?} left")
                .SetTextVariable("DAYS", daysLeft).SetTextVariable("SINGULAR", daysLeft == 1 ? 1 : 0).ToString() : string.Empty;
            StatusText = IsReady
                ? new TextObject("{=loa_camp_screen_favour_ready}Ready to call in").ToString()
                : new TextObject("{=loa_camp_screen_favour_resting}Resting: {DAYS} day(s)").SetTextVariable("DAYS", rest).ToString();
            RowHint = Hint(favour.Strong
                ? new TextObject("{=loa_camp_screen_favour_strong_tip}Never spent: after each use it rests {DAYS} days. Talk to them to call it in.")
                    .SetTextVariable("DAYS", IntrigueService.StrongFavourRestDays.ToString("0", CultureInfo.InvariantCulture)).ToString()
                : new TextObject("{=loa_camp_screen_favour_weak_expiry_tip}Talk to them to call it in before it expires.").ToString());
        }

        [DataSourceProperty] public CharacterImageIdentifierVM? Image { get; }
        [DataSourceProperty] public bool HasImage => Image != null;
        [DataSourceProperty] public string NameText { get; }
        [DataSourceProperty] public string KindText { get; }
        /// <summary>The settlement they were last known to be at or near; empty if unknown.</summary>
        [DataSourceProperty] public string PlaceText { get; }
        [DataSourceProperty] public bool HasPlace => PlaceText.Length > 0;
        [DataSourceProperty] public bool IsReady { get; }
        [DataSourceProperty] public string StatusText { get; }
        [DataSourceProperty] public bool HasExpiry { get; }
        [DataSourceProperty] public string DaysLeftText { get; }
        [DataSourceProperty] public HintViewModel RowHint { get; }
        [DataSourceProperty] public HintViewModel PortraitHint { get; }

        /// <summary>The portrait is a button over the row's hint, so it shows its own hint.</summary>
        public void ExecuteBeginPortraitHint() => PortraitHint.ExecuteBeginHint();

        public void ExecuteEndPortraitHint() => PortraitHint.ExecuteEndHint();

        /// <summary>Batch 3: a click on the portrait opens the hero's encyclopedia page.</summary>
        public void ExecuteOpenEncyclopedia()
        {
            try
            {
                if (!CampaignPartyHeroes.OpenEncyclopedia(_heroId))
                {
                    LoaLog.Warn("Intrigue", $"No encyclopedia page for {_heroId}");
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error("Intrigue", $"Could not open the encyclopedia for {_heroId}", ex);
            }
        }
    }
}
