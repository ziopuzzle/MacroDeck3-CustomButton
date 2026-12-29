using MacroDeck.Plugin.Protocol.Limits;
using MacroDeck.Sdk.Ui;
using MacroDeck.Ui.Model.Resources;
using System.Security.Cryptography;
using MacroDeck.Sdk.MusicPlayer;

namespace Ziopuzzle.CustomButton;

/// <summary>One registered slot per image element. Source changes replace, rather than accumulate, resources.</summary>
public sealed class SessionImages : IAsyncDisposable
{
    private sealed class Slot(string name)
    {
        public string Name = name;
        public string Source = "";
        public UiResource? Resource;
        public double AspectRatio = 1;
        public Task Work = Task.CompletedTask;
        public DateTime RetryAfter;
        public DateTime StartAfter;
        public ImageSourceLoader.Image? CachedImage;
        // Owned by the slot's single load task. Disposal waits for it before cleanup.
        public bool MayHaveRegistration;
        public DateTime ReadAfter;
        public int Failures;
        public bool Active = true;
        public string ColorKey = "", Fallback = "#00000000";
        public string? Color, ColorFingerprint;
        public bool ColorReady;
        public Task ColorWork = Task.CompletedTask;
        public DateTime ColorAfter;
        public long Generation;
    }
    private readonly object gate = new();
    private readonly Dictionary<string, Slot> slots = new();
    private readonly string prefix = "image-" + Guid.NewGuid().ToString("N");
    private readonly IUiResourceRegistry registry;
    private readonly HttpClient http;
    private readonly Uri? hostUrl;
    private readonly Action<string>? diagnostic;
    private readonly TimeProvider clock;
    private readonly IMusicPlayerApi? players;
    private readonly Func<string, CancellationToken, Task<string?>>? readArtworkColor;
    private readonly CancellationTokenSource lifetime = new();
    private long revision;
    private bool disposed;
    public long Revision => Interlocked.Read(ref revision);
    public bool NeedsRefresh
    {
        get { lock (gate) return slots.Values.Any(s => s.Active && (CanLoadImage(s) || CanReadColor(s))); }
    }
    public SessionImages(IUiResourceRegistry registry, HttpClient http, Action<string>? diagnostic = null, Uri? hostUrl = null, TimeProvider? clock = null, IMusicPlayerApi? players = null,
        Func<string, CancellationToken, Task<string?>>? readArtworkColor = null)
    { this.registry = registry; this.http = http; this.diagnostic = diagnostic; this.hostUrl = hostUrl; this.clock = clock ?? TimeProvider.System; this.players = players; this.readArtworkColor = readArtworkColor; }

    public void ConfigureColor(string id, string key, string fallback)
    {
        lock (gate)
        {
            if (disposed) return;
            var slot = GetOrCreateSlot(id);
            var normalized = key.Length == 0 ? "#00000000" : DisplayColor.Parse(fallback).Hex;
            if (slot.ColorKey == key && slot.Fallback == normalized) return;
            if (slot.ColorKey.Length == 0 && key.Length > 0)
            {
                slot.ColorReady = false;
                slot.ColorAfter = default;
                // An SVG registration returns no pixels for color analysis.
                if (slot.CachedImage is { IsSvg: true }) slot.CachedImage = null;
            }
            slot.ColorKey = key; slot.Fallback = normalized;
            slot.RetryAfter = default;
        }
    }
    public IReadOnlyDictionary<string, string> Colors()
    {
        lock (gate) return slots.Values.Where(s => s.ColorKey.Length > 0)
            .ToDictionary(s => s.ColorKey, s => s.Color ?? s.Fallback, StringComparer.Ordinal);
    }
    public IReadOnlyDictionary<string, string> CompletedColors()
    {
        lock (gate) return slots.Values.Where(s => s.Active && s.ColorKey.Length > 0 && s.ColorReady)
            .ToDictionary(s => s.ColorKey, s => s.Color ?? s.Fallback, StringComparer.Ordinal);
    }

    // Hidden or removed elements must not keep requesting render passes when their refresh is due.
    public void BeginRender() { lock (gate) foreach (var slot in slots.Values) slot.Active = false; }

