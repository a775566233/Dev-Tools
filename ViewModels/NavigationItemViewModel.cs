using System;
using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DEV_TOOLS.ViewModels.Pages;

namespace DEV_TOOLS.ViewModels;

public partial class NavigationItemViewModel : ViewModelBase
{
    private readonly Action<NavigationItemViewModel> _onActivate;

    public NavigationItemViewModel(
        string key,
        string title,
        string description,
        Geometry icon,
        Action<NavigationItemViewModel> onActivate,
        Func<PageViewModelBase>? pageFactory = null,
        string category = "")
    {
        Key = key;
        Title = title;
        Description = description;
        Icon = icon;
        _onActivate = onActivate;
        PageFactory = pageFactory;
        Category = category;
    }

    public string Key { get; }
    public string Title { get; }
    public string Description { get; }
    public string Category { get; }
    public Geometry Icon { get; }
    public Func<PageViewModelBase>? PageFactory { get; }

    public ObservableCollection<NavigationItemViewModel> Children { get; } = new();

    public bool HasChildren => Children.Count > 0;

    [ObservableProperty]
    private bool _isExpanded;

    [ObservableProperty]
    private bool _isSelected;

    [ObservableProperty]
    private bool _isVisible = true;

    public double ChevronAngle => IsExpanded ? 180 : 0;

    partial void OnIsExpandedChanged(bool value)
    {
        OnPropertyChanged(nameof(ChevronAngle));
    }

    [RelayCommand]
    private void Activate()
    {
        _onActivate(this);
    }
}
