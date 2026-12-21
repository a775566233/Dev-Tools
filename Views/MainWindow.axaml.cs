using Avalonia.Controls;
using DEV_TOOLS.ViewModels;

namespace DEV_TOOLS.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        SizeChanged += OnWindowSizeChanged;
    }

    private void OnWindowSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        if (DataContext is MainWindowViewModel vm)
        {
            vm.UpdateResponsivePane(e.NewSize.Width);
        }
    }
}