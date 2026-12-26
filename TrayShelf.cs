using System.Collections.ObjectModel;

namespace MacBar;

/// <summary>
/// Onde cada icone da bandeja fica: antes da seta, e some quando a bandeja recolhe, ou depois dela, sempre a vista.
/// A ordem lembra tambem dos apps fechados, para cada um voltar ao seu lugar.
/// </summary>
public static class TrayShelf
{
    static List<string> _order = [];
    static HashSet<string> _kept = [];

    /// <summary>Antes da seta.</summary>
    public static ObservableCollection<TrayIcon> Folded { get; } = [];
    /// <summary>Depois da seta.</summary>
    public static ObservableCollection<TrayIcon> Kept { get; } = [];

    static TrayShelf() => TrayHost.Icons.CollectionChanged += (_, _) => Arrange();

    /// <summary>Le os ajustes. So na abertura: dali em diante, quem muda e esta classe.</summary>
    public static void Load()
    {
        var s = Settings.Current;
        _order = [.. s.TrayOrder.Distinct()];
        _kept = [.. s.TrayKept];
        Arrange();
    }

    static void Arrange()
    {
        // Quem ainda nao tem lugar fica no fim, na ordem em que chegou.
        var icons = TrayHost.Icons.OrderBy(i => _order.IndexOf(i.Key) is var at and >= 0 ? at : int.MaxValue).ToList();
        Fill(Folded, icons.Where(i => !_kept.Contains(i.Key)).ToList());
        Fill(Kept, icons.Where(i => _kept.Contains(i.Key)).ToList());
    }

    /// <summary>Muda so o que for preciso, para os outros icones nao serem recriados.</summary>
    static void Fill(ObservableCollection<TrayIcon> row, List<TrayIcon> wanted)
    {
        for (var i = row.Count - 1; i >= 0; i--)
            if (!wanted.Contains(row[i])) row.RemoveAt(i);
        for (var i = 0; i < wanted.Count; i++)
        {
            var at = row.IndexOf(wanted[i]);
            if (at < 0) row.Insert(i, wanted[i]);
            else if (at != i) row.Move(at, i);
        }
    }

    /// <summary>Passa o icone para o outro lado da seta, encostado nela.</summary>
    public static void Cross(TrayIcon icon, bool keep)
    {
        Remember();
        _order.Remove(icon.Key);
        if (keep)
        {
            _kept.Add(icon.Key);
            _order.Insert(0, icon.Key);
        }
        else
        {
            _kept.Remove(icon.Key);
            _order.Add(icon.Key);
        }
        Arrange();
    }

    /// <summary>Poe o icone logo antes ou logo depois de um vizinho da mesma fileira.</summary>
    public static void Place(TrayIcon icon, TrayIcon neighbour, bool after)
    {
        Remember();
        _order.Remove(icon.Key);
        _order.Insert(_order.IndexOf(neighbour.Key) + (after ? 1 : 0), icon.Key);
        Arrange();
    }

    /// <summary>Guarda a ordem de agora: sem isto, quem nunca foi arrastado nao teria lugar para comparar.</summary>
    static void Remember() => _order.AddRange(Folded.Concat(Kept).Select(i => i.Key).Except(_order).ToList());

    /// <summary>Grava o que foi arrastado.</summary>
    public static void Save()
    {
        Settings.Current.TrayOrder = [.. _order];
        Settings.Current.TrayKept = [.. _order.Where(_kept.Contains)];
    }
}
