// ============================================================================
// BingWebViewTransport.cs — runs Bing lookups from INSIDE a hidden
// translator page (this app's implementation of BingSession.PageTransport).
//
// WHY: Bing now answers plain HttpClient calls to /ttranslatev3 and
// /tlookupv3 with 401 {"ShowCaptcha":false} — its page script sets a
// bot-check cookie that .NET cannot produce — while the very same POST
// succeeds when the page itself sends it (see BingSession). So MainWindow
// hosts a 1×1, fully transparent WebView2 on https://www.bing.com/translator
// and this class asks the shared injected helper (window.__eslBing) to XHR
// each request with the page's own session.
//
// BRIDGE: the helper (BingSession.PageHelperScript, identical in the MAUI
// edition) queues each answer; this class POLLS window.__eslBingTake(id)
// every 100 ms through ExecuteScriptAsync. Answers travel base64-wrapped.
//
// SESSION LIFETIME: reloaded when older than BingSession.PageMaxAge or when
// Bing answers statusCode 205 ("token expired"), then retried once.
//
// FALLBACK: if the WebView2 runtime cannot start at all, the transport is
// uninstalled again and BingSession uses its built-in HttpClient path.
// ============================================================================

using System.Net.Http;
using System.Text;
using System.Text.Json;
using EslEpubReader.Services;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;

namespace EslEpubReader;

public sealed class BingWebViewTransport
{
    private static readonly TimeSpan LoadTimeout = TimeSpan.FromSeconds(25);
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(12);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(100);

    private readonly WebView2 _view;
    private readonly DispatcherQueue _ui;
    private TaskCompletionSource _loaded = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private DateTime _loadedAt = DateTime.MinValue;
    private int _nextId;

    /// <summary>Takes over <paramref name="view"/>, which must be in the
    /// visual tree (WebView2 only initializes once it is).</summary>
    public BingWebViewTransport(WebView2 view)
    {
        _view = view;
        _ui = view.DispatcherQueue;
    }

    /// <summary>Install as the shared BingSession transport and start
    /// loading the translator page right away, so the first lookup does not
    /// pay for it. Lookups that arrive meanwhile wait for the page.</summary>
    public async Task StartAsync()
    {
        BingSession.PageTransport = PostAsync;
        try
        {
            await _view.EnsureCoreWebView2Async();
            CoreWebView2 core = _view.CoreWebView2;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.IsMuted = true;
            core.NewWindowRequested += (_, e) => e.Handled = true;   // never pop up anything

            // The helper is defined before the page's own scripts run; it
            // reads the page's session globals lazily, per request.
            await core.AddScriptToExecuteOnDocumentCreatedAsync(BingSession.PageHelperScript);
            core.NavigationCompleted += OnNavigationCompleted;
            Reload();
        }
        catch (Exception)
        {
            // No WebView2 runtime: fall back to the plain HttpClient session
            // (which may still work on some networks) instead of failing.
            BingSession.PageTransport = null;
            _loaded.TrySetException(new HttpRequestException("Bing translator page unavailable."));
        }
    }

    /// <summary>BingSession.PageTransport: POST <paramref name="form"/> to
    /// /<paramref name="endpoint"/> from inside the page; returns the JSON.
    /// WebView2 may only be driven from the UI thread, hence the hop.</summary>
    public Task<string> PostAsync(string endpoint, IReadOnlyDictionary<string, string> form, CancellationToken ct)
    {
        if (_ui.HasThreadAccess) return PostOnUiAsync(endpoint, form, ct);

        var tcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        bool queued = _ui.TryEnqueue(async () =>
        {
            try { tcs.TrySetResult(await PostOnUiAsync(endpoint, form, ct)); }
            catch (OperationCanceledException oce) { tcs.TrySetCanceled(oce.CancellationToken); }
            catch (Exception ex) { tcs.TrySetException(ex); }
        });
        if (!queued) tcs.TrySetException(new HttpRequestException("The app is shutting down."));
        return tcs.Task;
    }

    private async Task<string> PostOnUiAsync(string endpoint, IReadOnlyDictionary<string, string> form, CancellationToken ct)
    {
        if (_loaded.Task.IsFaulted ||
            _loaded.Task.IsCompleted && DateTime.UtcNow - _loadedAt > BingSession.PageMaxAge)
            Reload();

        string body = await SendAsync(endpoint, form, ct);
        if (BingSession.IsTokenExpired(body))
        {
            Reload();
            body = await SendAsync(endpoint, form, ct);
        }
        return body;
    }

    private async Task<string> SendAsync(string endpoint, IReadOnlyDictionary<string, string> form, CancellationToken ct)
    {
        try { await _loaded.Task.WaitAsync(LoadTimeout, ct); }
        catch (TimeoutException) { throw new HttpRequestException("Bing translator page did not load in time."); }

        int id = ++_nextId;
        await RunJsAsync(BingSession.PageRequestScript(id, endpoint, form));

        DateTime deadline = DateTime.UtcNow + RequestTimeout;
        while (DateTime.UtcNow < deadline)
        {
            await Task.Delay(PollInterval, ct);
            string wrapped = await RunJsStringAsync(BingSession.PageTakeScript(id));
            if (wrapped.Length == 0) continue;   // still in flight

            string json;
            try { json = Encoding.UTF8.GetString(Convert.FromBase64String(wrapped)); }
            catch (FormatException) { throw new HttpRequestException("Bing page returned an unreadable answer."); }

            (_, bool ok, string body) = BingSession.ParsePageReply(json);
            if (!ok) throw new HttpRequestException($"Bing request failed: {body}");
            return body;
        }
        throw new HttpRequestException("Bing did not answer in time.");
    }

    /// <summary>Page finished loading: wait until the page's own session
    /// globals exist before accepting requests.</summary>
    private async void OnNavigationCompleted(CoreWebView2 sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        if (!e.IsSuccess)
        {
            _loaded.TrySetException(new HttpRequestException(
                $"Bing translator page failed to load ({e.WebErrorStatus})."));
            return;
        }

        for (int i = 0; i < 80; i++)   // up to ~8 s for the page script
        {
            if (await RunJsStringAsync("window.__eslBingReady && window.__eslBingReady() ? 'yes' : ''") == "yes")
            {
                _loadedAt = DateTime.UtcNow;
                _loaded.TrySetResult();
                return;
            }
            await Task.Delay(PollInterval);
        }
        _loaded.TrySetException(new HttpRequestException("Bing translator page has no session (layout changed?)."));
    }

    private void Reload()
    {
        if (_view.CoreWebView2 is not CoreWebView2 core) return;
        if (_loaded.Task.IsCompleted)
            _loaded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        core.Navigate(BingSession.TranslatorPageUrl);
    }

    /// <summary>Run JS in the hidden page; null when the page is
    /// mid-navigation or the engine is gone.</summary>
    private async Task<string?> RunJsAsync(string script)
    {
        try { return await _view.CoreWebView2.ExecuteScriptAsync(script); }
        catch { return null; }
    }

    /// <summary>Run JS whose result is a string; ExecuteScriptAsync returns
    /// it JSON-encoded, so decode it. "" for anything else.</summary>
    private async Task<string> RunJsStringAsync(string script)
    {
        string? result = await RunJsAsync(script);
        if (string.IsNullOrEmpty(result) || result[0] != '"') return "";
        try { return JsonSerializer.Deserialize<string>(result) ?? ""; }
        catch (JsonException) { return ""; }
    }
}
