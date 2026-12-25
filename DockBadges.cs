using System.Windows.Threading;

namespace MacBar;

/// <summary>O numero vermelho no canto do icone.</summary>
public partial class Dock
{
    readonly DispatcherTimer _badges = new() { Interval = TimeSpan.FromSeconds(4) };
    bool _counting;

    void SyncBadges()
    {
        if (_badges.IsEnabled == Settings.Current.ShowBadges) return;
        _badges.IsEnabled = Settings.Current.ShowBadges;
        if (_badges.IsEnabled) CountBadges(); else foreach (var item in Items) item.Badge = 0;
    }

    async void CountBadges()
    {
        if (_counting) return;
        _counting = true;
        try
        {
            var notices = await Unread.Read();
            if (!_badges.IsEnabled) return;
            var front = Native.GetForegroundWindow();
            foreach (var item in Items.Where(i => !i.IsSpecial))
            {
                if (item.Windows.Contains(front)) Unread.See(item);
                item.Badge = Unread.Count(item, notices);
            }
        }
        finally { _counting = false; }
    }
}
