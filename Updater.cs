using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace MacBar;

/// <param name="Hash">SHA-256 do arquivo, calculado ao publicar.</param>
public record Release(Version Version, string Notes, Uri File, string Hash);

/// <summary>Procura versao nova nas releases do GitHub e troca os arquivos do app. So instala quando o usuario pede.</summary>
public static class Updater
{
    // Arquivos da propria release: a API do GitHub so aceita 60 pedidos por hora de cada IP, somando todos os programas.
    const string Releases = "https://github.com/andrigooliveira/MacBar/releases/", Latest = Releases + "latest/download/versao.json";
    const string OldPrefix = ".antiga-", NewPrefix = ".nova-";
    const long MaxSize = 200_000_000;

    static readonly string Folder = AppContext.BaseDirectory;
    internal static readonly HttpClient Http = CreateClient();

    public static Version Current { get; } = Short(Assembly.GetExecutingAssembly().GetName().Version!);
    public static Release? Available { get; private set; }
    public static bool Installing { get; private set; }

    /// <summary>Achou uma versao nova. Chega na thread de quem chamou Check.</summary>
    public static event Action? Found;

    static HttpClient CreateClient()
    {
        var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("MacBar");
        return http;
    }

    static Version Short(Version v) => new(v.Major, v.Minor, Math.Max(v.Build, 0));

