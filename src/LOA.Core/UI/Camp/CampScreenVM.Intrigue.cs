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
        [DataSourceProperty] public string NoSecretsText => new TextObject("{=loa_camp_screen_secrets_none}You know no one's secrets. A spymaster in your camp will turn them up.").ToString();
        [DataSourceProperty] public string NoFavoursText => new TextObject("{=loa_camp_screen_favours_none}No one owes you a favour. Do quests for lords and notables, or hold a secret over them.").ToString();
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

                foreach (var favour in intrigue.State.Favours.Values.OrderBy(f => NameOf(f.HeroId), StringComparer.CurrentCulture))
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
            ExposeHint = Hint(blocked ?? new TextObject("{=loa_camp_screen_secret_expose_tip}Make it public. {EFFECTS}")
                .SetTextVariable("EFFECTS", lines.Count == 0 ? ScriptLineText.NothingHappens : ScriptLineText.RenderAll(lines, null, coloured: false)).ToString());
            HoldText = new TextObject("{=loa_camp_screen_secret_hold}Hold it over them").ToString();
            HoldHint = Hint(blocked ?? (secret.StrongFavour
                ? new TextObject("{=loa_camp_screen_secret_hold_strong}Keep quiet, for a price: you gain leverage over {HERO}, a favour you can call in again every {DAYS} days.")
                    .SetTextVariable("HERO", NameText).SetTextVariable("DAYS", IntrigueService.StrongFavourRestDays.ToString("0", CultureInfo.InvariantCulture)).ToString()
                : new TextObject("{=loa_camp_screen_secret_hold_weak}Keep quiet, for a price: {HERO} owes you a favour, called in once.")
                    .SetTextVariable("HERO", NameText).ToString()));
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
        internal CampFavourVM(FavourRecord favour, IntrigueService intrigue)
        {
            var code = CampaignPartyHeroes.CodeOf(favour.HeroId);
            Image = code == null ? null : new CharacterImageIdentifierVM(code);
            NameText = CampScreenVM.NameOf(favour.HeroId);
            KindText = favour.Strong
                ? new TextObject("{=loa_camp_screen_favour_strong}Leverage").ToString()
                : new TextObject("{=loa_camp_screen_favour_weak}A favour").ToString();
            var rest = intrigue.RestDays(favour);
            IsReady = rest == 0;
            StatusText = IsReady
                ? new TextObject("{=loa_camp_screen_favour_ready}Ready to call in").ToString()
                : new TextObject("{=loa_camp_screen_favour_resting}Resting: {DAYS} day(s)").SetTextVariable("DAYS", rest).ToString();
            RowHint = Hint(favour.Strong
                ? new TextObject("{=loa_camp_screen_favour_strong_tip}Never spent: after each use it rests {DAYS} days. Talk to them to call it in.")
                    .SetTextVariable("DAYS", IntrigueService.StrongFavourRestDays.ToString("0", CultureInfo.InvariantCulture)).ToString()
                : new TextObject("{=loa_camp_screen_favour_weak_tip}Spent when used. Talk to them to call it in.").ToString());
        }

        [DataSourceProperty] public CharacterImageIdentifierVM? Image { get; }
        [DataSourceProperty] public bool HasImage => Image != null;
        [DataSourceProperty] public string NameText { get; }
        [DataSourceProperty] public string KindText { get; }
        [DataSourceProperty] public bool IsReady { get; }
        [DataSourceProperty] public string StatusText { get; }
        [DataSourceProperty] public HintViewModel RowHint { get; }
    }
}
