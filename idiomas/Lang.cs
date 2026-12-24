global using static MacBar.Lang;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Markup;

namespace MacBar;

/// <summary>
/// Idioma do app e do instalador. No codigo os textos ficam em portugues; idiomas\textos.txt tem as traducoes, e so a coluna em
/// uso vai para a memoria. A escolha fica em .macbar\idioma.txt, que os dois leem.
/// </summary>
public static class Lang
{
    /// <summary>Na ordem das colunas de textos.txt. O codigo e tambem o nome da bandeira.</summary>
    public static readonly (string Code, string Name, string Culture)[] All =
    [
        ("pt", "Português", "pt-BR"), ("en", "English", "en-US"), ("es", "Español", "es-ES"), ("fr", "Français", "fr-FR"),
        ("zh", "简体中文", "zh-CN"), ("ja", "日本語", "ja-JP"), ("ru", "Русский", "ru-RU")
    ];

    static readonly CultureInfo Region = CultureInfo.CurrentCulture; // a do Windows, antes de o app mudar a dele
    static Dictionary<string, string> _texts = new();

    /// <summary>Onde a escolha fica gravada. Mudar antes de usar.</summary>
    public static string Folder { get; set; } = Environment.GetEnvironmentVariable("MACBAR_HOME")
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".macbar");

    public static string Code { get; private set; } = "pt";
    /// <summary>Para datas e numeros.</summary>
    public static CultureInfo Culture { get; private set; } = new("pt-BR");
    static string FilePath => Path.Combine(Folder, "idioma.txt");

    /// <summary>Usa a escolha gravada ou, sem ela, a lingua do Windows.</summary>
    public static void Start() => Use(Saved() ?? OfWindows());

    static string? Saved()
    {
        try { return File.Exists(FilePath) && File.ReadAllText(FilePath).Trim() is var code && All.Any(l => l.Code == code) ? code : null; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>Uma lingua fora da lista vira ingles.</summary>
    static string OfWindows()
    {
        var code = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        return All.Any(l => l.Code == code) ? code : "en";
    }

    public static void Use(string code)
    {
        var column = Array.FindIndex(All, l => l.Code == code);
        Code = code;
        _texts = column == 0 ? new() : Read(column);
        // Quem ja usa o Windows nesta lingua fica com os formatos do proprio pais.
        Culture = Region.TwoLetterISOLanguageName == code && !Region.IsNeutralCulture ? Region : new(All[column].Culture);
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = Culture;
    }

    public static void Save()
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(FilePath, Code);
    }

    static Dictionary<string, string> Read(int column)
    {
        var texts = new Dictionary<string, string>();
        using var file = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("textos.txt")!, Encoding.UTF8);
        while (file.ReadLine() is { } line)
        {
            if (line == "" || line[0] == '#') continue;
            var cells = line.Split(new[] { " | " }, StringSplitOptions.None);
            texts[cells[0]] = cells[column];
        }
        return texts;
    }

    /// <summary>O texto na lingua em uso. Sem traducao, sai em portugues.</summary>
    public static string Tr(string text) => _texts.TryGetValue(text, out var other) ? other : text;

    public static string Tr(string text, params object?[] values) => string.Format(Culture, Tr(text), values);

    // ---- Telas em XAML ----

    /// <summary>Todas as janelas e menus usam a fonte e os formatos da lingua. So uma vez, antes da primeira janela.</summary>
    public static void Everywhere()
    {
        if (Code != "pt") FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement), new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(Culture.IetfLanguageTag)));
    }

    /// <summary>Traduz os textos escritos no XAML de uma janela. Chamar logo depois de InitializeComponent.</summary>
    public static void Apply(FrameworkElement root)
    {
        if (Code == "pt") return;
        root.Language = XmlLanguage.GetLanguage(Culture.IetfLanguageTag);
        Visit(root);
    }

    static void Visit(DependencyObject item)
    {
        Change(item, AutomationProperties.NameProperty);
        Change(item, FrameworkElement.ToolTipProperty);
        if (item is Window) Change(item, Window.TitleProperty);
        if (item is ContentControl) Change(item, ContentControl.ContentProperty);
        if (item is HeaderedContentControl) Change(item, HeaderedContentControl.HeaderProperty);
        if (item is TextBox) Change(item, FrameworkElement.TagProperty); // o texto que aparece com o campo vazio
        if (item is Run run && run.Parent is TextBlock) run.Text = Around(run.Text);
        if (item is TextBlock text && !BindingOperations.IsDataBound(text, TextBlock.TextProperty) && text.Inlines.Count < 2) { Change(text, TextBlock.TextProperty); return; }
        foreach (var child in LogicalTreeHelper.GetChildren(item).OfType<DependencyObject>().ToList()) Visit(child);
    }

    static void Change(DependencyObject item, DependencyProperty property)
    {
        if (item.ReadLocalValue(property) is string { Length: > 1 } text) item.SetValue(property, Around(text));
    }

    /// <summary>Traduz sem mexer nos espacos das pontas. "Vidro: Menus" vai em duas partes.</summary>
    static string Around(string text)
    {
        var core = text.Trim();
        if (_texts.TryGetValue(core, out var whole)) return core == "" ? text : text.Replace(core, whole);
        var cut = core.IndexOf(": ", StringComparison.Ordinal);
        return cut < 0 ? text : Tr(core.Substring(0, cut)) + ": " + Tr(core.Substring(cut + 2));
    }
}