    public UiResource? Resolve(string id, string source)
        => ResolveImage(id, source).Resource;
    public (UiResource? Resource, double AspectRatio) ResolveImage(string id, string source)
    {
        lock (gate)
        {
            if (disposed) return (null, 1);
            var slot = GetOrCreateSlot(id);
            slot.Active = true;
            if (slot.Source != source)
            {
                slot.Source = source; slot.CachedImage = null; slot.RetryAfter = default;
                slot.Failures = 0; slot.ColorAfter = default; slot.Generation++;
            }
            if (source is "" or "—") slot.Resource = null;
            if (CanLoadImage(slot))
            {
                slot.RetryAfter = DateTime.MaxValue;
                slot.StartAfter = source.StartsWith(SvgTemplate.Prefix, StringComparison.Ordinal) ? clock.GetUtcNow().UtcDateTime.AddMilliseconds(200) : default;
                slot.Work = Task.Run(() => LoadAsync(slot, source));
            }
            if (CanReadColor(slot))
            {
                slot.ColorAfter = DateTime.MaxValue;
                if (HostImageSource.Parse(source)?.InstanceId is { } player)
                {
                    var generation = slot.Generation;
                    slot.ColorWork = Task.Run(() => RefreshArtworkColorAsync(slot, player, generation));
                }
            }
            return (slot.Resource, slot.AspectRatio);
        }
    }

    // These helpers run under gate; refresh detection and scheduling use the same readiness rules.
    private Slot GetOrCreateSlot(string id)
    {
        if (!slots.TryGetValue(id, out var slot)) slots[id] = slot = new(prefix + "-" + slots.Count);
        return slot;
    }

    private bool CanLoadImage(Slot slot) => slot.Work.IsCompleted
        && clock.GetUtcNow().UtcDateTime >= slot.RetryAfter && clock.GetUtcNow().UtcDateTime >= slot.StartAfter;

    private bool CanReadColor(Slot slot) => slot.ColorKey.Length > 0 && slot.ColorWork.IsCompleted
        && clock.GetUtcNow().UtcDateTime >= slot.ColorAfter;

