using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Interop;
using System.Windows.Threading;

namespace MacBar;

public partial class SettingsWindow : Window
{
    static SettingsWindow? _open;

    SettingsWindow()
    {
        InitializeComponent();
        Lang.Apply(this);
        ShowLanguage();
        DataContext = Settings.Current;
        MaxHeight = SystemParameters.WorkArea.Height; // em telas baixas a janela encolhe, e o resto rola
        InitSearch();
        VersionText.Text = Tr("Versão {0}", Updater.Current);
        OfferUpdate();
        Updater.Found += OfferUpdate;
        Closed += (_, _) => Updater.Found -= OfferUpdate;
        GlassBox.IsEnabled = GlassPane.Supported;
        PaintGlassRows();
        PaintTasks();
        Activated += (_, _) => PaintTasks(); // pode ter sido instalado agora
        WatchSample();
        Settings.Changed += PaintGlassRows;
        Theme.Changed += PaintTitleBar;
        Closed += (_, _) => { Theme.Changed -= PaintTitleBar; Settings.Changed -= PaintGlassRows; _open = null; Lean.Rest(); };
    }

    readonly DispatcherTimer _sample = new() { Interval = TimeSpan.FromMilliseconds(90) };

    /// <summary>Com a amostra ligada, cada ajuste do iniciar aparece na hora.</summary>
    void WatchSample()
    {
        bool Wanted() => SampleBox.IsChecked == true && StartLookTab.IsSelected && WindowState != WindowState.Minimized;
        _sample.Tick += (_, _) => { _sample.Stop(); Launchpad.Sample(Wanted() ? this : null); };
        SampleBox.Click += (_, _) => _sample.Start();
        Tabs.SelectionChanged += (_, _) => _sample.Start();
        StateChanged += (_, _) => _sample.Start();
        Settings.Changed += Again;
        Closed += (_, _) => { Settings.Changed -= Again; _sample.Stop(); Launchpad.Sample(null); };
        void Again() { if (Wanted()) { _sample.Stop(); _sample.Start(); } }
    }

    void PaintGlassRows() => GlassRows.Visibility = GlassPlaces.Visibility = GlassPane.Active ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Sem o MacTask no computador, no lugar da chave fica por onde baixar.</summary>
    void PaintTasks()
    {
        TasksBox.Visibility = TaskManager.HasMacTask ? Visibility.Visible : Visibility.Collapsed;
        TasksGet.Visibility = TaskManager.HasMacTask ? Visibility.Collapsed : Visibility.Visible;
    }

    void OnGetTasks(object s, RoutedEventArgs e) => Ui.Run(TaskManager.Page);

    public static void Open()
    {
        if (_open is null) { _open = new SettingsWindow(); _open.Show(); }
        if (_open.WindowState == WindowState.Minimized) _open.WindowState = WindowState.Normal;
        _open.Activate();
    }

    public static void OpenDock()
    {
        Open();
        _open!.Tabs.SelectedItem = _open.DockTab;
    }

    public static void OpenKeys()
    {
        Open();
        _open!.Tabs.SelectedItem = _open.KeysTab;
    }

    public static void OpenBar()
    {
        Open();
        _open!.Tabs.SelectedItem = _open.BarTab;
    }

    void OnBarPreset(object s, RoutedEventArgs e) => Settings.Current.UseBarPreset((string)((FrameworkElement)s).Tag);
    void OnStartPreset(object s, RoutedEventArgs e) => Settings.Current.UseStartPreset((string)((FrameworkElement)s).Tag);
    void OnResetStart(object s, RoutedEventArgs e) => Settings.Current.ResetStart();
    void OnResetBar(object s, RoutedEventArgs e) => Settings.Current.ResetBar();
    void OnResetGlass(object s, RoutedEventArgs e) => Settings.Current.ResetGlass();
    void OnPreset(object s, RoutedEventArgs e) => Settings.Current.UsePreset((string)((FrameworkElement)s).Tag);
    void OnExport(object s, RoutedEventArgs e) => Backup.AskExport(this);
    void OnImport(object s, RoutedEventArgs e) => Backup.AskImport(this);
    void OnWelcome(object s, RoutedEventArgs e) => Welcome.Open();
    void OnAddFolder(object s, RoutedEventArgs e) => Folders.Choose();
    void OnResetDock(object s, RoutedEventArgs e) => Settings.Current.ResetDock();

    // ---- Idioma ----

