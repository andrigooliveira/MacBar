using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace MacBar;

/// <summary>Lixeira na ponta da dock: troca o icone quando enche ou esvazia.</summary>
public sealed class Trash
{
    [StructLayout(LayoutKind.Sequential)] struct INFO { public int Size; public long Bytes, Items; }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHQueryRecycleBinW(string? root, ref INFO info);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHEmptyRecycleBinW(IntPtr owner, string? root, uint flags);

    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(5) };
    public DockItem Item { get; } = new(DockItem.TrashKey, Tr("Lixeira"));
    public bool HasItems { get; private set; }

    public Trash()
    {
        _timer.Tick += (_, _) => Check();
        _timer.Start();
        Check();
    }

    public void Stop() => _timer.Stop();

    async void Check()
    {
        var full = await Task.Run(Query);
        if (full == HasItems) return;
        HasItems = full;
        Item.ReloadIcon();
    }

    static bool Query()
    {
        var info = new INFO { Size = Marshal.SizeOf<INFO>() };
        return SHQueryRecycleBinW(null, ref info) == 0 && info.Items > 0;
    }

    /// <summary>O proprio Windows pergunta antes de apagar.</summary>
    public async void Empty()
    {
        await Task.Run(() => SHEmptyRecycleBinW(IntPtr.Zero, null, 0));
        Check();
    }
}