    private async Task LoadAsync(Slot slot, string source)
    {
        var stage = "download";
        var registering = false;
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            timeout.CancelAfter(TimeSpan.FromSeconds(15));
            UiResource? resource = null;
            var aspectRatio = 1d;
            ImageSourceLoader.Image? image = null;
            DateTime readAfter;
            string? fingerprint = null;
            string? average = null;
            bool needColor;
            lock (gate)
            {
                needColor = slot.ColorKey.Length > 0;
                readAfter = slot.ReadAfter;
                if (slot.Source == source && clock.GetUtcNow().UtcDateTime < readAfter) image = slot.CachedImage;
            }
            var hostImage = HostImageSource.Parse(source);
            if (source is "" or "—") { stage = "remove"; await RemoveIfRegisteredAsync(slot, timeout.Token); }
            else if (hostImage != null)
            {
                stage = "host lookup";
                if (hostImage.IconId is { } iconId)
                {
                    resource = await registry.GetIconAsync(iconId, timeout.Token);
                    // Installed icons are host-owned handles, not our named resource slots.
                    await RemoveIfRegisteredAsync(slot, timeout.Token);
                }
                else
                {
                    registering = true;
                    resource = await registry.RegisterMusicPlayerArtworkAsync(slot.Name, hostImage.InstanceId!, hostImage.ArtworkId!, timeout.Token);
                    if (resource != null) slot.MayHaveRegistration = true;
                }
                if (resource is null) throw new FormatException("The requested host image is unavailable.");
                // The handle carries no dimensions. Let the client frame the decoded image.
                aspectRatio = double.NaN;
            }
            else
            {
                if (image == null)
                {
                    image = await ImageSourceLoader.LoadAsync(source, http, ProtocolLimits.MaxUiResourceBytes, timeout.Token, hostUrl,
                        preferHostSvg: !needColor);
                    readAfter = source.StartsWith(SvgTemplate.Prefix, StringComparison.Ordinal)
                        ? DateTime.MaxValue : clock.GetUtcNow().UtcDateTime.AddSeconds(30);
                }
                stage = "register";
                registering = true;
                (resource, image) = await RegisterImageAsync(slot.Name, image, timeout.Token);
                slot.MayHaveRegistration = true;
                aspectRatio = image.AspectRatio;
                if (needColor)
                {
                    fingerprint = resource.ContentHash ?? Convert.ToHexString(SHA256.HashData(image.Bytes));
                    lock (gate) if (slot.ColorFingerprint == fingerprint) average = slot.Color;
                    if (average == null)
                    {
                        try { average = ImageAverageColor.Calculate(image.Bytes); }
                        catch (FormatException e) { diagnostic?.Invoke(e.Message); }
                    }
                }
            }
            lock (gate)
            {
                if (slot.Source == source && needColor == (slot.ColorKey.Length > 0))
                {
                    slot.Resource = resource; slot.AspectRatio = aspectRatio;
                    slot.CachedImage = image; slot.ReadAfter = readAfter;
                    if (hostImage?.InstanceId == null)
                    { slot.Color = average; slot.ColorFingerprint = fingerprint; slot.ColorReady = true; }
                    slot.Failures = 0;
                    var now = clock.GetUtcNow().UtcDateTime;
                    slot.RetryAfter = source is "" or "—" ? DateTime.MaxValue : now.AddSeconds(30);
                    if (image != null)
                    {
                        // Check within the client's broken-image retry window without rereading the source.
                        var confirmAfter = now.AddSeconds(8);
                        slot.RetryAfter = readAfter < confirmAfter ? readAfter : confirmAfter;
                    }
                }
            }
        }
        catch (Exception e)
        {
            // Cancellation may arrive after the host accepted a name but before it replied.
            if (registering && e is OperationCanceledException) slot.MayHaveRegistration = true;
            if (!lifetime.IsCancellationRequested)
            {
                // Do not log URLs: cover-art URLs can contain access tokens.
                var reason = e switch
                {
                    HttpRequestException error => "HTTP " + (error.StatusCode?.ToString() ?? "transport error"),
                    UiResourceException error => "host resource " + error.ErrorCode,
                    FormatException => e.Message,
                    OperationCanceledException => "timeout",
                    _ => e.GetType().Name
                };
                lock (gate)
                {
                    if (slot.Source == source)
                    {
                        slot.Failures = Math.Min(slot.Failures + 1, 6);
                        var seconds = Math.Min(30, 1 << (slot.Failures - 1));
                        slot.RetryAfter = clock.GetUtcNow().UtcDateTime.AddSeconds(seconds);
                        diagnostic?.Invoke($"Image {stage} failed ({reason}); retry in {seconds}s. Keeping the last available image.");
                    }
                }
            }
        }
        finally
        {
            lock (gate)
            {
                // A source may change back while an older upload is in flight.
                // Always reconcile the host slot with the latest requested source.
                if (slot.Source != source) slot.RetryAfter = default;
            }
            Interlocked.Increment(ref revision);
        }
    }
    private async Task<(UiResource Resource, ImageSourceLoader.Image Image)> RegisterImageAsync(
        string name, ImageSourceLoader.Image image, CancellationToken ct)
    {
        try
        {
            // The SDK checks the hash first. A lost registration requests the bytes again.
            return (await registry.RegisterAsync(name, image.Bytes, image.MediaType, ct), image);
        }
        catch (UiResourceException e) when (image.IsSvg && e.ErrorCode == UiResourceErrorCode.Failed)
        {
            // A render refusal applies only to this document. Cache its PNG until the source changes.
            var png = await SvgRasterizer.RenderFallbackAsync(image, ProtocolLimits.MaxUiResourceBytes, ct);
            return (await registry.RegisterAsync(name, png.Bytes, png.MediaType, ct), png);
        }
    }

    private async Task RemoveIfRegisteredAsync(Slot slot, CancellationToken ct)
    {
        if (!slot.MayHaveRegistration) return;
        await registry.RemoveAsync(slot.Name, ct);
        slot.MayHaveRegistration = false;
    }

    private async Task RefreshArtworkColorAsync(Slot slot, string player, long generation)
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            timeout.CancelAfter(TimeSpan.FromSeconds(3));
            var color = readArtworkColor != null ? await readArtworkColor(player, timeout.Token)
                : players == null ? null : await players.GetAlbumColorAsync(player, timeout.Token).WaitAsync(timeout.Token);
            if (color != null) color = DisplayColor.Parse(color).Hex;
            lock (gate)
            {
                if (disposed || slot.Generation != generation) return;
                if (!slot.ColorReady || slot.Color != color)
                {
                    slot.Color = color; slot.ColorReady = true;
                    Interlocked.Increment(ref revision);
                }
            }
        }
        catch (Exception) when (!lifetime.IsCancellationRequested)
        {
            // Keep the previous colour on transport errors; retry without restarting image loading.
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
        finally
        {
            lock (gate) slot.ColorAfter = slot.Generation == generation ? clock.GetUtcNow().UtcDateTime.AddSeconds(1) : default;
        }
    }
    public async ValueTask DisposeAsync()
    {
        Slot[] entries;
        lock (gate) { if (disposed) return; disposed = true; entries = slots.Values.ToArray(); }
        await lifetime.CancelAsync();
        await Task.WhenAll(entries.Select(s => s.Work));
        await Task.WhenAll(entries.Select(s => s.ColorWork));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        foreach (var slot in entries)
        {
            try { await RemoveIfRegisteredAsync(slot, timeout.Token); }
            catch (Exception) { /* Session teardown also releases resources at the host. */ }
        }
        lifetime.Dispose();
    }
}