    /// <summary>null se ja estiver na ultima. Lanca HttpRequestException ou TaskCanceledException sem internet.</summary>
    public static async Task<Release?> Check()
    {
        using var reply = await Http.GetAsync($"{Latest}?{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}"); // o GitHub repete a mesma resposta por minutos
        if (reply.StatusCode == System.Net.HttpStatusCode.NotFound) return null; // nenhuma versao publicada
        reply.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await reply.Content.ReadAsStringAsync());
        var release = Read(json.RootElement);
        Available = release is not null && release.Version > Current ? release : null;
        if (Available is not null) Found?.Invoke();
        return Available;
    }

    static Release? Read(JsonElement json)
    {
        if (!Version.TryParse(json.GetProperty("versao").GetString(), out var version)) return null;
        var hash = json.GetProperty("sha256").GetString();
        if (hash?.Length != 64) return null; // sem como conferir, nao instala
        version = Short(version);
        var notes = Lang.Code != "pt" && json.TryGetProperty("notas_en", out var english) ? english : json.GetProperty("notas");
        return new(version, notes.GetString() ?? "", new($"{Releases}download/v{version}/MacBar.zip"), hash);
    }

    /// <summary>Baixa, confere e troca os arquivos. O app aberto segue na versao antiga ate reiniciar. false se ja havia uma instalacao em andamento.</summary>
    public static async Task<bool> Install(Release release, Action<double>? progress = null)
    {
        if (Installing) return false;
        Installing = true;
        var staging = Path.Combine(Folder, NewPrefix + DateTime.Now.Ticks);
        try
        {
            using var zip = await Download(release, progress);
            await Task.Run(() =>
            {
                if (!Convert.ToHexString(SHA256.HashData(zip)).Equals(release.Hash, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException(Tr("O arquivo baixado não confere com o publicado."));
                zip.Position = 0;
                Directory.CreateDirectory(staging);
                ZipFile.ExtractToDirectory(zip, staging);
                if (!File.Exists(Path.Combine(staging, "MacBar.exe"))) throw new InvalidDataException(Tr("O pacote veio incompleto."));
                Swap(staging);
                TellWindows(release.Version);
            });
            return true;
        }
        finally
        {
            Installing = false;
            Remove(staging);
        }
    }

    static async Task<MemoryStream> Download(Release release, Action<double>? progress)
    {
        using var reply = await Http.GetAsync(release.File, HttpCompletionOption.ResponseHeadersRead);
        reply.EnsureSuccessStatusCode();
        var total = reply.Content.Headers.ContentLength ?? 0;
        await using var source = await reply.Content.ReadAsStreamAsync();
        var file = new MemoryStream();
        var buffer = new byte[81920];
        while (await source.ReadAsync(buffer) is var read and > 0)
        {
            file.Write(buffer, 0, read);
            if (file.Length > MaxSize) throw new InvalidDataException(Tr("O arquivo é grande demais."));
            if (total > 0) progress?.Invoke((double)file.Length / total);
        }
        file.Position = 0;
        return file;
    }

    /// <summary>O Windows nao deixa apagar um programa aberto, mas deixa mudar de lugar. Se algo falhar, volta tudo.</summary>
    static void Swap(string staging)
    {
        var old = Path.Combine(Folder, OldPrefix + DateTime.Now.Ticks);
        var done = new Stack<(string Target, string? Saved)>();
        try
        {
            foreach (var file in Directory.GetFiles(staging, "*", SearchOption.AllDirectories))
            {
                var name = Path.GetRelativePath(staging, file);
                string target = Path.Combine(Folder, name), saved = Path.Combine(old, name);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                Directory.CreateDirectory(Path.GetDirectoryName(saved)!);
                var existed = File.Exists(target);
                if (existed) File.Move(target, saved);
                done.Push((target, existed ? saved : null));
                File.Move(file, target);
            }
        }
        catch
        {
            foreach (var (target, saved) in done)
            {
                if (File.Exists(target)) File.Delete(target);
                if (saved is not null) File.Move(saved, target);
            }
            throw;
        }
    }

    /// <summary>Quem usou o instalador aparece em Aplicativos instalados: la tambem muda a versao.</summary>
    static void TellWindows(Version version)
    {
        try
        {
            using var entry = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\MacBar", true);
            if (entry?.GetValue("InstallLocation") is string folder && Path.TrimEndingDirectorySeparator(folder).Equals(Path.TrimEndingDirectorySeparator(Folder), StringComparison.OrdinalIgnoreCase))
                entry.SetValue("DisplayVersion", version.ToString());
        }
        catch (Exception e) when (e is System.Security.SecurityException or UnauthorizedAccessException) { } // so um rotulo
    }

    /// <summary>Apaga o que sobrou da versao anterior.</summary>
    public static void CleanUp()
    {
        foreach (var prefix in new[] { OldPrefix, NewPrefix })
            foreach (var folder in Directory.GetDirectories(Folder, prefix + "*")) Remove(folder);
    }

    static void Remove(string folder)
    {
        try { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // ainda em uso: fica para a proxima
    }

    /// <summary>then: um argumento a mais para quando reabrir.</summary>
    public static void Restart(string then = "")
    {
        using (Process.Start(new ProcessStartInfo(Path.Combine(Folder, "MacBar.exe"), ("--updated " + then).Trim()) { UseShellExecute = false })) { }
        Application.Current.Shutdown();
    }

    public static bool IsExpected(Exception e) =>
        e is HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException or InvalidDataException or JsonException or KeyNotFoundException;

    /// <summary>MacBar.exe --update: atualiza sem abrir nada. Codigo 0 se atualizou, 1 se ja estava em dia, 2 se falhou.</summary>
    public static int RunFromConsole()
    {
        try
        {
            if (Task.Run(Check).GetAwaiter().GetResult() is not { } release) { Console.WriteLine($"{Current} em dia"); return 1; }
            Task.Run(() => Install(release)).GetAwaiter().GetResult();
            Console.WriteLine($"{Current} -> {release.Version}");
            return 0;
        }
        catch (Exception e) when (IsExpected(e)) { Console.Error.WriteLine(e.Message); return 2; }
    }
}

/// <summary>Aviso de versao nova, que cai da barra.</summary>
public sealed class UpdatePanel : StackPanel
{
    public UpdatePanel(Release release)
    {
        Width = Kit.PanelWidth;
        var status = Kit.Text(Tr("Versão {0}. Você está na {1}.", release.Version, Updater.Current), 12, dim: true);
        status.TextWrapping = TextWrapping.Wrap;
        status.Margin = new(6, 0, 6, 0);
        Children.Add(Kit.Header(Tr("Atualização disponível"), false));
        Children.Add(status);
        if (release.Notes.Trim() != "")
        {
            var notes = Kit.Text(release.Notes.Trim(), 12.5);
            notes.TextWrapping = TextWrapping.Wrap;
            notes.Margin = new(6, 0, 6, 0);
            Children.Add(Kit.Divider());
            Children.Add(Kit.Scroll(notes, 220));
        }
        Button install = null!;
        install = Kit.Plain(Tr("Atualizar"), async () =>
        {
            install.IsEnabled = false;
            status.Text = Tr("Baixando…");
            try
            {
                if (await Updater.Install(release, p => status.Text = p < 1 ? Tr("Baixando… {0:P0}", p) : Tr("Instalando…"))) Updater.Restart();
                else status.Text = Tr("A atualização já está sendo instalada.");
            }
            catch (Exception e) when (Updater.IsExpected(e))
            {
                status.Text = Tr("Não deu para atualizar: {0}", e.Message);
                install.IsEnabled = true;
            }
        });
        install.IsEnabled = !Updater.Installing;
        install.HorizontalAlignment = HorizontalAlignment.Right;
        install.Margin = new(0, 12, 4, 2);
        install.SetResourceReference(Control.BackgroundProperty, "Accent");
        install.Foreground = System.Windows.Media.Brushes.White;
        Children.Add(install);
    }
}
