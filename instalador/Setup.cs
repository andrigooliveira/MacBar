using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualBasic.FileIO;

namespace MacBar.Setup;

/// <summary>Um problema que o usuario entende, com o texto que vai para a tela.</summary>
public sealed class SetupException : Exception
{
    public SetupException(string message) : base(message) { }
}

/// <summary>Instala e remove. Cada passo avisa o progresso, de 0 a 1.</summary>
public static class Installer
{
    /// <summary>Lista dos arquivos do app, que vai no pacote. So o que esta nela e apagado depois.</summary>
    const string ListName = "arquivos.txt";
    static readonly string Self = Assembly.GetExecutingAssembly().Location;

    static Stream? OpenPackage() => Assembly.GetExecutingAssembly().GetManifestResourceStream("MacBar.zip");

    /// <summary>false no Desinstalar.exe, que nao traz o app dentro.</summary>
    public static bool HasPackage { get { using var package = OpenPackage(); return package is not null; } }

    public static string Version => Assembly.GetExecutingAssembly().GetName().Version.ToString(3);

    /// <summary>O que remover: a pasta do proprio Desinstalar.exe ou a registrada no Windows.</summary>
    public static string? Installed
    {
        get
        {
            var own = Path.GetDirectoryName(Self);
            return !HasPackage && File.Exists(Path.Combine(own, "MacBar.exe")) ? own : Places.Installed();
        }
    }

    /// <summary>Em uma pasta que ja tem outras coisas, o app ganha uma so dele.</summary>
    public static string Fit(string folder) =>
        Path.GetFileName(folder.TrimEnd('\\')).Equals("MacBar", StringComparison.OrdinalIgnoreCase) || File.Exists(Path.Combine(folder, "MacBar.exe")) ? folder : Path.Combine(folder, "MacBar");

    public static async Task Install(string folder, bool desktop, bool startup, Action<double, string> progress)
    {
        await Friendly(async () =>
        {
            if (Environment.OSVersion.Version.Build is > 9999 and < 19041) throw new SetupException(Tr("O MacBar precisa do Windows 10 (2004) ou mais novo."));
            await Task.Run(() => CheckWritable(folder));
            var start = 0.0;
            if (Dotnet.Missing)
            {
                await Dotnet.Install((p, text) => progress(p * 0.7, text));
                start = 0.7;
            }
            void Step(double p, string text) => progress(start + p * (1 - start), text);
            Step(0.02, Tr("Fechando o MacBar…"));
            await Task.Run(CloseApp);
            await Task.Run(() => Copy(folder, p => Step(0.05 + p * 0.85, Tr("Copiando os arquivos…"))));
            Step(0.93, Tr("Criando os atalhos…"));
            // Atalho e registro na thread da tela: o Explorer exige.
            Places.WriteLinks(folder, desktop, startup);
            Places.Register(folder, Version);
            Lang.Save(); // o app abre na lingua escolhida aqui
            Step(1, Tr("Pronto"));
        });
    }

