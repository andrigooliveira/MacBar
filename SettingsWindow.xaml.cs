using System.Globalization;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Data;
using System.Windows.Interop;
using System.Windows.Threading;

namespace MacBar;

public partial class SettingsWindow : Window
{
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);
    static SettingsWindow? _open;

    SettingsWindow()
    {
        InitializeComponent();
        DataContext = Settings.Current;
        VersionText.Text = $"Versão {Updater.Current}";
        GlassBox.IsEnabled = GlassPane.Supported;
        PaintGlassRows();
        WatchSample();
        Settings.Changed += PaintGlassRows;
        Theme.Changed += PaintTitleBar;
        Closed += (_, _) => { Theme.Changed -= PaintTitleBar; Settings.Changed -= PaintGlassRows; _open = null; };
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
    void OnResetDock(object s, RoutedEventArgs e) => Settings.Current.ResetDock();

    async void OnCheckUpdate(object s, RoutedEventArgs e)
    {
        UpdateNow.IsEnabled = false;
        UpdateNow.Content = "Procurando…";
        try { UpdateNow.Content = await Updater.Check() is { } release ? $"{release.Version} disponível: veja a seta na barra" : "Você está na última versão"; }
        catch (Exception x) when (Updater.IsExpected(x)) 
        {
            UpdateNow.Content = x is HttpRequestException { StatusCode: not null } ? "GitHub ocupado. Tentar mais tarde" : "Sem conexão. Tentar de novo";
        }
        UpdateNow.IsEnabled = true;
    }

    /// <summary>O proprio usuario poe ali um atalho; o app nao se registra sozinho.</summary>
    void OnStartupFolder(object s, RoutedEventArgs e) => Ui.Run("explorer.exe", "shell:startup");

    void OnIconFolder(object s, RoutedEventArgs e) => Ui.Run("explorer.exe", $"\"{IconPack.Folder}\"");

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        PaintTitleBar();
    }

    void PaintTitleBar()
    {
        const int immersiveDarkMode = 20;
        var dark = Theme.IsLight ? 0 : 1;
        DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, immersiveDarkMode, ref dark, sizeof(int));
    }
}

/// <summary>Liga cada botao de um grupo a um valor da enumeracao.</summary>
public sealed class OptionConverter : IValueConverter
{
    public object Convert(object? value, Type target, object? parameter, CultureInfo culture) => value?.ToString() == parameter as string;

    public object ConvertBack(object? value, Type target, object? parameter, CultureInfo culture) =>
        value is not true ? Binding.DoNothing : target == typeof(string) ? parameter! : Enum.Parse(target, (string)parameter!);
}
