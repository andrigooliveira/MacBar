using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace MacBar;

/// <summary>A pesquisa no alto da lista lateral: procura nas opcoes de todas as secoes e leva ate a linha escolhida.</summary>
public partial class SettingsWindow
{
    /// <param name="Words">O nome, sem acentos; More: o grupo, os botoes, as dicas e a secao.</param>
    sealed record Option(TabItem Tab, FrameworkElement Row, ImageSource? Icon, string Name, string Place, string Words, string More);

    List<Option>? _options;

    void InitSearch()
    {
        SearchField.TextChanged += (_, _) => Search();
        SearchField.PreviewKeyDown += OnSearchKey;
        Tabs.SelectionChanged += (_, e) => { if (e.OriginalSource == Tabs) Page?.ScrollToTop(); };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.F || Keyboard.Modifiers != ModifierKeys.Control) return;
            SearchField.Focus();
            SearchField.SelectAll();
            e.Handled = true;
        };
    }

    ScrollViewer? Page => Tabs.Template.FindName("Page", Tabs) as ScrollViewer;

    void Search()
    {
        var words = Finder.Plain(SearchField.Text).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var on = words.Length > 0;
        Found.ItemsSource = null;
        Found.Items.Clear();
        Results.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        Tabs.Tag = on ? "search" : null; // esconde as secoes
        if (!on) return;
        _options ??= [.. Tabs.Items.OfType<TabItem>().SelectMany(Read)];
        var hits = _options.Where(o => Reachable(o.Row) && words.All(w => o.Words.Contains(w) || o.More.Contains(w)))
            .OrderBy(o => o.Words.StartsWith(words[0]) ? 0 : words.All(w => o.Words.Contains(w)) ? 1 : 2);
        foreach (var hit in hits) Found.Items.Add(Draw(hit));
        NothingFound.Visibility = Found.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        Found.SelectedIndex = Found.Items.Count == 0 ? -1 : 0;
        if (Found.Items.Count > 0) Found.ScrollIntoView(Found.Items[0]);
    }

    // ---- O que existe em cada secao ----

    static IEnumerable<Option> Read(TabItem tab)
    {
        var section = (string)tab.Header;
        foreach (var (row, group) in Rows((DependencyObject)tab.Content, ""))
        {
            var name = row is Button { Content: string text } ? text : row is DockPanel panel ? panel.Children.OfType<TextBlock>().FirstOrDefault()?.Text ?? "" : "";
            if (name == "") continue;
            var icon = (row as DockPanel)?.Children.OfType<Image>().FirstOrDefault()?.Source ?? tab.Tag as ImageSource;
            yield return new(tab, row, icon, name, group is "" || group == name ? section : section + " › " + group, Finder.Plain(name), Finder.Plain(string.Join(' ', Texts(row).Append(group).Append(section))));
        }
    }

    /// <summary>Cada linha com o titulo do grupo onde ela esta. O titulo e irmao do grupo e vem antes dele.</summary>
    static IEnumerable<(FrameworkElement Row, string Group)> Rows(DependencyObject parent, string group)
    {
        foreach (var child in LogicalTreeHelper.GetChildren(parent).OfType<FrameworkElement>())
        {
            if (child is TextBlock title) group = title.Text;
            else if (child is DockPanel or Button) yield return (child, group);
            else foreach (var row in Rows(child, group)) yield return row;
        }
    }

    static IEnumerable<string> Texts(DependencyObject item)
    {
        if (item is FrameworkElement { ToolTip: string tip }) yield return tip;
        if (item is ContentControl { Content: string text }) yield return text;
        if (AutomationProperties.GetName(item) is { Length: > 0 } name) yield return name;
        foreach (var child in LogicalTreeHelper.GetChildren(item).OfType<DependencyObject>())
            foreach (var more in Texts(child)) yield return more;
    }

    /// <summary>Uma linha recolhida, como as do vidro com ele desligado, nao tem para onde levar.</summary>
    static bool Reachable(FrameworkElement row)
    {
        for (DependencyObject? at = row; at is FrameworkElement e and not TabItem; at = LogicalTreeHelper.GetParent(at))
            if (e.Visibility != Visibility.Visible) return false;
        return true;
    }

    // ---- Resultados ----

    ListBoxItem Draw(Option option)
    {
        var name = Kit.Text(option.Name, 12.5);
        var place = Kit.Text(option.Place, 11, dim: true);
        name.TextWrapping = TextWrapping.Wrap;
        name.TextTrimming = TextTrimming.None;
        var icon = Kit.Picture(option.Icon, 20);
        icon.Margin = new(0, 0, 9, 0);
        var line = new DockPanel { Height = double.NaN, LastChildFill = true, Children = { icon, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { name, place } } } };
        var item = new ListBoxItem { Content = line, Tag = option, ToolTip = option.Place };
        AutomationProperties.SetName(item, option.Name + ", " + option.Place);
        item.PreviewMouseLeftButtonUp += (_, _) => Reveal(option);
        return item;
    }

    void OnSearchKey(object s, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Down or Key.Up when Found.Items.Count > 0:
                Found.SelectedIndex = Math.Clamp(Found.SelectedIndex + (e.Key == Key.Down ? 1 : -1), 0, Found.Items.Count - 1);
                Found.ScrollIntoView(Found.SelectedItem);
                break;
            case Key.Enter when Found.SelectedItem is ListBoxItem { Tag: Option option }: Reveal(option); break;
            case Key.Escape when SearchField.Text != "": SearchField.Clear(); break;
            default: return;
        }
        e.Handled = true;
    }

    /// <summary>Abre a secao, rola ate a linha e pisca nela. A pesquisa continua ali para a proxima.</summary>
    void Reveal(Option option)
    {
        Tabs.SelectedItem = option.Tab;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (Page is not { Content: UIElement content } page || !option.Row.IsVisible) return;
            page.UpdateLayout();
            page.ScrollToVerticalOffset(option.Row.TranslatePoint(new(), content).Y - page.ViewportHeight / 3);
            var glow = new SolidColorBrush(((SolidColorBrush)FindResource("Accent")).Color) { Opacity = 0 };
            Panel? panel = option.Row as Panel;
            var before = panel?.Background;
            if (panel is not null) panel.Background = glow;
            var blink = new DoubleAnimationUsingKeyFrames { KeyFrames = { new LinearDoubleKeyFrame(0.35, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(180))), new LinearDoubleKeyFrame(0.35, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(700))), new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(1300))) } };
            blink.Completed += (_, _) => { if (panel?.Background == glow) panel.Background = before; };
            glow.BeginAnimation(Brush.OpacityProperty, blink);
        });
    }
}
