using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace MacBar;

/// <summary>
/// Pack de icones da dock: um PNG por programa em %USERPROFILE%\.macbar\icones. Um arquivo com o nome que a dock mostra
/// (ou o do executavel) sempre vale; a tabela so liga os programas cujo nome no sistema e diferente do nome do icone.
/// </summary>
public static class IconPack
{
    public static readonly string Folder = Path.Combine(PinStore.Folder, "icones");

    /// <summary>Um icone foi trocado, posto ou tirado da pasta.</summary>
    public static event Action? Changed;
    static FileSystemWatcher? _watcher;

    /// <summary>Executavel sem ".exe" ou nome do pacote da Store, e o icone.</summary>
    static readonly Dictionary<string, string> Known = Parse("""
        chrome=Google Chrome; Hydra Neo=Hydra; explorer=Explorador de Arquivos; Claude=Claude; claude-desktop=Claude - Conta 2; Figma=Figma
        Illustrator=Adobe Illustrator; Photoshop=Adobe Photoshop; InDesign=Adobe InDesign; lightroom=Adobe Lightroom; Creative Cloud=Adobe Creative Cloud
        WINWORD=Word; EXCEL=Excel; POWERPNT=PowerPoint; OUTLOOK=Outlook; ONENOTE=OneNote; MSACCESS=Access; OneDrive=OneDrive
        brave=Brave; msedge=Microsoft Edge; Discord=Discord; 5319275A.WhatsAppDesktop=WhatsApp; SpotifyAB.SpotifyMusic=Spotify; Dropbox=Dropbox
        GoogleDriveFS=Google Drive; Chrome._crx_agimnkijcamfeangaknmldooml=YouTube; Chrome._crx_kajebgjangfejcanhanjmmbcfd=Senhas do Google
        Microsoft.WindowsNotepad=Bloco de Notas; Microsoft.WindowsCalculator=Calculadora; Microsoft.WindowsCamera=Câmera
        windows.immersivecontrolpanel=Configurações; Microsoft.ScreenSketch=Ferramenta de Captura; Microsoft.WindowsSoundRecorder=Gravador de Som
        Microsoft.WindowsStore=Microsoft Store; Microsoft.Paint=Paint; Microsoft.WindowsAlarms=Relógio; Microsoft.ZuneMusic=Reprodutor Multimídia
        Microsoft.WindowsTerminal=Terminal; powershell=PowerShell; pwsh=PowerShell; Microsoft.MicrosoftStickyNotes=Notas Autoadesivas
        Clipchamp.Clipchamp=Clipchamp; Microsoft.SecHealthUI=Segurança do Windows; taskmgr=Gerenciador de Tarefas; control=Painel de Controle
        ImageViewer=Visualizador de Imagens; Microsoft.GamingApp=Xbox; Microsoft.XboxGamingOverlay=Game Bar
        Antigravity=Antigravity; Audacity4=Audacity; obs64=OBS Studio; Facebook.Muse=Muse; MuseHub=MuseHub; droidcam=DroidCam
        DuongDieuPhap.ImageGlass=ImageGlass; 21090PaddyXu.QuickLook=QuickLook; NeoSparkX.Markitdowndesktop=Markitdown
        git-bash=Git Bash; mintty=Git Bash; nvim=Neovim; node=Node.js; pgAdmin4=pgAdmin 4; Zed=Zed; electron=Electron
        craft-anything=Craft Anything; figcraft=FigCraft; artcraft-launcher=ArtCraft
        steam=Steam; steamwebhelper=Steam; EpicGamesLauncher=Epic Games; GalaxyClient=GOG Galaxy; EALauncher=EA; EADesktop=EA
        UbisoftConnect=Ubisoft Connect; upc=Ubisoft Connect; OverwolfLauncher=Overwolf; Overwolf=Overwolf; Vortex=Vortex; Wand=Wand; sklauncher=SKlauncher
        Cheat Engine=Cheat Engine; cheatengine-i386=Cheat Engine; cheatengine-x86_64=Cheat Engine; cheatengine-x86_64-SSE4-AVX2=Cheat Engine
        FalloutNV=Fallout New Vegas; CreationKit=Fallout 4 Creation Kit; Geck=G.E.C.K.; Path of Building-PoE2=Path of Building
        aida64=AIDA64; AdvancedMicroDevicesInc-2.AMDRadeonSoftware=AMD Software; RadeonSoftware=AMD Software; cpuz=CPU-Z; HWiNFO64=HWiNFO
        MSIAfterburner=MSI Afterburner; 9426MICRO-STARINTERNATION.MSICenter=MSI Center; NVIDIA App=NVIDIA; OpenRGB=OpenRGB; RazerAppEngine=Razer Synapse
        RealtekSemiconductorCorp.RealtekAudioControl=Realtek Audio Console; ldcfg=Redragon; RTSS=RivaTuner; SignalRgbLauncher=SignalRGB; SignalRgb=SignalRGB
        DisplayWidgetCenter=DisplayWidget Center; VelocityX=VelocityX; avpui=Kaspersky; 12030rocksdanister.LivelyWallpaper=Lively Wallpaper
        PrimoDock=PrimoDock; WinRAR=WinRAR; windhawk=Windhawk
        """);

