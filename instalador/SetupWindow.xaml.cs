using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace MacBar.Setup;

/// <summary>As tres telas: escolher instalar ou remover, as opcoes e o progresso.</summary>
public partial class SetupWindow : Window
{
    readonly string? _installed = Installer.Installed;
    string _folder;
    bool _removing, _busy, _failed;

    public SetupWindow()
    {
        InitializeComponent();
        _folder = _installed ?? Places.DefaultTarget;
        VersionText.Text = "Versão " + Installer.Version;
        InstallButton.Content = _installed is null ? "Instalar" : "Atualizar";
        if (!Installer.HasPackage)
        {
            Title = "Desinstalador do MacBar";
            InstallButton.Visibility = Visibility.Collapsed;
            RemoveButton.Margin = new(0);
        }
        Caption.Text = Title;
        RemoveButton.IsEnabled = _installed is not null;
        if (_installed is null) RemoveButton.ToolTip = "O MacBar não está instalado";
        ToolTipService.SetShowOnDisabled(RemoveButton, true);
        StartupBox.IsChecked = Places.StartsWithWindows;
        if (_installed is not null) DesktopBox.IsChecked = Places.OnDesktop; // atualizar nao traz de volta um atalho apagado
        KeyDown += (_, e) => { if (e.Key == Key.Escape && Welcome.IsVisible) Close(); };
        Loaded += (_, _) => (Installer.HasPackage ? InstallButton : RemoveButton).Focus();
        Closing += (_, e) => e.Cancel = _busy; // no meio da copia, sobraria um app pela metade
    }

    // ---- Janela ----

