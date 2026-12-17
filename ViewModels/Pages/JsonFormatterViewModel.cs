using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DEV_TOOLS.Models;

namespace DEV_TOOLS.ViewModels.Pages;

public partial class JsonFormatterViewModel : PageViewModelBase
{
    public JsonFormatterViewModel()
        : base("JSON 格式化", "美化或压缩 JSON 文本并校验语法", AppIcons.Braces)
    {
        FormatJson();
    }

    [ObservableProperty]
    private string _inputJson = "{\"app\":\"DevTools\",\"framework\":\"Avalonia\",\"version\":12,\"features\":[\"Sidebar\",\"Themes\"]}";

    [ObservableProperty]
    private string _outputJson = string.Empty;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    [RelayCommand]
    private void FormatJson()
    {
        Transform(indented: true);
    }

    [RelayCommand]
    private void MinifyJson()
    {
        Transform(indented: false);
    }

    private void Transform(bool indented)
    {
        try
        {
            using var doc = JsonDocument.Parse(InputJson);
            OutputJson = JsonSerializer.Serialize(doc, new JsonSerializerOptions { WriteIndented = indented });
            StatusMessage = indented ? "已格式化 JSON" : "已压缩 JSON";
        }
        catch (JsonException ex)
        {
            StatusMessage = $"JSON 解析失败: {ex.Message}";
        }
    }
}