    static void CheckWritable(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            var probe = Path.Combine(folder, $".teste-{Guid.NewGuid():N}");
            File.WriteAllText(probe, "");
            File.Delete(probe);
        }
        catch (UnauthorizedAccessException) { throw new SetupException(Tr("O Windows não deixa gravar nesta pasta. Volte e escolha uma pasta sua.")); }
    }

    static void Copy(string folder, Action<double> progress)
    {
        // Tudo sai do pacote antes de o app antigo ser tocado.
        var staging = Path.Combine(folder, $".instalando-{Guid.NewGuid():N}");
        try
        {
            using (var zip = new ZipArchive(OpenPackage() ?? throw new SetupException(Tr("Este arquivo não traz o MacBar dentro.")), ZipArchiveMode.Read))
            {
                double total = zip.Entries.Sum(e => e.Length), done = 0;
                var buffer = new byte[262144];
                foreach (var entry in zip.Entries.Where(e => e.Name != ""))
                {
                    var file = Inside(staging, entry.FullName) ?? throw new SetupException(Tr("O pacote está estragado. Baixe o instalador de novo."));
                    Directory.CreateDirectory(Path.GetDirectoryName(file));
                    using var from = entry.Open();
                    using var to = File.Create(file);
                    int read;
                    while ((read = from.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        to.Write(buffer, 0, read);
                        progress((done += read) / total * 0.9);
                    }
                }
            }
            foreach (var file in Directory.GetFiles(staging, "*", System.IO.SearchOption.AllDirectories))
            {
                var target = Path.Combine(folder, file.Substring(staging.Length + 1));
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                if (File.Exists(target)) File.Delete(target);
                File.Move(file, target);
            }
            progress(1);
        }
        finally { if (Directory.Exists(staging)) Directory.Delete(staging, true); }
    }

    /// <summary>O caminho dentro da pasta, ou null se o nome tentar sair dela.</summary>
    static string? Inside(string folder, string name)
    {
        if (name.Trim() == "" || Path.IsPathRooted(name)) return null;
        var path = Path.GetFullPath(Path.Combine(folder, name));
        return path.StartsWith(Path.GetFullPath(folder).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase) ? path : null;
    }

    /// <summary>Pede para o app sair do jeito normal, que devolve a barra do Windows.</summary>
    static void CloseApp()
    {
        if (Places.Testing) return;
        if (EventWaitHandle.TryOpenExisting("MacBar.Quit", out var quit)) using (quit) quit.Set();
        for (var i = 0; i < 60; i++)
        {
            var open = Process.GetProcessesByName("MacBar");
            foreach (var p in open) p.Dispose();
            if (open.Length == 0) return;
            Thread.Sleep(200);
        }
        throw new SetupException(Tr("O MacBar ainda está aberto. Feche pelo menu dele e tente de novo."));
    }

    public static async Task Uninstall(string folder, bool data, Action<double, string> progress)
    {
        await Friendly(async () =>
        {
            if (!File.Exists(Path.Combine(folder, "MacBar.exe"))) throw new SetupException(Tr("O MacBar não está mais nesta pasta."));
            progress(0.05, Tr("Fechando o MacBar…"));
            await Task.Run(CloseApp);
            progress(0.2, Tr("Tirando os atalhos…"));
            Places.RemoveLinks(folder);
            progress(0.3, Tr("Apagando os arquivos…"));
            await Task.Run(() => RemoveFiles(folder, p => progress(0.3 + p * 0.5, Tr("Apagando os arquivos…"))));
            Places.Unregister(folder);
            if (data && Directory.Exists(Places.Data))
            {
                progress(0.85, Tr("Levando seus ajustes para a Lixeira…"));
                await Task.Run(() => FileSystem.DeleteDirectory(Places.Data, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin));
            }
            progress(1, Tr("Pronto"));
        });
    }

    /// <summary>Apaga so o que veio no pacote: a pasta pode ter coisas do usuario.</summary>
    static void RemoveFiles(string folder, Action<double> progress)
    {
        var list = Path.Combine(folder, ListName);
        var names = File.Exists(list) ? File.ReadAllLines(list).ToList() : new List<string> { "MacBar.dll", "MacBar.deps.json", "MacBar.runtimeconfig.json" };
        names.RemoveAll(n => n.Equals("MacBar.exe", StringComparison.OrdinalIgnoreCase));
        names.Add(ListName);
        names.Add("MacBar.exe"); // por ultimo: se algo falhar, ainda da para tentar de novo
        for (var i = 0; i < names.Count; i++)
        {
            if (Inside(folder, names[i]) is { } file && File.Exists(file))
            {
                if (Places.Same(file, Self)) File.Move(file, Path.Combine(Path.GetTempPath(), $"MacBar-Desinstalar-{Guid.NewGuid():N}.exe")); // aberto, ele nao se apaga, mas muda de lugar
                else File.Delete(file);
            }
            progress((i + 1.0) / names.Count);
        }
        // Sobras que o atualizador do app deixa ate a proxima abertura.
        foreach (var prefix in new[] { OldPrefix, NewPrefix })
            foreach (var left in Directory.GetDirectories(folder, prefix + "*")) Directory.Delete(left, true);
        if (!Directory.EnumerateFileSystemEntries(folder).Any()) Directory.Delete(folder);
    }

    const string OldPrefix = ".antiga-", NewPrefix = ".nova-"; // iguais aos do Updater.cs

    static async Task Friendly(Func<Task> work)
    {
        try { await work(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or Win32Exception or System.Runtime.InteropServices.COMException or OperationCanceledException)
        {
            throw new SetupException(e.Message);
        }
    }

    public static void OpenApp(string folder)
    {
        try { using (Process.Start(new ProcessStartInfo(Path.Combine(folder, "MacBar.exe")) { WorkingDirectory = folder, UseShellExecute = true })) { } }
        catch (Win32Exception) { }
    }
}