    static Dictionary<string, string> Parse(string table)
    {
        var known = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in table.Split([';', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var cut = entry.IndexOf('=');
            known[entry[..cut]] = entry[(cut + 1)..];
        }
        return known;
    }

    /// <summary>O icone do pack para um programa, ou null se nao houver.</summary>
    public static ImageSource? For(string key, string? name)
    {
        if (!Settings.Current.IconPack || !Directory.Exists(Folder)) return null;
        var id = IdOf(key);
        string?[] names = [name, id, Known.GetValueOrDefault(id), KnownGame(key)];
        foreach (var n in names)
        {
            if (string.IsNullOrWhiteSpace(n) || n.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) continue;
            var file = Path.Combine(Folder, n + ".png");
            if (File.Exists(file) && Load(file) is { } image) return image;
        }
        return null;
    }

    static string IdOf(string key)
    {
        if (key.Contains(":\\")) return Path.GetFileNameWithoutExtension(key);
        var bang = key.IndexOf('!');
        if (bang < 0) return key; // app instalado pelo Chrome
        var family = key[..bang]; // nome_assinatura
        var cut = family.LastIndexOf('_');
        return cut > 0 ? family[..cut] : family;
    }

    /// <summary>O executavel dos jogos muda de nome entre versoes; a pasta de instalacao nao.</summary>
    static string? KnownGame(string key)
    {
        string[] games = ["Path of Exile 2", "Delta Force", "Rogue Tower", "Satisfactory", "Icarus"];
        return games.FirstOrDefault(g => key.Contains($@"\{g}\", StringComparison.OrdinalIgnoreCase))
            ?? (key.EndsWith(@"\Microsoft Visual Studio\Installer\setup.exe", StringComparison.OrdinalIgnoreCase) ? "Visual Studio Installer" : null);
    }

    public static ImageSource? Load(string file)
    {
        try
        {
            var image = new BitmapImage();
            using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.DecodePixelWidth = 288;
                image.StreamSource = stream;
                image.EndInit();
            }
            return Trim(new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or FileFormatException) { return null; }
    }

    /// <summary>
    /// Os icones do Mac tem uma folga em volta. Corta parte dela para o desenho ocupar 89% do espaco, como o botao Iniciar;
    /// o que sobra e o lugar da sombra.
    /// </summary>
    static BitmapSource Trim(BitmapSource image)
    {
        int w = image.PixelWidth, h = image.PixelHeight, left = w, top = h, right = -1, bottom = -1;
        var pixels = new byte[w * h * 4];
        image.CopyPixels(pixels, w * 4, 0);
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                if (pixels[(y * w + x) * 4 + 3] < 200) continue; // transparente ou sombra
                left = Math.Min(left, x);
                right = Math.Max(right, x);
                top = Math.Min(top, y);
                bottom = y;
            }
        var side = (int)Math.Round(Math.Max(right - left, bottom - top) / 0.89);
        if (right < 0 || side >= Math.Min(w, h)) { image.Freeze(); return image; }
        var cropped = new CroppedBitmap(image, new Int32Rect(
            Math.Clamp((left + right - side) / 2, 0, w - side), Math.Clamp((top + bottom - side) / 2, 0, h - side), side, side));
        cropped.Freeze();
        return cropped;
    }

    /// <summary>Avisa quando a pasta muda, para um icone exportado de novo aparecer na hora.</summary>
    public static void Watch()
    {
        if (_watcher is not null) return;
        Directory.CreateDirectory(Folder);
        var settle = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) }; // espera a copia terminar
        settle.Tick += (_, _) => { settle.Stop(); Changed?.Invoke(); };
        void Touch() => settle.Dispatcher.BeginInvoke(() => { settle.Stop(); settle.Start(); });
        _watcher = new FileSystemWatcher(Folder, "*.png");
        _watcher.Changed += (_, _) => Touch();
        _watcher.Created += (_, _) => Touch();
        _watcher.Deleted += (_, _) => Touch();
        _watcher.Renamed += (_, _) => Touch();
        _watcher.EnableRaisingEvents = true;
    }
}
