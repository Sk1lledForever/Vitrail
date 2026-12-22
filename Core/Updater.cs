using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows.Threading;

namespace Vitrail.Core;

public enum UpdateState { Idle, Checking, UpToDate, Downloading, Ready, Failed }

/// <summary>
/// Mises à jour depuis les versions publiées sur GitHub : télécharge, vérifie, remplace l'exécutable, puis redémarre
/// quand personne ne se sert de Vitrail. L'ancienne version reste en place si une étape échoue.
/// </summary>
public static class Updater
{
    public const string Repo = "Sk1lledForever/Vitrail";
    const string Asset = "Vitrail.exe";
    const long MaxBytes = 300_000_000;

    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(10) };
    static readonly DispatcherTimer Timer = new() { Interval = TimeSpan.FromSeconds(20) };
    static DateTime _next = DateTime.MinValue;

    static string Exe => Environment.ProcessPath!;
    static string Temp => Path.ChangeExtension(Exe, ".new.exe");
    static string Old => Path.ChangeExtension(Exe, ".old.exe");

    public static Version Current { get; } = Trim(typeof(Updater).Assembly.GetName().Version!);
    /// <summary>Seul l'exécutable publié se remplace ; pas une version de développement.</summary>
#pragma warning disable IL3000 // vide dans un fichier unique : c'est justement ce qu'on teste
    public static bool Supported { get; } = typeof(Updater).Assembly.Location.Length == 0;
#pragma warning restore IL3000
    public static UpdateState State { get; private set; }
    public static string Message { get; private set; } = "";
    /// <summary>Vrai si Vitrail doit être relancé après sa fermeture.</summary>
    public static bool Restarting { get; private set; }
    public static event Action? Changed;

    static Updater() => Http.DefaultRequestHeaders.UserAgent.ParseAdd("Vitrail-Updater");

    public static void Start()
    {
        if (!Supported) return;
        Timer.Tick += async (_, _) =>
        {
            Clean();
            if (!Store.Current.AutoUpdate) return;
            if (State == UpdateState.Ready) { if (!InUse()) Restart(); return; }
            if (DateTime.UtcNow < _next) return;
            await Run();
        };
        Timer.Start();
    }

    /// <summary>Une fenêtre ouverte ou une note en cours d'écriture : on attend.</summary>
    static bool InUse() => Application.Current.Windows.OfType<Window>().Any(w => w.IsActive || w is MainWindow);

    public static void Restart()
    {
        if (State != UpdateState.Ready) return;
        Restarting = true;
        Application.Current.Shutdown();
    }

    /// <summary>Cherche et installe la dernière version ; elle sert au prochain démarrage.</summary>
    public static async Task Run()
    {
        if (!Supported || State is UpdateState.Checking or UpdateState.Downloading or UpdateState.Ready) return;
        _next = DateTime.UtcNow + TimeSpan.FromHours(6);
        try
        {
            Set(UpdateState.Checking, "Recherche en cours…");
            if (await Latest() is not { } r || r.Version <= Current) { Set(UpdateState.UpToDate, "Vitrail est à jour."); return; }
            Set(UpdateState.Downloading, $"Téléchargement de la version {r.Version}…");
            await Task.Run(() => Install(r));
            Set(UpdateState.Ready, $"La version {r.Version} est prête.");
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or InvalidOperationException
            or IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception or FormatException)
        {
            Log.Write(e);
            _next = DateTime.UtcNow + TimeSpan.FromHours(1);
            Set(UpdateState.Failed, e switch
            {
                HttpRequestException or TaskCanceledException => "GitHub est injoignable. Nouvel essai plus tard.",
                UnauthorizedAccessException => "Le dossier de Vitrail est protégé en écriture.",
                _ => "La mise à jour a échoué. La version actuelle est conservée.",
            });
        }
    }

    sealed record Release(Version Version, string Url, string Sha256);

    static async Task<Release?> Latest()
    {
        using var res = await Http.GetAsync($"https://api.github.com/repos/{Repo}/releases/latest");
        if (res.StatusCode == System.Net.HttpStatusCode.NotFound) return null; // aucune version publiée
        res.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
        if (!Version.TryParse(doc.RootElement.GetProperty("tag_name").GetString()!.TrimStart('v'), out var v)) return null;
        foreach (var a in doc.RootElement.GetProperty("assets").EnumerateArray())
        {
            if (a.GetProperty("name").GetString() != Asset) continue;
            string url = a.GetProperty("browser_download_url").GetString()!, digest = a.GetProperty("digest").GetString() ?? "";
            if (!url.StartsWith($"https://github.com/{Repo}/releases/download/", StringComparison.OrdinalIgnoreCase) || !digest.StartsWith("sha256:"))
                throw new InvalidOperationException("Version publiée sans empreinte vérifiable.");
            return new(Trim(v), url, digest[7..]);
        }
        return null;
    }

    static async Task Install(Release r)
    {
        try
        {
            using (var res = await Http.GetAsync(r.Url, HttpCompletionOption.ResponseHeadersRead))
            {
                res.EnsureSuccessStatusCode();
                if (res.Content.Headers.ContentLength > MaxBytes) throw new InvalidOperationException("Fichier trop volumineux.");
                await using var to = File.Create(Temp);
                await res.Content.CopyToAsync(to);
            }
            string hash;
            await using (var f = File.OpenRead(Temp)) hash = Convert.ToHexString(await SHA256.HashDataAsync(f));
            if (!hash.Equals(r.Sha256, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Empreinte du fichier incorrecte.");
            await SelfTest(r.Version);

            // Windows permet de renommer un programme en cours, pas de l'écraser.
            await Retry(() => File.Delete(Old));
            await Retry(() => File.Move(Exe, Old));
            try { await Retry(() => File.Move(Temp, Exe)); }
            catch { await Retry(() => File.Move(Old, Exe)); throw; }
        }
        finally { try { await Retry(() => File.Delete(Temp)); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
    }

    /// <summary>Windows et l'antivirus gardent un programme quelques instants après sa fermeture.</summary>
    static async Task Retry(Action act)
    {
        for (int i = 0; ; i++)
            try { act(); return; }
            catch (Exception e) when (i < 20 && e is (IOException or UnauthorizedAccessException)) { await Task.Delay(250); }
    }

    /// <summary>La nouvelle version doit savoir démarrer sur ce PC avant de remplacer l'ancienne.</summary>
    static async Task SelfTest(Version expected)
    {
        var info = new ProcessStartInfo(Temp, "--version") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
        using var p = Process.Start(info) ?? throw new InvalidOperationException("La nouvelle version ne démarre pas.");
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        try
        {
            string said = await p.StandardOutput.ReadToEndAsync(limit.Token);
            await p.WaitForExitAsync(limit.Token);
            if (p.ExitCode != 0 || said.Trim() != expected.ToString()) throw new InvalidOperationException($"La nouvelle version répond « {said.Trim()} ».");
        }
        finally { if (!p.HasExited) p.Kill(); }
    }

    static void Clean()
    {
        if (State == UpdateState.Ready) return;
        try { if (File.Exists(Old)) File.Delete(Old); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    static Version Trim(Version v) => new(v.Major, v.Minor, Math.Max(0, v.Build));

    static void Set(UpdateState s, string message) { (State, Message) = (s, message); Changed?.Invoke(); }
}
