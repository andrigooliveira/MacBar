using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows.Threading;

namespace MacBar;

/// <summary>Timer e pomodoro: um por vez, comecado pela busca e mostrado na ilha.</summary>
public static partial class Countdown
{
    const int Focus = 25, Rest = 5, LongRest = 15, Rounds = 4; // minutos do pomodoro; a cada 4 focos a pausa e maior
    static readonly TimeSpan Longest = TimeSpan.FromHours(24);
    static readonly DispatcherTimer Clock = new(DispatcherPriority.Normal);
    static DateTime _end;
    static TimeSpan _left; // parado
    static int _round;

    public static bool Active { get; private set; }
    public static bool Paused { get; private set; }
    public static bool Pomodoro { get; private set; }
    public static bool Resting { get; private set; }

    /// <summary>A cada segundo, e ao comecar, parar ou cancelar.</summary>
    public static event Action? Changed;
    /// <summary>Acabou. No pomodoro, a etapa seguinte ja comecou.</summary>
    public static event Action? Rang;

    static Countdown() => Clock.Tick += (_, _) => Tick();

    public static TimeSpan Remaining => !Active ? TimeSpan.Zero : Paused ? _left : _end > DateTime.UtcNow ? _end - DateTime.UtcNow : TimeSpan.Zero;

    public static string Label => Pomodoro ? Resting ? Tr("Pausa") : Tr("Foco") : Tr("Timer");

    /// <summary>Arredonda para cima: comeca no tempo pedido e so chega a zero no fim.</summary>
    public static string Text(TimeSpan time)
    {
        var s = (int)Math.Ceiling(time.TotalSeconds - 0.05);
        return s >= 3600 ? $"{s / 3600}:{s / 60 % 60:00}:{s % 60:00}" : $"{s / 60}:{s % 60:00}";
    }

    public static void Start(TimeSpan time)
    {
        Pomodoro = Resting = false;
        Begin(time);
    }

    public static void StartPomodoro()
    {
        Pomodoro = true;
        Resting = false;
        _round = 1;
        Begin(TimeSpan.FromMinutes(Focus));
    }

    static void Begin(TimeSpan time)
    {
        Active = true;
        Paused = false;
        _end = DateTime.UtcNow + time;
        Schedule();
        Changed?.Invoke();
    }

    public static void Toggle()
    {
        if (!Active) return;
        if (Paused) { Begin(_left); return; }
        _left = Remaining;
        Paused = true;
        Clock.Stop();
        Changed?.Invoke();
    }

    public static void Cancel()
    {
        Active = Paused = Pomodoro = Resting = false;
        Clock.Stop();
        Changed?.Invoke();
    }

    /// <summary>Acorda logo depois de cada segundo virar.</summary>
    static void Schedule()
    {
        Clock.Interval = TimeSpan.FromMilliseconds(Remaining.TotalMilliseconds % 1000 + 5);
        Clock.Start();
    }

    static void Tick()
    {
        if (Remaining > TimeSpan.Zero) { Schedule(); Changed?.Invoke(); return; }
        if (Pomodoro)
        {
            if (Resting) _round = _round % Rounds + 1;
            Resting = !Resting;
            Begin(TimeSpan.FromMinutes(!Resting ? Focus : _round == Rounds ? LongRest : Rest));
        }
        else Cancel();
        Rang?.Invoke();
    }

    // ---- Busca ----

    static readonly string[] Words = [.. new[] { "timer", "temporizador", "cronômetro", "contagem", "countdown", "minuteur", "minuterie", "таймер", "计时器", "计时", "倒计时", "タイマー" }.Select(Finder.Plain).OrderByDescending(w => w.Length)];
    static readonly string[] PomodoroWords = [.. new[] { "pomodoro", "помодоро", "番茄钟", "番茄", "ポモドーロ" }.Select(Finder.Plain).OrderByDescending(w => w.Length)];
    [GeneratedRegex(@"(\d+(?:[.,]\d+)?)\s*(\p{L}*)")] private static partial Regex Part();
    [GeneratedRegex(@"^\s*(\d+):(\d{1,2})(?::(\d{1,2}))?\s*$")] private static partial Regex ClockLike();

    /// <summary>"timer 25 min", "timer 1h30", "10 min timer", "pomodoro"...</summary>
    public static IEnumerable<Hit> Hits(string text)
    {
        var plain = Finder.Plain(text);
        if (PomodoroWords.Any(w => Has(plain, w)))
        {
            yield return new(HitKind.Timer, "pomodoro", Tr("Começar pomodoro"), Tr("{0} min de foco e {1} de pausa, em ciclos", Focus, Rest));
        }
        else
        {
            if (Words.FirstOrDefault(w => Has(plain, w)) is not { } word) yield break;
            var rest = plain.Replace(word, " ");
            if (Parse(rest) is { } time) yield return Of(time);
            else if (!rest.Any(char.IsDigit)) foreach (var minutes in new[] { 5, 10, 25 }) yield return Of(TimeSpan.FromMinutes(minutes));
        }
        if (Active) yield return new(HitKind.Timer, "cancel", Tr("Cancelar o timer"), Tr("Faltam {0}", Text(Remaining)));
    }

    static Hit Of(TimeSpan time) => new(HitKind.Timer, time.TotalSeconds.ToString("0", CultureInfo.InvariantCulture), Tr("Começar timer de {0}", Text(time)), Tr("Conta na ilha e avisa no fim"));

    /// <summary>A palavra inteira: "timers" ou um programa parecido nao conta. Chines e japones nao separam as palavras.</summary>
    static bool Has(string text, string word)
    {
        var at = text.IndexOf(word, StringComparison.Ordinal);
        if (at < 0) return false;
        if (word[0] > 0x2E00) return true;
        return (at == 0 || !char.IsLetter(text[at - 1])) && (at + word.Length == text.Length || !char.IsLetter(text[at + word.Length]));
    }

    static TimeSpan? Parse(string text)
    {
        double seconds = 0;
        if (ClockLike().Match(text) is { Success: true } c)
        {
            var (a, b) = (double.Parse(c.Groups[1].Value, CultureInfo.InvariantCulture), int.Parse(c.Groups[2].Value));
            seconds = c.Groups[3].Success ? a * 3600 + b * 60 + int.Parse(c.Groups[3].Value) : a * 60 + b;
        }
        else
            foreach (Match m in Part().Matches(text))
                seconds += double.Parse(m.Groups[1].Value.Replace(',', '.'), CultureInfo.InvariantCulture) * Unit(m.Groups[2].Value);
        return seconds >= 1 && seconds <= Longest.TotalSeconds ? TimeSpan.FromSeconds(Math.Round(seconds)) : null;
    }

    static int Unit(string word) => word == "" ? 60 : word[0] switch { 'h' or 'ч' or '时' or '時' or '小' => 3600, 's' or 'с' or '秒' => 1, _ => 60 };

    public static void Run(string key)
    {
        if (key == "pomodoro") StartPomodoro();
        else if (key == "cancel") Cancel();
        else Start(TimeSpan.FromSeconds(double.Parse(key, CultureInfo.InvariantCulture)));
    }
}
