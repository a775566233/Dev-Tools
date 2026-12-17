using Avalonia.Media;

namespace DEV_TOOLS.ViewModels.Pages;

public abstract class PageViewModelBase : ViewModelBase
{
    protected PageViewModelBase(string title, string description, Geometry icon)
    {
        Title = title;
        Description = description;
        Icon = icon;
    }

    public string Title { get; }
    public string Description { get; }
    public Geometry Icon { get; }
}
