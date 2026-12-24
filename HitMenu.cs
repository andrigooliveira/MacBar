using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace MacBar;

/// <summary>Menu do botao direito nos programas e arquivos do iniciar e da busca.</summary>
public abstract partial class SearchWindow
{
    protected void ShowMenu(Hit hit)
    {
        if (hit.Kind is HitKind.Answer or HitKind.Web) return;
        var m = MenuOf(hit);
        m.Placement = PlacementMode.MousePoint;
        m.PlacementTarget = this;
        m.HorizontalOffset = -Ui.MenuHalo.Left;
        m.VerticalOffset = -Ui.MenuHalo.Top;
        m.IsOpen = true;
    }

    ContextMenu MenuOf(Hit hit)
    {
        var m = new ContextMenu();
        m.Add("open", Tr("Abrir"), () => Leave(() => Finder.Open(hit)));
        if (hit.Kind == HitKind.App) AddAppItems(m, hit);
        else if (hit.Kind == HitKind.File) m.Add("picture", Tr("Abrir Local do Arquivo"), () => Leave(() => ShowInFolder(hit.Key)));
        return m;
    }

    void AddAppItems(ContextMenu m, Hit app)
    {
        var (key, isFile) = Finder.TargetOf(app.Key);
        var file = isFile ? DockItem.FileOf(key) : "";
        if (Path.GetExtension(file).ToLowerInvariant() is ".exe" or ".msc" or ".bat" or ".cmd")
        {
            // Um atalho com argumentos (o prompt do Visual Studio e o cmd com um arquivo) precisa deles.
            var args = Facts.Of(app.Key).Exe == "" ? ShellApi.LinkOf(@"shell:AppsFolder\" + app.Key).Args : "";
            m.Add("unlock", Tr("Abrir como Administrador"), () => Leave(() => Ui.Run(file, args, "runas")));
        }
        m.AddSeparator();
        var pinned = IsPinned(app);
        m.Add(pinned ? "unpin" : "pin", pinned ? Tr("Desafixar do Iniciar") : Tr("Fixar no Iniciar"), () => TogglePin(app));
        if (Application.Current.Windows.OfType<Dock>().FirstOrDefault() is { } dock && !dock.IsPinned(key))
            m.Add("dock", Tr("Manter no Dock"), () => dock.Pin(key, app.Name));
        m.AddSeparator();
        if (isFile) m.Add("picture", Tr("Abrir Local do Arquivo"), () => Leave(() => ShowInFolder(file)));
        m.Add("palette", Tr("Trocar Ícone…"), () => Leave(() => IconsWindow.Open(app.Key, app.Name)));
        m.Add("trash", Tr("Desinstalar…"), () => Leave(() => Ui.Run("ms-settings:appsfeatures")));
    }

    protected virtual bool IsPinned(Hit app) => StartPins.Load().Pins.Any(p => StartPins.Same(p, app));

    protected virtual void TogglePin(Hit app)
    {
        var (pins, fresh) = StartPins.Load();
        if (fresh) StartPins.Fill(pins);
        StartPins.Toggle(pins, app);
        StartPins.Save(pins);
    }

    static void ShowInFolder(string file) => Ui.Run(Lean.Tool("explorer.exe"), $"/select,\"{file}\"");

    protected void Leave(Action then)
    {
        CloseOnce();
        then();
    }
}
