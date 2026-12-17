using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Styling;
using AvaloniaEdit;
using AvaloniaEdit.TextMate;
using DEV_TOOLS.Enum;
using DEV_TOOLS.Util;
using TextMateSharp.Grammars;

namespace DEV_TOOLS.Controls;

public partial class CodeEditor : UserControl
{
    public static readonly StyledProperty<string> TextProperty =
        AvaloniaProperty.Register<CodeEditor, string>(
            nameof(Text),
            defaultValue: string.Empty,
            defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<SerializationBridgeFormatKind?> FormatProperty =
        AvaloniaProperty.Register<CodeEditor, SerializationBridgeFormatKind?>(nameof(Format));

    public static readonly StyledProperty<string?> LanguageExtensionProperty =
        AvaloniaProperty.Register<CodeEditor, string?>(nameof(LanguageExtension));

    public static readonly StyledProperty<FormatDiagnostic?> DiagnosticProperty =
        AvaloniaProperty.Register<CodeEditor, FormatDiagnostic?>(nameof(Diagnostic));

    public static readonly StyledProperty<bool> IsReadOnlyProperty =
        AvaloniaProperty.Register<CodeEditor, bool>(nameof(IsReadOnly));

    public static readonly StyledProperty<bool> ShowLineNumbersProperty =
        AvaloniaProperty.Register<CodeEditor, bool>(nameof(ShowLineNumbers), defaultValue: true);

    public static readonly StyledProperty<bool> WordWrapProperty =
        AvaloniaProperty.Register<CodeEditor, bool>(nameof(WordWrap), defaultValue: true);

    public static readonly StyledProperty<double> EditorFontSizeProperty =
        AvaloniaProperty.Register<CodeEditor, double>(nameof(EditorFontSize), defaultValue: 13.0);

    private readonly EditorErrorMarkerRenderer _errorMarkerRenderer;
    private RegistryOptions? _registryOptions;
    private TextMate.Installation? _textMateInstallation;
    private bool _isSyncingText;

    public CodeEditor()
    {
        InitializeComponent();

        _errorMarkerRenderer = new EditorErrorMarkerRenderer(InnerEditor.TextArea.TextView);
        InnerEditor.TextArea.TextView.BackgroundRenderers.Add(_errorMarkerRenderer);
        InnerEditor.TextArea.TextView.PointerHover += OnTextViewPointerHover;
        InnerEditor.TextArea.TextView.PointerHoverStopped += OnTextViewPointerHoverStopped;

        InnerEditor.TextChanged += OnInnerEditorTextChanged;
        AttachedToVisualTree += OnAttachedToVisualTree;
        DetachedFromVisualTree += OnDetachedFromVisualTree;
        ActualThemeVariantChanged += OnActualThemeVariantChanged;
    }

    public string Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public SerializationBridgeFormatKind? Format
    {
        get => GetValue(FormatProperty);
        set => SetValue(FormatProperty, value);
    }

    public string? LanguageExtension
    {
        get => GetValue(LanguageExtensionProperty);
        set => SetValue(LanguageExtensionProperty, value);
    }

    public FormatDiagnostic? Diagnostic
    {
        get => GetValue(DiagnosticProperty);
        set => SetValue(DiagnosticProperty, value);
    }

    public bool IsReadOnly
    {
        get => GetValue(IsReadOnlyProperty);
        set => SetValue(IsReadOnlyProperty, value);
    }

    public bool ShowLineNumbers
    {
        get => GetValue(ShowLineNumbersProperty);
        set => SetValue(ShowLineNumbersProperty, value);
    }

    public bool WordWrap
    {
        get => GetValue(WordWrapProperty);
        set => SetValue(WordWrapProperty, value);
    }

    public double EditorFontSize
    {
        get => GetValue(EditorFontSizeProperty);
        set => SetValue(EditorFontSizeProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == TextProperty)
        {
            SyncTextToInnerEditor(change.GetNewValue<string>());
        }
        else if (change.Property == FormatProperty || change.Property == LanguageExtensionProperty)
        {
            ApplyGrammar();
        }
        else if (change.Property == DiagnosticProperty)
        {
            SyncDiagnostic(change.GetNewValue<FormatDiagnostic?>());
        }
        else if (change.Property == IsReadOnlyProperty)
        {
            InnerEditor.IsReadOnly = change.GetNewValue<bool>();
        }
        else if (change.Property == ShowLineNumbersProperty)
        {
            InnerEditor.ShowLineNumbers = change.GetNewValue<bool>();
        }
        else if (change.Property == WordWrapProperty)
        {
            InnerEditor.WordWrap = change.GetNewValue<bool>();
        }
        else if (change.Property == EditorFontSizeProperty)
        {
            InnerEditor.FontSize = change.GetNewValue<double>();
        }
    }

    private void OnAttachedToVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        InitializeTextMate();
        SyncTextToInnerEditor(Text);
        ApplyGrammar();
        SyncDiagnostic(Diagnostic);
    }

