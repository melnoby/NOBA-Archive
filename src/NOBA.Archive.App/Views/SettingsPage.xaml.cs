using Microsoft.UI.Xaml.Controls;
using NOBA.Archive.Infrastructure.Settings;
using NOBA.Archive.Presentation.Bidi;
using NOBA.Archive.Presentation.ViewModels;

namespace NOBA.Archive.App.Views;

/// <summary>The user's supported language and appearance choices.</summary>
public sealed partial class SettingsPage : UserControl
{
    private ShellViewModel? _shell;
    private bool _synchronizing;
    private string? _nativeLibraryWarning;

    public event Action<AppTheme>? ThemePreferenceChanged;

    public SettingsPage() => InitializeComponent();

    public void Bind(ShellViewModel shell)
    {
        ArgumentNullException.ThrowIfNull(shell);
        _shell = shell;
    }

    public void SetNativeLibraryWarning(string? warning) => _nativeLibraryWarning = warning;

    public void ApplyLanguage(ShellViewModel shell, AppTheme theme)
    {
        ArgumentNullException.ThrowIfNull(shell);
        _shell = shell;

        PageTitle.Text = shell.Text.SettingsTitle;
        PageDescription.Text = shell.Text.SettingsDescription;
        NativeLibraryNotice.Text = _nativeLibraryWarning is null
            ? string.Empty
            : shell.Text.SettingsNativeLibraryWarning + Environment.NewLine + _nativeLibraryWarning;
        NativeLibraryNotice.Visibility = _nativeLibraryWarning is null
            ? Microsoft.UI.Xaml.Visibility.Collapsed
            : Microsoft.UI.Xaml.Visibility.Visible;
        LanguageBox.Header = shell.Text.SettingsLanguage;
        ThemeBox.Header = shell.Text.SettingsTheme;

        _synchronizing = true;
        try
        {
            LanguageBox.Items.Clear();
            foreach (var language in UiLanguage.Supported)
            {
                LanguageBox.Items.Add(language.NativeName);
            }

            LanguageBox.SelectedIndex = IndexOfLanguage(shell.Language);
            ThemeBox.Items.Clear();
            ThemeBox.Items.Add(shell.Text.SettingsThemeSystem);
            ThemeBox.Items.Add(shell.Text.SettingsThemeDark);
            ThemeBox.Items.Add(shell.Text.SettingsThemeLight);
            ThemeBox.SelectedIndex = IndexOfTheme(theme);

            FormatBox.Header = shell.Text.SettingsDefaultFormat;
            FormatBox.Items.Clear();
            foreach (var format in shell.Create.Options.CreatableFormats)
            {
                FormatBox.Items.Add(format.Id.ToUpperInvariant());
            }

            FormatBox.SelectedIndex = IndexOfFormat(shell);

            ProfileBox.Header = shell.Text.SettingsDefaultProfile;
            ProfileBox.Items.Clear();
            foreach (var profile in CreateOptionsViewModel.Profiles)
            {
                ProfileBox.Items.Add(CreateOptionsViewModel.NameOf(profile, shell.Text));
            }

            ProfileBox.SelectedIndex = CreateOptionsViewModel.IndexOfProfile(shell.Create.Options.Profile);
        }
        finally
        {
            _synchronizing = false;
        }
    }

    public void Render(AppTheme theme)
    {
        if (_shell is not null)
        {
            _synchronizing = true;
            try
            {
                LanguageBox.SelectedIndex = IndexOfLanguage(_shell.Language);
                ThemeBox.SelectedIndex = IndexOfTheme(theme);
                FormatBox.SelectedIndex = IndexOfFormat(_shell);
                ProfileBox.SelectedIndex = CreateOptionsViewModel.IndexOfProfile(_shell.Create.Options.Profile);
            }
            finally
            {
                _synchronizing = false;
            }
        }
    }

    private static int IndexOfTheme(AppTheme theme) => theme switch
    {
        AppTheme.Dark => 1,
        AppTheme.Light => 2,
        _ => 0,
    };

    private static int IndexOfLanguage(UiLanguage language)
    {
        for (var index = 0; index < UiLanguage.Supported.Count; index++)
        {
            if (UiLanguage.Supported[index] == language)
            {
                return index;
            }
        }

        return 0;
    }

    private void OnLanguageChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_synchronizing && _shell is not null && LanguageBox.SelectedIndex >= 0)
        {
            _shell.Language = UiLanguage.Supported[LanguageBox.SelectedIndex];
        }
    }

    private void OnThemeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_synchronizing && ThemeBox.SelectedIndex >= 0)
        {
            ThemePreferenceChanged?.Invoke(ThemeBox.SelectedIndex switch
            {
                1 => AppTheme.Dark,
                2 => AppTheme.Light,
                _ => AppTheme.System,
            });
        }
    }

    private static int IndexOfFormat(ShellViewModel shell)
    {
        for (var index = 0; index < shell.Create.Options.CreatableFormats.Count; index++)
        {
            if (shell.Create.Options.CreatableFormats[index] == shell.Create.Options.Format)
            {
                return index;
            }
        }

        return -1;
    }

    private void OnFormatChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_synchronizing && _shell is not null && FormatBox.SelectedIndex >= 0)
        {
            _shell.Create.Options.Format = _shell.Create.Options.CreatableFormats[FormatBox.SelectedIndex];
        }
    }

    private void OnProfileChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_synchronizing && _shell is not null && ProfileBox.SelectedIndex >= 0)
        {
            _shell.Create.Options.Profile = CreateOptionsViewModel.Profiles[ProfileBox.SelectedIndex];
        }
    }

    public void ShowSaveError(string message)
    {
        SaveError.Text = message;
        SaveError.Visibility = Microsoft.UI.Xaml.Visibility.Visible;
    }

    public void ClearSaveError() => SaveError.Visibility = Microsoft.UI.Xaml.Visibility.Collapsed;
}
