using System;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DEV_TOOLS.Models;

namespace DEV_TOOLS.ViewModels.Pages;

public partial class Base64ViewModel : PageViewModelBase
{
    public Base64ViewModel()
        : base("Base64 文本", "对 UTF-8 文本进行 Base64 编码或解码", AppIcons.Encoders)
    {
        Encode();
    }

    [ObservableProperty]
    private string _plainText = "Hello Avalonia DevTools!";

    [ObservableProperty]
    private string _encodedText = string.Empty;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    [RelayCommand]
    private void Encode()
    {
        ErrorMessage = string.Empty;
        var bytes = Encoding.UTF8.GetBytes(PlainText ?? string.Empty);
        EncodedText = Convert.ToBase64String(bytes);
    }

    [RelayCommand]
    private void Decode()
    {
        try
        {
            ErrorMessage = string.Empty;
            var bytes = Convert.FromBase64String((EncodedText ?? string.Empty).Trim());
            PlainText = Encoding.UTF8.GetString(bytes);
        }
        catch (FormatException)
        {
            ErrorMessage = "无效的 Base64 字符串";
        }
    }
}
