using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

namespace MacBar;

/// <summary>Avisos que estao na central do Windows, agrupados por programa, e o calendario.</summary>
public sealed class NotificationsPanel : StackPanel
{
    record Notice(uint Id, string App, string AppName, string Title, string Body, DateTimeOffset Time);

    static readonly Dictionary<string, DockItem> Apps = []; // carregar um icone e caro
    readonly StackPanel _list = new();
    readonly Button _clear;
    string? _key;
    bool _reading, _again;

    public NotificationsPanel()
    {
        Width = 320;
        _clear = Kit.Plain(Tr("Limpar tudo"), () => Remove(null));
        _clear.VerticalAlignment = VerticalAlignment.Center;
        Children.Add(Kit.Header(Tr("Central de Notificações"), false, _clear, Kit.Round("\uE713", Tr("Configurações de notificação"), () => Kit.Open(this, "ms-settings:notifications"))));
        Children.Add(Kit.Scroll(_list, 420));
        Children.Add(new Border { Height = 8 });
        Children.Add(Kit.Card(new MonthView()));
        Refresh();
        Kit.Every(this, 2, Refresh);
    }

    async void Refresh()
    {
        if (_reading) { _again = true; return; } // a leitura em curso pode ser de antes da limpeza
        _reading = true;
        try
        {
            var notices = await Read();
            var key = notices is null ? "sem acesso" : string.Join(',', notices.Select(n => n.Id)) + "|" + DateTime.Now.ToString("HHmm");
            if (key == _key) return;
            _key = key;
            Draw(notices);
        }
        finally { _reading = false; }
        if (!_again) return;
        _again = false;
        Refresh();
    }

    /// <summary>null quando o Windows nao deixa ler.</summary>
    static async Task<List<Notice>?> Read()
    {
        try
        {
            var listener = UserNotificationListener.Current;
            if (listener.GetAccessStatus() != UserNotificationListenerAccessStatus.Allowed
                && await listener.RequestAccessAsync() != UserNotificationListenerAccessStatus.Allowed) return null;
            var list = new List<Notice>();
            foreach (var n in await listener.GetNotificationsAsync(NotificationKinds.Toast))
            {
                try { if (Parse(n) is { } notice) list.Add(notice); }
                catch (Exception e) when (e is COMException or ArgumentException or InvalidOperationException) { } // sumiu ou o programa foi removido
            }
            return [.. list.OrderByDescending(n => n.Time)];
        }
        catch (Exception e) when (e is COMException or UnauthorizedAccessException) { return null; }
    }

    static Notice? Parse(UserNotification n)
    {
        var texts = n.Notification.Visual.GetBinding(KnownNotificationBindings.ToastGeneric)?.GetTextElements().Select(t => t.Text.Trim()).Where(t => t != "").ToList() ?? [];
        string id = "", name = "";
        try { (id, name) = (n.AppInfo.AppUserModelId, n.AppInfo.DisplayInfo.DisplayName); }
        catch (Exception e) when (e is COMException or NullReferenceException) { } // alguns programas nao se identificam
        if (texts.Count == 0 && name == "") return null;
        return new(n.Id, id, name == "" ? Tr("Outros") : name, texts.FirstOrDefault() ?? Tr("Nova notificação"), string.Join('\n', texts.Skip(1)), n.CreationTime);
    }

    void Draw(List<Notice>? notices)
    {
        _list.Children.Clear();
        _clear.Visibility = notices is { Count: > 0 } ? Visibility.Visible : Visibility.Collapsed;
        if (notices is null)
        {
            _list.Children.Add(Kit.Text(Tr("O Windows não liberou a leitura das notificações."), dim: true));
            _list.Children.Add(Kit.Row(Kit.Text(Tr("Liberar nas configurações…")), Tr("Liberar nas configurações"), () => Kit.Open(this, "ms-settings:privacy-notifications")));
            return;
        }
        if (notices.Count == 0)
        {
            var empty = Kit.Text(Tr("Nenhuma notificação nova"), dim: true);
            empty.HorizontalAlignment = HorizontalAlignment.Center;
            empty.Margin = new(0, 14, 0, 14);
            _list.Children.Add(empty);
            return;
        }
        foreach (var group in notices.GroupBy(n => (n.App, n.AppName)))
        {
            var name = Kit.Section(group.Key.AppName);
            var ids = group.Select(n => n.Id).ToArray();
            var header = Kit.Line(null, name, Kit.Round("\uE8BB", Tr("Limpar {0}", group.Key.AppName), () => Remove(ids), 24));
            header.Margin = new(0, 4, 8, 2);
            _list.Children.Add(header);
            foreach (var n in group) _list.Children.Add(Card(n));
        }
    }

    static DockItem? ItemFor(string id, string name)
    {
        if (id == "") return null;
        if (!Apps.TryGetValue(id, out var item)) Apps[id] = item = new DockItem(id, name);
        return item;
    }

