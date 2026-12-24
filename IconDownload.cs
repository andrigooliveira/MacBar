using System.IO;
using System.IO.Compression;
using System.Net.Http;

namespace MacBar;

/// <summary>Baixa o pack de icones publicado no GitHub, so quando a pessoa pede.</summary>
public static class IconDownload
{
    const string Address = "https://github.com/andrigooliveira/MacBar/releases/download/icones/MacBar-icones.zip";
    const long MaxSize = 200_000_000;

    public static bool Running { get; private set; }

    /// <summary>Poe na pasta os icones que faltam e devolve quantos. Os que ja estao la podem ter sido ajustados e nao mudam.</summary>
    public static async Task<int> Run(Action<double> progress)
    {
        if (Running) return 0;
        Running = true;
        var tmp = Path.Combine(Path.GetTempPath(), $"MacBar-icones-{Guid.NewGuid():N}.zip");
        try
        {
            using (var reply = await Updater.Http.GetAsync(Address, HttpCompletionOption.ResponseHeadersRead))
            {
                reply.EnsureSuccessStatusCode();
                var total = reply.Content.Headers.ContentLength ?? 0;
                await using var source = await reply.Content.ReadAsStreamAsync();
                await using var file = File.Create(tmp);
                var buffer = new byte[81920];
                while (await source.ReadAsync(buffer) is var read and > 0)
                {
                    await file.WriteAsync(buffer.AsMemory(0, read));
                    if (file.Length > MaxSize) throw new InvalidDataException(Tr("O arquivo é grande demais."));
                    if (total > 0) progress((double)file.Length / total);
                }
            }
            return await Task.Run(() => Unpack(tmp));
        }
        finally
        {
            Running = false;
            File.Delete(tmp);
        }
    }

    static int Unpack(string zip)
    {
        Directory.CreateDirectory(IconPack.Folder);
        var added = 0;
        using var archive = ZipFile.OpenRead(zip);
        foreach (var entry in archive.Entries)
        {
            // So o nome do arquivo conta: um caminho dentro do zip nao pode sair da pasta.
            var target = Path.Combine(IconPack.Folder, Path.GetFileName(entry.FullName));
            if (!entry.Name.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || File.Exists(target)) continue;
            entry.ExtractToFile(target);
            added++;
        }
        return added;
    }

    public static bool IsExpected(Exception e) => e is HttpRequestException or TaskCanceledException or IOException or InvalidDataException or UnauthorizedAccessException;
}