    private void OnDetachedFromVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        DisposeTextMate();
    }

    private void OnActualThemeVariantChanged(object? sender, EventArgs e)
    {
        if (_textMateInstallation is null)
        {
            return;
        }

        _registryOptions = new RegistryOptions(GetCurrentThemeName());
        _textMateInstallation.SetTheme(_registryOptions.GetDefaultTheme());
    }

    private void OnInnerEditorTextChanged(object? sender, EventArgs e)
    {
        if (_isSyncingText)
        {
            return;
        }

        _isSyncingText = true;
        try
        {
            string current = InnerEditor.Text ?? string.Empty;
            if (Text != current)
            {
                SetCurrentValue(TextProperty, current);
            }
        }
        finally
        {
            _isSyncingText = false;
        }
    }

    private void SyncTextToInnerEditor(string? value)
    {
        if (_isSyncingText)
        {
            return;
        }

        string safeValue = value ?? string.Empty;
        if (InnerEditor.Text == safeValue)
        {
            return;
        }

        _isSyncingText = true;
        try
        {
            InnerEditor.Text = safeValue;
        }
        finally
        {
            _isSyncingText = false;
        }
    }

    private void SyncDiagnostic(FormatDiagnostic? diagnostic)
    {
        _errorMarkerRenderer.SetDiagnostic(diagnostic);
        if (diagnostic is null)
        {
            ToolTip.SetIsOpen(InnerEditor, false);
            ToolTip.SetTip(InnerEditor, null);
        }
    }

    private void OnTextViewPointerHover(object? sender, PointerEventArgs e)
    {
        FormatDiagnostic? diagnostic = _errorMarkerRenderer.Diagnostic;
        if (diagnostic is null || !_errorMarkerRenderer.TryGetErrorLineNumber(out int errorLine))
        {
            return;
        }

        TextViewPosition? pos = InnerEditor.GetPositionFromPoint(e.GetPosition(InnerEditor));
        if (pos is { } textPos && textPos.Line == errorLine)
        {
            ToolTip.SetTip(InnerEditor, $"第 {diagnostic.Line} 行，第 {diagnostic.Column} 列：{diagnostic.Message}");
            ToolTip.SetIsOpen(InnerEditor, true);
        }
        else
        {
            ToolTip.SetIsOpen(InnerEditor, false);
        }
    }

    private void OnTextViewPointerHoverStopped(object? sender, PointerEventArgs e)
    {
        ToolTip.SetIsOpen(InnerEditor, false);
    }

    private void InitializeTextMate()
    {
        DisposeTextMate();
        _registryOptions = new RegistryOptions(GetCurrentThemeName());
        _textMateInstallation = InnerEditor.InstallTextMate(_registryOptions);
    }

    private void DisposeTextMate()
    {
        _textMateInstallation?.Dispose();
        _textMateInstallation = null;
    }

    private void ApplyGrammar()
    {
        if (_textMateInstallation is null || _registryOptions is null)
        {
            return;
        }

        string? extension = ResolveExtension();
        if (string.IsNullOrWhiteSpace(extension))
        {
            _textMateInstallation.SetGrammar(null);
            return;
        }

        string normalizedExt = extension.StartsWith('.') ? extension : "." + extension;
        Language? language = _registryOptions.GetLanguageByExtension(normalizedExt);
        string? scope = language is null ? null : _registryOptions.GetScopeByLanguageId(language.Id);
        _textMateInstallation.SetGrammar(scope);
    }

    private string? ResolveExtension()
    {
        if (Format is { } kind)
        {
            return kind switch
            {
                SerializationBridgeFormatKind.Json => ".json",
                SerializationBridgeFormatKind.Xml or SerializationBridgeFormatKind.Xaml => ".xml",
                SerializationBridgeFormatKind.Yaml => ".yaml",
                SerializationBridgeFormatKind.Toml => ".ini",
                _ => null
            };
        }

        return LanguageExtension;
    }

    private ThemeName GetCurrentThemeName() =>
        ActualThemeVariant == ThemeVariant.Light ? ThemeName.LightPlus : ThemeName.DarkPlus;
}
