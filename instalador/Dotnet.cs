using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;

namespace MacBar.Setup;

/// <summary>O .NET 11 Desktop, de que o MacBar precisa. Se faltar, vem direto da Microsoft.</summary>
public static class Dotnet
{
    const string Source = "https://aka.ms/dotnet/11.0/windowsdesktop-runtime-win-x64.exe";

    public static bool Missing
    {
        get
        {
            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"dotnet\shared\Microsoft.WindowsDesktop.App");
            return !Directory.Exists(folder) || !Directory.GetDirectories(folder, "11.*").Any(d => !d.Contains("-")); // com traco e versao de teste
        }
    }

    public static async Task Install(Action<double, string> progress)
    {
        var file = Path.Combine(Path.GetTempPath(), $"dotnet-{Guid.NewGuid():N}.exe");
        try
        {
            await Download(Source, file, p => progress(p * 0.8, Tr("Baixando o .NET da Microsoft…")));
            // Aberto ate o fim: entre conferir e abrir, nenhum outro programa pode trocar o arquivo.
            using var locked = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (!Signature.IsMicrosoft(file)) throw new SetupException(Tr("O .NET baixado não tem a assinatura da Microsoft, então não foi aberto. Tente de novo."));
            progress(0.85, Tr("Instalando o .NET. O Windows vai pedir sua permissão…"));
            var code = await Task.Run(() =>
            {
                try
                {
                    using var p = Process.Start(new ProcessStartInfo(file, "/install /quiet /norestart") { UseShellExecute = true, Verb = "runas" });
                    p.WaitForExit();
                    return p.ExitCode;
                }
                catch (Win32Exception e) { return e.NativeErrorCode; }
            });
            const int cancelled = 1223, cancelledInside = 1602;
            if (code is cancelled or cancelledInside) throw new SetupException(Tr("O MacBar precisa do .NET 11 para abrir, e a instalação dele foi cancelada."));
            if (Missing) throw new SetupException(Tr("Não deu para instalar o .NET 11 (código {0}).", code));
        }
        finally { if (File.Exists(file)) File.Delete(file); }
    }

    public static async Task Download(string address, string file, Action<double> progress)
    {
        try
        {
            using var http = new HttpClient();
            http.DefaultRequestHeaders.UserAgent.ParseAdd("MacBar-Instalador");
            using var reply = await http.GetAsync(address, HttpCompletionOption.ResponseHeadersRead);
            reply.EnsureSuccessStatusCode();
            var total = reply.Content.Headers.ContentLength ?? 0;
            using var from = await reply.Content.ReadAsStreamAsync();
            using var to = File.Create(file);
            var buffer = new byte[81920];
            int read;
            while ((read = await from.ReadAsync(buffer, 0, buffer.Length)) > 0)
            {
                await to.WriteAsync(buffer, 0, read);
                if (total > 0) progress((double)to.Length / total);
            }
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { throw new SetupException(Tr("Sem conexão para baixar o .NET 11. Confira a internet e tente de novo.")); }
    }
}
