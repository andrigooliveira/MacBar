using System.IO;
using System.Text.RegularExpressions;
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
        tor=Tor Browser; zen=Zen Browser; iexplore=Internet Explorer
        TelegramMessengerLLP.TelegramDesktop=Telegram; ms-teams=Microsoft Teams; Teams=Microsoft Teams; MSTeams=Microsoft Teams; Microsoft.SkypeApp=Skype; Weixin=WeChat
        ts3client_win64=TeamSpeak; CiscoCollabHost=Webex
        FACEBOOK.317180B0BB486=Messenger; Facebook.InstagramBeta=Instagram; BytedancePte.Ltd.TikTok=TikTok; 4DF9E0F8.Netflix=Netflix; AmazonVideo.PrimeVideo=Prime Video; Disney.37853FC22B2CE=Disney+
        OpenAI.ChatGPT-Desktop=ChatGPT; ollama app=Ollama; Microsoft.Copilot=Microsoft Copilot
        Code=Visual Studio Code; devenv=Visual Studio; Ssms=SQL Server Management Studio; sublime_text=Sublime Text; sublime_merge=Sublime Merge; idea64=IntelliJ IDEA; pycharm64=PyCharm; webstorm64=WebStorm
        phpstorm64=PhpStorm; clion64=CLion; goland64=GoLand; rider64=Rider; rubymine64=RubyMine; datagrip64=DataGrip; studio64=Android Studio; jetbrains-toolbox=JetBrains Toolbox; netbeans64=NetBeans
        GitHubDesktop=GitHub; GitExtensions=Git Extensions; Docker Desktop=Docker; MySQLWorkbench=MySQL
        MongoDBCompass=MongoDB; xampp-control=XAMPP; wezterm-gui=WezTerm; Arduino IDE=Arduino
        gvim=Vim; Unity Hub=Unity; UnrealEditor=Unreal Engine; UE4Editor=Unreal Engine; RobloxStudioBeta=Roblox Studio; RobloxPlayerBeta=Roblox
        soffice=LibreOffice; swriter=LibreOffice Writer; scalc=LibreOffice Calc; simpress=LibreOffice Impress; FoxitPDFReader=Foxit PDF Reader; Microsoft.Todos=Microsoft To Do; PBIDesktop=Power BI
        Resolve=DaVinci Resolve; acad=AutoCAD
        CorelDRW=CorelDRAW; bambu-studio=Bambu Lab; prusa-slicer=PrusaSlicer
        vlc=VLC media player; Plex Media Player=Plex; stremio-shell-ng=Stremio; Jellyfin Media Player=Jellyfin; Streamlabs OBS=Streamlabs; Streamlabs Desktop=Streamlabs; StreamDeck=Elgato
        AppleInc.iTunes=iTunes; AppleInc.AppleMusicWin=Apple Music; AppleInc.AppleTVWin=Apple TV; AppleInc.iCloud=iCloud; MuseScore4=MuseScore; GuitarPro=Guitar Pro
        7zFM=7-Zip; transmission-qt=Transmission; MEGAsync=MEGA; localsend_app=LocalSend; TreeSizeFree=TreeSize
        ProtonVPN=Proton VPN; ProtonVPN.Client=Proton VPN; Mullvad VPN=Mullvad; openvpn-gui=OpenVPN
        tailscale-ipn=Tailscale; mbam=Malwarebytes; AvastUI=Avast; AVGUI=AVG; Microsoft.6365217CE6EB4=Microsoft Defender
        CCleaner64=CCleaner; AutoHotkeyUX=AutoHotkey; vmware=VMware Workstation; vmplayer=VMware Workstation
        RiotClientUx=Riot Games; RiotClientServices=Riot Games; Riot Client=Riot Games; LeagueClientUx=League of Legends; VALORANT-Win64-Shipping=Valorant; itch=Itch.io; Heroic=Heroic Games Launcher
        Modrinth App=Modrinth; MinecraftLauncher=Minecraft; Microsoft.4297127D64EC6=Minecraft; Microsoft.MinecraftUWP=Minecraft; cs2=Counter-Strike; dota2=Dota 2
        FortniteClient-Win64-Shipping=Fortnite; GenshinImpact=Genshin Impact; RocketLeague=Rocket League; Overwatch=Overwatch 2; r5apex=Apex Legends; GTA5=Grand Theft Auto V; Cyberpunk2077=Cyberpunk 2077; eldenring=ELDEN RING; witcher3=The Witcher 3; SkyrimSE=Skyrim; Fallout4=Fallout 4; TslGame=PUBG
        lghub=Logitech G HUB; iCUE=Corsair; SteelSeriesGG=Steelseries; SteelSeriesEngine=Steelseries; NZXT CAM=NZXT; ArmouryCrate=Republic of Gamers; HyperX NGENUITY=HyperX
        Microsoft.Windows.Photos=Fotos; Microsoft.BingWeather=Clima; Microsoft.windowscommunicationsapps=Email; Microsoft.OutlookForWindows=Outlook; Microsoft.People=Pessoas; Microsoft.WindowsMaps=Mapas; Microsoft.GetHelp=Obter Ajuda
        Microsoft.WindowsFeedbackHub=Hub de Comentários; Microsoft.YourPhone=Vincular ao Celular; Microsoft.ZuneVideo=Filmes e TV; Microsoft.Whiteboard=Quadro de Comunicações; Microsoft.Getstarted=Dicas; MicrosoftCorporationII.QuickAssist=Assistência Rápida
        Microsoft.MicrosoftSolitaireCollection=Solitaire; Microsoft.PowerAutomateDesktop=Power Automate; Microsoft.MicrosoftOfficeHub=Microsoft 365; Microsoft.MicrosoftJournal=Diário; MicrosoftCorporationII.MicrosoftFamily=Família
        cmd=Prompt de Comando; regedit=Editor do Registro; cleanmgr=Limpeza de Disco; perfmon=Monitor de Recursos; resmon=Monitor de Recursos; msinfo32=Informações do Sistema; mstsc=Conexão de Área de Trabalho Remota; magnify=Lupa; narrator=Narrador
        osk=Teclado Virtual; charmap=Mapa de Caracteres; eventvwr=Visualizador de Eventos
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
        string?[] names = [name, id, Known.GetValueOrDefault(id), KnownGame(key), Plain(name)];
        foreach (var n in names)
        {
            if (string.IsNullOrWhiteSpace(n) || n.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) continue;
            var file = Path.Combine(Folder, n + ".png");
            if (File.Exists(file) && Load(file) is { } image) return image;
        }
        return null;
    }

    /// <summary>O nome sem versao e sem o que vem entre parenteses: "Blender 4.5" e "Notepad++ (64-bit)".</summary>
    static string? Plain(string? name) => name is null ? null : Regex.Replace(name, @"(\s+v?\d+(\.\d+)*|\s*\([^)]*\))+$", "");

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
