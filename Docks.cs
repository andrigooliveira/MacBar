using System.Windows;

namespace MacBar;

/// <summary>A dock principal e, se ligado nos ajustes, uma em cada um dos outros monitores.</summary>
public static class Docks
{
    static readonly Dictionary<string, Dock> Others = [];

    public static Dock? Main => Application.Current.Windows.OfType<Dock>().FirstOrDefault(d => d.IsMain);

    public static void Start()
    {
        Settings.Changed += Sync;
        Sync();
    }

    /// <summary>Tambem chamado quando um monitor e ligado ou desligado.</summary>
    public static void Sync()
    {
        if (!Settings.Current.DockEverywhere && Others.Count == 0) return;
        var wanted = Settings.Current.DockEverywhere ? Native.Monitors().Where(m => !m.Primary).Select(m => m.Name).ToHashSet() : [];
        foreach (var name in Others.Keys.Except(wanted).ToList())
        {
            Others[name].Close();
            Others.Remove(name);
        }
        foreach (var name in wanted.Except(Others.Keys).ToList())
        {
            Others[name] = new Dock(name);
            Others[name].Show();
        }
    }

    /// <summary>Uma dock mudou os fixados: as outras acompanham.</summary>
    public static void SharePins(Dock from, List<Pin> pins)
    {
        foreach (var dock in Application.Current.Windows.OfType<Dock>().Where(d => d != from).ToList()) dock.LoadPins(pins);
    }
}
