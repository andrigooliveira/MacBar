using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;

namespace MacBar;

/// <summary>Um atalho que vale no Windows inteiro. Nos ajustes fica gravado como "modificadores,tecla".</summary>
public readonly record struct Hotkey(uint Modifiers, uint Key)
{
    const uint Alt = 1, Ctrl = 2, Shift = 4, Win = 8;

    [DllImport("user32.dll")] static extern uint MapVirtualKeyW(uint code, uint type);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetKeyNameTextW(int code, StringBuilder name, int size);

    public bool IsNone => Key == 0;

    public static Hotkey Parse(string? text) =>
        text?.Split(',') is [var m, var k] && uint.TryParse(m, out var modifiers) && uint.TryParse(k, out var key) ? new(modifiers, key) : default;

    public string Save() => $"{Modifiers},{Key}";

    /// <summary>Uma tecla de escrever sozinha pararia de funcionar em todos os programas.</summary>
    public bool IsSafe => (Modifiers & (Alt | Ctrl | Win)) != 0 || Key is (>= 0x70 and <= 0x87) or 0x13 or 0x91 or 0x5D or (>= 0xA6 and <= 0xB7); // F1 a F24, Pause, Scroll Lock, Menu e teclas de midia

    public bool Register(IntPtr window, int id)
    {
        const uint noRepeat = 0x4000;
        return !IsNone && IsSafe && Native.RegisterHotKey(window, id, Modifiers | noRepeat, Key);
    }

    public override string ToString()
    {
        if (IsNone) return Tr("Nenhum");
        var text = "";
        if ((Modifiers & Win) != 0) text += "Win+";
        if ((Modifiers & Ctrl) != 0) text += "Ctrl+";
        if ((Modifiers & Alt) != 0) text += "Alt+";
        if ((Modifiers & Shift) != 0) text += "Shift+";
        return text + NameOf(Key);
    }

    static string NameOf(uint key)
    {
        if (key == 0x20) return Tr("Espaço");
        if (key == 0x13) return "Pause";
        // Pontuacao e acentos: o simbolo da tecla, porque o Windows chama algumas de "GRAVE". O bit alto so avisa que e um acento.
        if (key is >= 0xBA and <= 0xE2 && (char)MapVirtualKeyW(key, 2) is > ' ' and var symbol) return symbol.ToString();
        var extended = key is (>= 0x21 and <= 0x2E) or 0x5D or 0x6F; // setas, Home, Insert...
        var name = new StringBuilder(64);
        return GetKeyNameTextW((int)(MapVirtualKeyW(key, 0) << 16) | (extended ? 1 << 24 : 0), name, name.Capacity) > 0 ? name.ToString() : KeyInterop.KeyFromVirtualKey((int)key).ToString();
    }
}

/// <summary>Botao que grava um atalho, o da busca ou o do Mission Control: clica, aperta as teclas e pronto. Esc desiste e Backspace deixa sem atalho.</summary>
public sealed class HotkeyBox : Button
{
    bool _recording, _mission;

    /// <summary>O atalho e o do Mission Control, e nao o da busca.</summary>
    public bool Mission
    {
        get => _mission;
        set { _mission = value; AutomationProperties.SetName(this, Tr("Atalho do Mission Control")); Show(); }
    }

    string Saved
    {
        get => _mission ? Settings.Current.MissionHotkey : Settings.Current.SearchHotkey;
        set { if (_mission) Settings.Current.MissionHotkey = value; else Settings.Current.SearchHotkey = value; }
    }

    public HotkeyBox()
    {
        SetResourceReference(StyleProperty, "PlainButton");
        AutomationProperties.SetName(this, Tr("Atalho da busca"));
        Show();
        Click += (_, _) =>
        {
            _recording = true;
            Focus();
            Content = Tr("Aperte o atalho…");
        };
        LostKeyboardFocus += (_, _) => { if (_recording) Stop(); };
    }

    void Show() => Content = Hotkey.Parse(Saved).ToString();

    void Stop()
    {
        _recording = false;
        Show();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (!_recording) return;
        e.Handled = true;
        var key = e.Key switch { Key.System => e.SystemKey, Key.DeadCharProcessed => e.DeadCharProcessedKey, Key.ImeProcessed => e.ImeProcessedKey, _ => e.Key };
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin or Key.None) return; // ainda montando o atalho
        var modifiers = (uint)Keyboard.Modifiers; // os valores sao os mesmos do Windows
        if (modifiers == 0 && key == Key.Escape) { Stop(); return; }
        if (modifiers == 0 && key == Key.Back) { Saved = default(Hotkey).Save(); Stop(); return; }

        var hotkey = new Hotkey(modifiers, (uint)KeyInterop.VirtualKeyFromKey(key));
        if (hotkey.Save() == Saved) { Stop(); return; }
        if (!hotkey.IsSafe) { Content = Tr("Junte com Ctrl, Alt ou Win"); return; }
        const int testId = 100;
        var window = new WindowInteropHelper(Window.GetWindow(this)!).Handle;
        if (!hotkey.Register(window, testId)) { Content = Tr("{0} já está em uso. Tente outro", hotkey); return; }
        Native.UnregisterHotKey(window, testId);
        Saved = hotkey.Save();
        Stop();
    }
}
