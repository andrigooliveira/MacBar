using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;

namespace MacBar;

/// <summary>O tempo da musica: mostra e deixa pular. Some quando o player nao informa a duracao, como em uma radio.</summary>
public sealed class MediaProgress : StackPanel
{
    readonly NowPlaying _media;
    readonly Slider _slider = new() { Height = 14 };
    readonly TextBlock _past = Kit.Text("", 10.5, dim: true), _left = Kit.Text("", 10.5, dim: true);
    readonly DispatcherTimer _seek = new() { Interval = TimeSpan.FromMilliseconds(250) };
    bool _syncing, _reading;
    long _seekedAt;

    public MediaProgress(NowPlaying media)
    {
        _media = media;
        Visibility = Visibility.Collapsed;
        Margin = new(4, 10, 4, 0);
        _slider.SetResourceReference(StyleProperty, "SlimSlider");
        AutomationProperties.SetName(_slider, Tr("Tempo da música"));
        _slider.ValueChanged += (_, _) =>
        {
            if (_syncing) return;
            Write();
            _seek.Stop(); // pula so quando o mouse para
            _seek.Start();
        };
        _seek.Tick += async (_, _) =>
        {
            _seek.Stop();
            _seekedAt = Environment.TickCount64;
            await _media.Seek(_slider.Value);
        };
        _left.HorizontalAlignment = HorizontalAlignment.Right;
        Children.Add(_slider);
        Children.Add(new Grid { Margin = new(0, 1, 0, 0), Children = { _past, _left } });
        Kit.Every(this, 1, Sync);
        Unloaded += (_, _) => _seek.Stop();
    }

    public async void Sync()
    {
        if (_reading) return;
        _reading = true;
        try
        {
            var time = await _media.Time();
            if (_seek.IsEnabled || _slider.IsMouseCaptureWithin || Environment.TickCount64 - _seekedAt < 900) return; // o player ainda conta o lugar antigo
            Visibility = time is null ? Visibility.Collapsed : Visibility.Visible;
            if (time is not { } t) return;
            _syncing = true;
            _slider.Maximum = t.Length;
            _slider.Value = t.Position;
            _slider.IsHitTestVisible = t.CanSeek;
            _syncing = false;
            Write();
        }
        finally { _reading = false; }
    }

    void Write()
    {
        _past.Text = Text(_slider.Value);
        _left.Text = "-" + Text(_slider.Maximum - _slider.Value);
    }

    static string Text(double seconds)
    {
        var s = (int)Math.Max(0, seconds);
        return s >= 3600 ? $"{s / 3600}:{s / 60 % 60:00}:{s % 60:00}" : $"{s / 60}:{s % 60:00}";
    }
}
