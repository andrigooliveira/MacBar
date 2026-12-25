using System.Windows.Controls;

namespace MacBar;

/// <summary>As pastas na ponta da dock, antes da lixeira.</summary>
public partial class Dock
{
    FolderStack? _stack;

    void SyncFolders()
    {
        for (var i = _tail.Count - 1; i >= 0; i--)
            if (_tail[i].IsFolder && !Folders.All.Exists(f => f.Path == _tail[i].Key)) _tail.RemoveAt(i);
        for (var i = 0; i < Folders.All.Count; i++)
        {
            var path = Folders.All[i].Path;
            if (!_tail.Any(t => t.Key == path)) _tail.Insert(i, new DockItem(path) { IsFolder = true });
        }
        UpdateDivider();
        Animate();
    }

    void CloseStack() => _stack?.CloseOnce();

    async void OpenStack(DockItem item)
    {
        if (!Centers().TryGetValue(item, out var center)) return;
        var (m, scale) = Area;
        var stack = _stack = new FolderStack(item, (m, scale), m.Left / scale + center * _size, m.Bottom / scale - PreviewLift);
        stack.Closed += (_, _) => { if (_stack == stack) _stack = null; };
        await stack.Open();
    }

    void AddFolderMenu(ContextMenu menu, DockItem item)
    {
        var folder = Folders.Find(item.Key);
        void Choice(string icon, string text, bool on, DockFolder change) => menu.Add(icon, text, () => Folders.Update(change), on ? "✓" : "");
        menu.AddSeparator();
        Choice("speed", Tr("Leque ou Grade, o que Couber"), folder.View == StackView.Auto, folder with { View = StackView.Auto });
        Choice("layers", Tr("Sempre em Leque"), folder.View == StackView.Fan, folder with { View = StackView.Fan });
        Choice("apps", Tr("Sempre em Grade"), folder.View == StackView.Grid, folder with { View = StackView.Grid });
        menu.AddSeparator();
        Choice("clock", Tr("Mais Recentes Primeiro"), folder.Sort == StackSort.Recent, folder with { Sort = StackSort.Recent });
        Choice("tag", Tr("Em Ordem Alfabética"), folder.Sort == StackSort.Name, folder with { Sort = StackSort.Name });
        menu.AddSeparator();
    }
}