    FrameworkElement Card(Notice n)
    {
        var title = Kit.Text(n.Title, bold: true);
        var texts = new StackPanel { Children = { Kit.Line(null, title, Kit.Text(Ago(n.Time), 11, dim: true)) } };
        if (n.Body != "")
        {
            var body = Kit.Text(n.Body, 12, dim: true);
            body.TextWrapping = TextWrapping.Wrap;
            body.MaxHeight = 66;
            texts.Children.Add(body);
        }
        // O Windows so deixa abrir o programa, nao o ponto exato do aviso.
        UIElement icon = ItemFor(n.App, n.AppName)?.Icon is { } image ? Kit.Picture(image, 32) : Kit.Glyph("\uEA8F", 24);
        texts.Margin = new(10, 0, 0, 0);
        texts.VerticalAlignment = VerticalAlignment.Center;
        var row = Kit.Row(Kit.Line(icon, texts), n.Title, () =>
        {
            if (ItemFor(n.App, n.AppName) is not { } item) return;
            _ = Forget([n.Id]);
            Kit.Leave(this, item.Launch);
        });
        var close = Kit.Round("\uE8BB", Tr("Limpar"), () => Remove([n.Id]), 22);
        close.VerticalAlignment = VerticalAlignment.Top;
        close.Margin = new(0, 4, 2, 0);
        var card = Kit.Card(Kit.Line(null, row, close));
        card.Padding = new(4, 3, 4, 3);
        card.Margin = new(0, 0, 6, 6);
        return card;
    }

    internal static string Ago(DateTimeOffset time)
    {
        var age = DateTimeOffset.Now - time;
        return age.TotalMinutes < 1 ? Tr("agora") : age.TotalHours < 1 ? Tr("{0} min", (int)age.TotalMinutes) : age.TotalDays < 1 ? Tr("{0} h", (int)age.TotalHours) : time.LocalDateTime.ToString(Tr("d MMM"), Lang.Culture);
    }

    /// <summary>Tira da central do Windows tambem. null limpa tudo.</summary>
    async void Remove(uint[]? ids)
    {
        _clear.IsEnabled = false;
        await Forget(ids);
        _clear.IsEnabled = true;
        _key = null;
        Refresh();
    }

    /// <summary>Sempre um por um: ClearNotifications falha com "elemento nao encontrado" em programas fora da loja.</summary>
    static async Task Forget(uint[]? ids)
    {
        try
        {
            var listener = UserNotificationListener.Current;
            ids ??= [.. (await listener.GetNotificationsAsync(NotificationKinds.Toast)).Select(n => n.Id)];
            foreach (var id in ids)
            {
                try { listener.RemoveNotification(id); }
                catch (Exception e) when (e is COMException or ArgumentException) { } // ja tinha sumido
            }
        }
        catch (Exception e) when (e is COMException or UnauthorizedAccessException) { }
    }
}

/// <summary>Um mes do calendario, com o dia de hoje marcado.</summary>
public sealed class MonthView : StackPanel
{
    readonly TextBlock _title = Kit.Text("", bold: true);
    readonly UniformGrid _days = new() { Columns = 7 };
    DateTime _month = new(DateTime.Today.Year, DateTime.Today.Month, 1);

    public MonthView()
    {
        var today = Kit.Row(_title, Tr("Voltar para hoje"), () => { _month = new(DateTime.Today.Year, DateTime.Today.Month, 1); Draw(); });
        Children.Add(Kit.Line(null, today, Kit.Round("\uE70E", Tr("Mês anterior"), () => Move(-1), 28), Kit.Round("\uE70D", Tr("Próximo mês"), () => Move(1), 28)));
        Children.Add(_days);
        MouseWheel += (_, e) => { Move(-Math.Sign(e.Delta)); e.Handled = true; };
        Draw();
    }

    void Move(int months)
    {
        _month = _month.AddMonths(months);
        Draw();
    }

    void Draw()
    {
        var title = _month.ToString(Tr("MMMM 'de' yyyy"), Lang.Culture);
        _title.Text = title[..1].ToUpper(Lang.Culture) + title[1..];
        _days.Children.Clear();
        var format = Lang.Culture.DateTimeFormat;
        var start = (int)format.FirstDayOfWeek; // domingo ou segunda, conforme o pais
        for (var i = 0; i < 7; i++)
        {
            var name = format.ShortestDayNames[(start + i) % 7].ToUpper(Lang.Culture);
            _days.Children.Add(Cell(Lang.Code is "ru" ? name : Lang.Code is "zh" or "ja" ? name[^1..] : name[..1], dim: true, today: false));
        }
        var first = _month.AddDays(-(((int)_month.DayOfWeek - start + 7) % 7));
        for (var i = 0; i < 42; i++)
        {
            var day = first.AddDays(i);
            _days.Children.Add(Cell(day.Day.ToString(), day.Month != _month.Month, day == DateTime.Today));
        }
    }

    static Border Cell(string text, bool dim, bool today)
    {
        var t = Kit.Text(text, 12, dim: dim && !today, bold: today);
        t.HorizontalAlignment = HorizontalAlignment.Center;
        var cell = new Border { Width = 28, Height = 28, CornerRadius = new(14), Margin = new(0, 1, 0, 1), Child = t };
        if (!today) return cell;
        t.Foreground = Brushes.White;
        cell.SetResourceReference(Border.BackgroundProperty, "Accent");
        return cell;
    }
}
