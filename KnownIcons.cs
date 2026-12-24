namespace MacBar;

/// <summary>Programas cujo executavel (sem ".exe") ou pacote da Store nao lembra o nome do icone.</summary>
public static class KnownIcons
{
    static readonly Dictionary<string, string> Table = Parse("""
        Microsoft.Office.OneNote.MemoryPreview=Notas Autoadesivas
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

    public static string? For(string id) => Table.GetValueOrDefault(id);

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
}
