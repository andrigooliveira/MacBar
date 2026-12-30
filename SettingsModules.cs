using System.Windows;
using System.Windows.Controls;

namespace MacBar;

/// <summary>A secao Modulos: os outros apps Mac e o que cada um faz junto com o MacBar.</summary>
public partial class SettingsWindow
{
    bool _linking;

    void PaintModules()
    {
        Paint(Modules.Files, FilesIcon, FilesRows, FilesOpen, FilesGet);
        Paint(Modules.Tasks, TaskIcon, TasksRows, TasksOpen, TasksGet);
        if (!_linking) FilesBox.IsChecked = FileManager.Replaced;
        // O MacTV ainda nao tem de onde baixar: so aparece para quem ja o tem.
        var tv = ScreenScenes.App;
        ScenesGroup.Visibility = tv is null ? Visibility.Collapsed : Visibility.Visible;
        if (tv is not null) Dress(TVIcon, tv);
    }

    /// <summary>Sem o app no computador, no lugar das opcoes fica por onde baixar.</summary>
    static void Paint(string? app, Image icon, UIElement rows, UIElement open, UIElement get)
    {
        rows.Visibility = open.Visibility = app is null ? Visibility.Collapsed : Visibility.Visible;
        get.Visibility = app is null ? Visibility.Visible : Visibility.Collapsed;
        if (app is not null) Dress(icon, app);
    }

    static void Dress(Image icon, string app)
    {
        if (icon.Tag as string == app || ShellApi.Icon(app, 96) is not { } picture) return;
        icon.Source = picture;
        icon.Tag = app;
    }

    void OnOpenFiles(object s, RoutedEventArgs e) { if (Modules.Files is { } app) Ui.Run(app); }
    void OnOpenTasks(object s, RoutedEventArgs e) { if (Modules.Tasks is { } app) Ui.Run(app); }
    void OnGetFiles(object s, RoutedEventArgs e) => Ui.Run(Modules.FilesPage);
    void OnGetTasks(object s, RoutedEventArgs e) => Ui.Run(TaskManager.Page);
    void OnScenes(object s, RoutedEventArgs e) => ScreenScenes.Edit();
    void OnScenesWidget(object s, RoutedEventArgs e) => ScreenScenes.EditWidget();

    /// <summary>Quem liga e desliga e o proprio MacFiles; aqui so se pede e se espera ele terminar.</summary>
    async void OnFilesBox(object s, RoutedEventArgs e)
    {
        if (_linking || Modules.Files is not { } app) { PaintModules(); return; }
        var on = FilesBox.IsChecked == true;
        _linking = true;
        FilesBox.IsEnabled = false;
        Ui.Run(app, on ? "--ligar-pastas" : "--desligar-pastas");
        for (var i = 0; i < 25 && FileManager.Replaced != on; i++) await Task.Delay(200);
        _linking = false;
        FilesBox.IsEnabled = true;
        PaintModules();
    }
}
