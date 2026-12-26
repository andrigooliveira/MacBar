using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace MacBar;

/// <summary>Os icones dos programas dentro de uma pasta da dock: os mesmos da dock, e trocados pelo botao direito.</summary>
public sealed partial class FolderStack
{
    /// <summary>Le o disco: usar fora da thread da tela. Arquivos e subpastas ficam com a miniatura.</summary>
    static ImageSource? PictureOf(Entry entry, int size) =>
        ProgramOf(entry) is { } key && IconChoices.For(key, entry.Name) is { } icon ? IconPack.Fit(icon, size) : ShellApi.Thumbnail(entry.Path, size);

    static string? ProgramOf(Entry entry) => entry.IsFolder ? null : Facts.KeyOf(entry.Path);

    void AddMenu(Button item, Entry entry, Image image) => item.MouseRightButtonUp += (_, e) =>
    {
        if (ProgramOf(entry) is not { } key) return;
        e.Handled = true;
        var menu = new ContextMenu { Placement = PlacementMode.MousePoint, PlacementTarget = this, HorizontalOffset = -Ui.MenuHalo.Left, VerticalOffset = -Ui.MenuHalo.Top };
        menu.Add("open", Tr("Abrir"), () => Launch(entry.Path));
        menu.AddSeparator();
        menu.Add("picture", Tr("Trocar Ícone…"), () => { CloseOnce(); IconsWindow.Open(key, entry.Name); });
        if (IconChoices.Look(key, entry.Name).Source != IconSource.Auto)
            menu.Add("restart", Tr("Voltar ao Ícone Automático"), () => { IconChoices.UseAuto(key); LoadImages([(entry, image)], _turn); });
        menu.IsOpen = true;
    };
}
