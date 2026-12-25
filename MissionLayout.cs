using System.Windows;

namespace MacBar;

/// <summary>Reparte as janelas em fileiras, todas com a mesma reducao: a maior continua a maior.</summary>
public static class MissionLayout
{
    const double Smallest = 420; // uma janelinha nao pode virar um ponto

    /// <param name="windows">Onde cada janela esta agora.</param>
    /// <param name="room">O espaco livre.</param>
    /// <param name="gap">Entre uma e outra; label: a altura do nome embaixo de cada uma.</param>
    public static Rect[] Arrange(IReadOnlyList<Rect> windows, Rect room, double gap, double label, double pixel = 1)
    {
        if (windows.Count == 0) return [];
        var sizes = windows.Select(w =>
        {
            var grow = Math.Max(1, Smallest * pixel / Math.Max(1, Math.Max(w.Width, w.Height)));
            return new Size(Math.Max(1, w.Width * grow), Math.Max(1, w.Height * grow));
        }).ToArray();
        var order = Enumerable.Range(0, windows.Count).OrderBy(i => windows[i].Y + windows[i].Height / 2).ToList();
        (double Scale, List<List<int>> Rows) best = (0, []);
        for (var count = 1; count <= windows.Count; count++)
        {
            var rows = Split(order, sizes, count);
            var across = rows.Min(r => (room.Width - gap * (r.Count - 1)) / r.Sum(i => sizes[i].Width));
            var down = (room.Height - gap * (rows.Count - 1) - label * rows.Count) / rows.Sum(r => r.Max(i => sizes[i].Height));
            var scale = Math.Min(0.82, Math.Min(across, down));
            if (scale > best.Scale * 1.02) best = (scale, rows); // empate: menos fileiras
        }
        var result = new Rect[windows.Count];
        if (best.Rows.Count == 0) return result;
        var total = best.Rows.Sum(r => r.Max(i => sizes[i].Height) * best.Scale + label) + gap * (best.Rows.Count - 1);
        var y = room.Y + (room.Height - total) / 2;
        foreach (var row in best.Rows)
        {
            var height = row.Max(i => sizes[i].Height) * best.Scale;
            var x = room.X + (room.Width - row.Sum(i => sizes[i].Width * best.Scale) - gap * (row.Count - 1)) / 2;
            foreach (var i in row.OrderBy(i => windows[i].X + windows[i].Width / 2))
            {
                double w = sizes[i].Width * best.Scale, h = sizes[i].Height * best.Scale;
                result[i] = new(x, y + height - h, w, h); // os nomes da fileira ficam na mesma linha
                x += w + gap;
            }
            y += height + label + gap;
        }
        return result;
    }

    /// <summary>Fileiras de larguras parecidas, sem deixar nenhuma vazia.</summary>
    static List<List<int>> Split(List<int> order, Size[] sizes, int count)
    {
        var target = order.Sum(i => sizes[i].Width) / count;
        List<List<int>> rows = [[]];
        double used = 0;
        for (var n = 0; n < order.Count; n++)
        {
            var width = sizes[order[n]].Width;
            var left = order.Count - n;
            var missing = count - rows.Count;
            if (rows[^1].Count > 0 && missing > 0 && (left <= missing || used + width / 2 > target * rows.Count)) rows.Add([]);
            rows[^1].Add(order[n]);
            used += width;
        }
        return rows;
    }
}
