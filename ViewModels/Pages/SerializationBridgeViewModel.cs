using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DEV_TOOLS.Enum;
using DEV_TOOLS.Models;
using DEV_TOOLS.Util;

namespace DEV_TOOLS.ViewModels.Pages;

public partial class SerializationBridgeViewModel() : PageViewModelBase("数据序列化转换", "数据序列化与标记格式转换", AppIcons.FileSwap)
{
    public ObservableCollection<SerializationBridgeFormatKind> InputFormatKinds { get; } = new (System.Enum.GetValues<SerializationBridgeFormatKind>());
    public ObservableCollection<SerializationBridgeFormatKind> OutputFormatKinds { get; } = new (System.Enum.GetValues<SerializationBridgeFormatKind>());
    
    private SerializationBridgeFormatKind? _inputFormatKind = null;
    public SerializationBridgeFormatKind? InputFormatKind
    {
        get => _inputFormatKind;
        set
        {
            if (_inputFormatKind != value)
            {
                _inputFormatKind = value;
                OnPropertyChanged();
                Convert();
                UpdateFormatKinds(OutputFormatKinds, _inputFormatKind == null ? [] : [_inputFormatKind.Value] );
            }
        }
    }

    private string _inputValue = "";
    public string InputValue
    {
        get => _inputValue;
        set
        {
            if (_inputValue != value)
            {
                _inputValue = value;
                Convert();
                OnPropertyChanged();
            }
        }
    }

    [ObservableProperty]
    private bool _isInputFileMod = false;
    
    private SerializationBridgeFormatKind? _outputFormatKind = null;
    public SerializationBridgeFormatKind? OutputFormatKind
    {
        get => _outputFormatKind;
        set
        {
            if (_outputFormatKind != value)
            {
                _outputFormatKind = value;
                OnPropertyChanged();
                Convert();
                UpdateFormatKinds(InputFormatKinds, _outputFormatKind == null ? [] : [_outputFormatKind.Value] );
            }
        }
    }
    private string _outputValue = "";

    public string OutputValue
    {
        get => _outputValue;
        set
        {
            if (_outputValue != value)
            {
                _outputValue = value;
                OnPropertyChanged();
            }
        }
    }
    
    [ObservableProperty]
    private bool _isOutputFileMod = false;

    [ObservableProperty]
    private FormatDiagnostic? _inputDiagnostic;

    public string? InputFileName
    {
        private get; 
        set;
    }

    private static void UpdateFormatKinds(ObservableCollection<SerializationBridgeFormatKind> targetFormatKinds, SerializationBridgeFormatKind[] exclusions)
    {
        foreach (var formatKind in System.Enum.GetValues<SerializationBridgeFormatKind>())
        {
            if (!targetFormatKinds.Contains(formatKind) && !exclusions.Contains(formatKind))
            {
                targetFormatKinds.Add(formatKind);
            }

            if (exclusions.Contains(formatKind))
            {
                targetFormatKinds.Remove(formatKind);
            }
        }
    }
    
    [RelayCommand]
    public async Task OnSelectFile(Control? anchor)
    {
        if (anchor == null)
        {
            return;
        }
        var allFilePickerFileTypes = SerializationBridgeFormatKindExtension.GetAllFilePickerFileTypes(true);
        var pickAndReadTextFileAsync = await FileUtil.PickAndReadTextFileAsync(anchor, allFilePickerFileTypes);
        if (pickAndReadTextFileAsync == null)
        {
            return;
        }
        var (fileName, content) = pickAndReadTextFileAsync.Value;
        InputValue = content;
        InputFileName = fileName;
        IsInputFileMod = false;
    }

    [RelayCommand]
    public async Task OnSelectOutputFile(Control? anchor)
    {
        if (OutputFormatKind == null || anchor == null || OutputValue == string.Empty)
        {
            return;
        }
        //var allFilePickerFileTypes = SerializationBridgeFormatKindExtension.GetAllFilePickerFileTypes(true);
        var filePickerFileType = SerializationBridgeFormatKindExtension.ToFilePickerFileType(OutputFormatKind.Value);
        var defaultExtension = OutputFormatKind.Value.ToFormatKindFileTypeRecord().ExtensionName;
        var defaultFileName = Path.ChangeExtension(InputFileName, defaultExtension);
        var pickSaveFileAsync = await FileUtil.PickSaveFileAsync(
            anchor,
            [filePickerFileType, FilePickerFileTypes.All],
            defaultExtension, defaultFileName);
        if (pickSaveFileAsync == null)
        {
            return;
        }
        await FileUtil.WriteTextToFileAsync(pickSaveFileAsync, OutputValue ?? string.Empty);
    }

    [RelayCommand]
    public void OnClear(Control? anchor)
    {
        if (anchor == null)
        {
            return;
        }
        InputValue = string.Empty;
    }

    [RelayCommand]
    public async Task OnCopyInputValueAsync(Control? anchor)
    {
        if (anchor == null)
        {
            return;
        }
        await ClipboardUtil.CopyTextAsync(anchor, InputValue);
    }
    
    [RelayCommand]
    public async Task OnCopyOutputValueAsync(Control? anchor)
    {
        if (anchor == null)
        {
            return;
        }
        await ClipboardUtil.CopyTextAsync(anchor, OutputValue);
    }

    [RelayCommand]
    public async Task OnPasteInputValueAsync(Control? anchor)
    {
        if (anchor == null)
        {
            return;
        }

        var pasteTextAsync = await ClipboardUtil.PasteTextAsync(anchor);
        if (pasteTextAsync == null)
        {
            return;
        }
        InputValue = pasteTextAsync;
    }

    private void Convert()
    {
        OutputValue = string.Empty;
        InputDiagnostic = null;

        if (InputFormatKind == null || string.IsNullOrWhiteSpace(InputValue))
        {
            return;
        }

        if (OutputFormatKind == null)
        {
            FormatConverter.TryConvertString(
                InputValue,
                InputFormatKind.Value,
                InputFormatKind.Value,
                out _,
                out FormatDiagnostic? syntaxError);
            InputDiagnostic = syntaxError;
            return;
        }

        if (FormatConverter.TryConvertString(
                InputValue,
                InputFormatKind.Value,
                OutputFormatKind.Value,
                out string converted,
                out FormatDiagnostic? diagnostic))
        {
            OutputValue = converted;
            InputDiagnostic = null;
        }
        else
        {
            InputDiagnostic = diagnostic;
        }
    }
}