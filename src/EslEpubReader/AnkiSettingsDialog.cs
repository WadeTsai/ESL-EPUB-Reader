// ============================================================================
// AnkiSettingsDialog.cs — the Anki Connect settings sheet (the gear next to
// the "+ Anki" button): deck, note type, tags, endpoint and API key, with a
// "Test connection" probe. Built in code rather than XAML — five fields do
// not justify a second XAML file. Saved values go to settings.json
// (ReaderSettings.Anki*) and are pushed into the live AnkiConnectService.
// Same fields and behavior as the MAUI edition's AnkiSettingsPage.
// ============================================================================

using EslEpubReader.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace EslEpubReader;

public sealed class AnkiSettingsDialog : ContentDialog
{
    private readonly SettingsService _settings;
    private readonly AnkiConnectService _anki;
    private readonly TextBox _deck, _model, _tags, _url;
    private readonly PasswordBox _key;
    private readonly TextBlock _status;

    public AnkiSettingsDialog(SettingsService settings, AnkiConnectService anki)
    {
        _settings = settings;
        _anki = anki;

        Title = "Anki Connect";
        PrimaryButtonText = "Save";
        SecondaryButtonText = "Test connection";
        CloseButtonText = "Cancel";
        DefaultButton = ContentDialogButton.Primary;

        ReaderSettings s = settings.Current;
        _deck = Field("Deck", s.AnkiDeckName, AnkiConnectService.DefaultDeck);
        _model = Field("Note type", s.AnkiModelName, AnkiConnectService.DefaultModel);
        _tags = Field("Tags (space-separated)", s.AnkiTags, AnkiConnectService.DefaultTags);
        _url = Field("AnkiConnect URL", s.AnkiConnectUrl, AnkiConnectService.DefaultUrl);
        _key = new PasswordBox { Header = "API key", Password = s.AnkiConnectKey, PlaceholderText = "(none)" };

        _status = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 13 };

        var intro = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            FontSize = 13,
            Opacity = 0.8,
            Text = "“+ Anki” sends the looked-up word, the sentence it was selected in, " +
                   "the dictionary results and the pronunciation clip to Anki. Anki must be " +
                   "running with the AnkiConnect add-on installed (Tools ▸ Add-ons ▸ Get Add-ons, " +
                   "code 2055492159). Cards are cloze notes: the sentence with the word blanked " +
                   "out. The deck and the default note type are created when missing; an existing " +
                   "note type (e.g. Anki's built-in “Cloze”) works too — fields are matched by name.",
        };

        Content = new ScrollViewer
        {
            Content = new StackPanel
            {
                Spacing = 12,
                MinWidth = 420,
                Children = { intro, _deck, _model, _tags, _url, _key, _status },
            },
        };

        PrimaryButtonClick += (_, _) => Save();

        // "Test connection" must NOT close the dialog: cancel the close, then
        // probe in the background and report in the status line.
        SecondaryButtonClick += (sender, e) =>
        {
            e.Cancel = true;
            Task test = TestAsync();   // reports its own outcome in _status
        };
    }

    private async Task TestAsync()
    {
        _status.Text = "Connecting…";
        var probe = new AnkiConnectService();
        probe.Configure(Snapshot());
        try
        {
            int version = await probe.PingAsync(CancellationToken.None);
            _status.Text = $"Connected — AnkiConnect API version {version} at {probe.Url}.";
        }
        catch (AnkiConnectException ex)
        {
            _status.Text = ex.Message;
        }
    }

    private void Save()
    {
        ReaderSettings s = _settings.Current;
        ReaderSettings edited = Snapshot();
        s.AnkiDeckName = edited.AnkiDeckName;
        s.AnkiModelName = edited.AnkiModelName;
        s.AnkiTags = edited.AnkiTags;
        s.AnkiConnectUrl = edited.AnkiConnectUrl;
        s.AnkiConnectKey = edited.AnkiConnectKey;
        _settings.Save();
        _anki.Configure(s);
    }

    /// <summary>The form as a settings object (empty = service default).</summary>
    private ReaderSettings Snapshot() => new()
    {
        AnkiDeckName = _deck.Text.Trim(),
        AnkiModelName = _model.Text.Trim(),
        AnkiTags = _tags.Text.Trim(),
        AnkiConnectUrl = _url.Text.Trim(),
        AnkiConnectKey = _key.Password.Trim(),
    };

    private static TextBox Field(string header, string value, string placeholder) =>
        new() { Header = header, Text = value, PlaceholderText = placeholder };
}