    void ShowLanguage()
    {
        var name = Lang.All.First(l => l.Code == Lang.Code).Name;
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(new Image { Source = Flags.Get(Lang.Code), Height = 14, Margin = new(0, 1, 8, 0) });
        row.Children.Add(new TextBlock { Text = name + "  ⌄" });
        LanguageButton.Content = row;
        System.Windows.Automation.AutomationProperties.SetName(LanguageButton, Tr("Idioma") + ": " + name);
    }

    /// <summary>Cada lingua com o proprio nome, para quem caiu na errada achar a sua.</summary>
    void OnLanguage(object s, RoutedEventArgs e)
    {
        var menu = new ContextMenu();
        foreach (var (code, name, _) in Lang.All)
        {
            var item = menu.Add("globe", name, () => ChangeLanguage(code), code == Lang.Code ? "✓" : "");
            item.Icon = new Image { Source = Flags.Get(code), Width = 20 };
        }
        Kit.Drop(LanguageButton, menu);
    }

    /// <summary>Os textos ja estao espalhados pelas janelas abertas: reabrir e o jeito seguro de trocar todos.</summary>
    void ChangeLanguage(string code)
    {
        if (code == Lang.Code) return;
        try { Lang.Use(code); Lang.Save(); }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException) { MessageBox.Show(this, x.Message, "MacBar"); return; }
        Updater.Restart("--settings");
    }

    /// <summary>Procura; se ja achou, o mesmo botao baixa e instala.</summary>
    void OnCheckUpdate(object s, RoutedEventArgs e)
    {
        if (Updater.Installing) return;
        if (Updater.Available is { } release) InstallUpdate(release); else CheckUpdate();
    }

    async void CheckUpdate()
    {
        UpdateNow.IsEnabled = false;
        UpdateNow.Content = Tr("Procurando…");
        try { if (await Updater.Check() is null) UpdateNow.Content = Tr("Você está na última versão"); }
        catch (Exception x) when (Updater.IsExpected(x))
        {
            UpdateNow.Content = x is HttpRequestException { StatusCode: not null } ? Tr("GitHub ocupado. Tentar mais tarde") : Tr("Sem conexão. Tentar de novo");
        }
        UpdateNow.IsEnabled = true;
        OfferUpdate();
    }

    /// <summary>Com uma versao nova a vista, o botao passa a instalar.</summary>
    void OfferUpdate()
    {
        if (Updater.Available is not { } release) return;
        VersionText.Text = Tr("Versão {0}, com a {1} disponível", Updater.Current, release.Version);
        UpdateNow.Content = Updater.Installing ? Tr("Instalando…") : Tr("Baixar e instalar");
        UpdateNow.IsHitTestVisible = !Updater.Installing; // desligado de vez, o progresso ficaria apagado
        UpdateNow.SetResourceReference(BackgroundProperty, "Accent");
        UpdateNow.Foreground = System.Windows.Media.Brushes.White;
    }

    async void InstallUpdate(Release release)
    {
        UpdateNow.IsHitTestVisible = false;
        UpdateNow.Content = Tr("Baixando…");
        try
        {
            if (await Updater.Install(release, p => UpdateNow.Content = p < 1 ? Tr("Baixando… {0:P0}", p) : Tr("Instalando…"))) Updater.Restart();
        }
        catch (Exception x) when (Updater.IsExpected(x))
        {
            OfferUpdate();
            VersionText.ToolTip = VersionText.Text = Tr("Não deu para atualizar: {0}", x.Message);
            UpdateNow.Content = Tr("Tentar de novo");
        }
    }

    /// <summary>O proprio usuario poe ali um atalho; o app nao se registra sozinho.</summary>
    void OnStartupFolder(object s, RoutedEventArgs e) => Ui.Run(Lean.Tool("explorer.exe"), "shell:startup");

    void OnIcons(object s, RoutedEventArgs e) => IconsWindow.Open();

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        PaintTitleBar();
    }

    void PaintTitleBar() => Ui.PaintTitleBar(this);
}

/// <summary>Liga cada botao de um grupo a um valor da enumeracao.</summary>
public sealed class OptionConverter : IValueConverter
{
    public object Convert(object? value, Type target, object? parameter, CultureInfo culture) => value?.ToString() == parameter as string;

    public object ConvertBack(object? value, Type target, object? parameter, CultureInfo culture) =>
        value is not true ? Binding.DoNothing : target == typeof(string) ? parameter! : Enum.Parse(target, (string)parameter!);
}
