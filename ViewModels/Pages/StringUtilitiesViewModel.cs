using System;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DEV_TOOLS.Models;

namespace DEV_TOOLS.ViewModels.Pages;

public partial class StringUtilitiesViewModel : PageViewModelBase
{
    public StringUtilitiesViewModel()
        : base("字符串实用工具", "快速转换字符串命名风格并统计文本信息", AppIcons.Text)
    {
        UpdateStats();
    }

    [ObservableProperty]
    private string _inputText = "FROST_BREATH_MAIN";

    [ObservableProperty]
    private int _characterCount;

    [ObservableProperty]
    private int _wordCount;

    [ObservableProperty]
    private int _lineCount;

    [ObservableProperty]
    private int _byteCount;

    partial void OnInputTextChanged(string value)
    {
        UpdateStats();
    }

    private void UpdateStats()
    {
        var text = InputText ?? string.Empty;
        CharacterCount = text.Length;
        WordCount = string.IsNullOrWhiteSpace(text)
            ? 0
            : Regex.Matches(text, @"\S+").Count;
        LineCount = string.IsNullOrEmpty(text)
            ? 0
            : text.Split('\n').Length;
        ByteCount = Encoding.UTF8.GetByteCount(text);
    }

    private static string[] SplitWords(string input)
    {
        var normalized = Regex.Replace(input, @"([a-z0-9])([A-Z])", "$1 $2");
        return Regex.Split(normalized, @"[\s_\-]+")
            .Where(w => !string.IsNullOrWhiteSpace(w))
            .ToArray();
    }

    [RelayCommand]
    private void ToLower() => InputText = InputText.ToLowerInvariant();

    [RelayCommand]
    private void ToUpper() => InputText = InputText.ToUpperInvariant();

    [RelayCommand]
    private void ToCamelCase()
    {
        var words = SplitWords(InputText);
        if (words.Length == 0) return;
        InputText = words[0].ToLowerInvariant() + string.Concat(
            words.Skip(1).Select(w => char.ToUpperInvariant(w[0]) + w[1..].ToLowerInvariant()));
    }

    [RelayCommand]
    private void ToPascalCase()
    {
        var words = SplitWords(InputText);
        if (words.Length == 0) return;
        InputText = string.Concat(
            words.Select(w => char.ToUpperInvariant(w[0]) + w[1..].ToLowerInvariant()));
    }

    [RelayCommand]
    private void ToSnakeCase()
    {
        var words = SplitWords(InputText);
        if (words.Length == 0) return;
        InputText = string.Join("_", words.Select(w => w.ToLowerInvariant()));
    }

    [RelayCommand]
    private void ToConstantCase()
    {
        var words = SplitWords(InputText);
        if (words.Length == 0) return;
        InputText = string.Join("_", words.Select(w => w.ToUpperInvariant()));
    }

    [RelayCommand]
    private void ToKebabCase()
    {
        var words = SplitWords(InputText);
        if (words.Length == 0) return;
        InputText = string.Join("-", words.Select(w => w.ToLowerInvariant()));
    }

    [RelayCommand]
    private void Clear() => InputText = string.Empty;
}