    void OnDrag(object s, MouseButtonEventArgs e) => DragMove();
    void OnMinimize(object s, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    void OnClose(object s, RoutedEventArgs e) => Close();
    void OnAuthor(object s, RoutedEventArgs e) { using (Process.Start(new ProcessStartInfo("https://github.com/andrigooliveira") { UseShellExecute = true })) { } }

    /// <summary>A tela nova entra deslizando, como no assistente do Mac.</summary>
    void Show(Grid page, bool back = false)
    {
        foreach (var p in new[] { Welcome, Options, Working }) p.Visibility = p == page ? Visibility.Visible : Visibility.Collapsed;
        var slide = new TranslateTransform();
        page.RenderTransform = slide;
        var time = TimeSpan.FromMilliseconds(240);
        slide.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(back ? -36 : 36, 0, time) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        page.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, time));
    }

    // ---- Tela 1 e 2 ----

    void OnInstall(object s, RoutedEventArgs e) => ShowOptions(removing: false);
    void OnRemove(object s, RoutedEventArgs e) => ShowOptions(removing: true);
    void OnBack(object s, RoutedEventArgs e) => Show(Welcome, back: true);

    void ShowOptions(bool removing, bool back = false)
    {
        _removing = removing;
        if (removing) _folder = _installed!;
        OptionsTitle.Text = removing ? "Desinstalar o MacBar" : "Como você quer instalar?";
        OptionsText.Text = removing ? "O app e os atalhos dele saem do computador, e a barra do Windows volta." : "Escolha a pasta e os atalhos.";
        InstallRows.Visibility = removing ? Visibility.Collapsed : Visibility.Visible;
        RemoveRows.Visibility = removing ? Visibility.Visible : Visibility.Collapsed;
        PickButton.Visibility = removing || _installed is not null ? Visibility.Collapsed : Visibility.Visible;
        NoteText.Text = !removing && Dotnet.Missing ? "O MacBar precisa do .NET 11, que falta neste computador. Ele será baixado da Microsoft (cerca de 60 MB), e o Windows vai pedir sua permissão." : "";
        GoButton.Content = removing ? "Desinstalar" : _installed is null ? "Instalar" : "Atualizar";
        ShowFolder();
        Show(Options, back);
        GoButton.Focus();
    }

    void ShowFolder()
    {
        PathText.Text = _folder;
        PathText.ToolTip = _folder;
    }

    void OnPick(object s, RoutedEventArgs e)
    {
        if (FolderPicker.Pick(new WindowInteropHelper(this).Handle) is not { } folder) return;
        _folder = Installer.Fit(folder);
        ShowFolder();
    }

    // ---- Tela 3 ----

    async void OnGo(object s, RoutedEventArgs e)
    {
        _busy = true;
        CloseLight.IsEnabled = false;
        FromImage.Source = Picture(_removing ? "Folder" : "Logo");
        ToImage.Source = Picture(_removing ? "Bin" : "Folder");
        Badge.Visibility = Visibility.Collapsed;
        FromImage.Visibility = Arrow.Visibility = ToImage.Visibility = BarRow.Visibility = PercentText.Visibility = Visibility.Visible;
        DoneRow.Visibility = Visibility.Hidden;
        WorkTitle.Text = _removing ? "Desinstalando o MacBar" : _installed is null ? "Instalando o MacBar" : "Atualizando o MacBar";
        BarFill.BeginAnimation(WidthProperty, null);
        BarFill.Width = 0;
        Report(0, "Preparando…");
        RunArrow(true);
        Show(Working);
        string? problem = null;
        void Progress(double p, string text) => Dispatcher.BeginInvoke(new Action(() => { if (_busy) Report(p, text); }));
        try
        {
            if (_removing) await Installer.Uninstall(_folder, DataBox.IsChecked == true, Progress);
            else await Installer.Install(_folder, DesktopBox.IsChecked == true, StartupBox.IsChecked == true, Progress);
            await Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.Background); // os ultimos avisos da fila
            await System.Threading.Tasks.Task.Delay(450); // a barra termina de encher
        }
        catch (SetupException x) { problem = x.Message; }
        finally
        {
            _busy = false;
            CloseLight.IsEnabled = true;
            RunArrow(false);
        }
        Finish(problem);
    }

    ImageSource Picture(string name) => (ImageSource)FindResource(name);

    void Report(double done, string text)
    {
        WorkText.Text = text;
        PercentText.Text = $"{done * 100:0}%";
        BarFill.BeginAnimation(WidthProperty, new DoubleAnimation(BarRow.Width * done, TimeSpan.FromMilliseconds(260)) { EasingFunction = new QuadraticEase() });
        AutomationProperties.SetName(BarRow, PercentText.Text);
    }

    /// <summary>As setas acendem uma depois da outra.</summary>
    void RunArrow(bool on)
    {
        for (var i = 0; i < Arrow.Children.Count; i++)
        {
            var pulse = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromSeconds(1.2), RepeatBehavior = RepeatBehavior.Forever };
            foreach (var (at, value) in new[] { (0.0, 0.25), (0.2 + i * 0.2, 1.0), (0.6 + i * 0.2, 0.25), (1.2, 0.25) })
                pulse.KeyFrames.Add(new LinearDoubleKeyFrame(value, TimeSpan.FromSeconds(at)));
            ((Path)Arrow.Children[i]).BeginAnimation(OpacityProperty, on ? pulse : null);
        }
    }

    void Finish(string? problem)
    {
        _failed = problem is not null;
        FromImage.Visibility = Arrow.Visibility = ToImage.Visibility = BarRow.Visibility = PercentText.Visibility = Visibility.Collapsed;
        BadgeImage.Source = Picture("Logo");
        BadgeCircle.Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString(_failed ? "#FF453A" : "#30C552"));
        BadgeMark.Data = Geometry.Parse(_failed ? "M20,11V21M20,28V28.1" : "M12.5,20.5L18,26L28,15");
        Badge.Visibility = Visibility.Visible;
        var pop = new DoubleAnimation(0.7, 1, TimeSpan.FromMilliseconds(380)) { EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.5 } };
        Badge.RenderTransform.BeginAnimation(ScaleTransform.ScaleXProperty, pop);
        Badge.RenderTransform.BeginAnimation(ScaleTransform.ScaleYProperty, pop);

        WorkTitle.Text = _failed ? "Não deu certo" : _removing ? "MacBar desinstalado" : "Tudo pronto!";
        WorkText.Text = problem ?? (_removing ? "Valeu por ter usado." : "O MacBar está instalado e pode ser aberto agora.");
        NextButton.Content = _failed ? "Voltar" : "Abrir o MacBar";
        NextButton.Visibility = _failed || !_removing ? Visibility.Visible : Visibility.Collapsed;
        DoneRow.Visibility = Visibility.Visible;
        (NextButton.IsVisible ? NextButton : FinishButton).Focus();
    }

    void OnNext(object s, RoutedEventArgs e)
    {
        if (_failed) { ShowOptions(_removing, back: true); return; }
        Installer.OpenApp(_folder);
        Close();
    }
}
