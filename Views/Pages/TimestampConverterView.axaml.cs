using Avalonia;
using Avalonia.Controls;
using DEV_TOOLS.ViewModels.Pages;

namespace DEV_TOOLS.Views.Pages;

public partial class TimestampConverterView : UserControl
{
    public TimestampConverterView()
    {
        InitializeComponent();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (DataContext is TimestampConverterViewModel vm)
        {
            vm.OnViewAttached();
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (DataContext is TimestampConverterViewModel vm)
        {
            vm.OnViewDetached();
        }
        base.OnDetachedFromVisualTree(e);
    }
}
