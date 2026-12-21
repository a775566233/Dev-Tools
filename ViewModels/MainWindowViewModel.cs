using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DEV_TOOLS.Models;
using DEV_TOOLS.ViewModels.Pages;

namespace DEV_TOOLS.ViewModels;

public partial class MainWindowViewModel : ViewModelBase
{
    private const double SidebarCollapseThreshold = 760;

    private readonly Dictionary<string, PageViewModelBase> _pageCache = new();
    private readonly List<NavigationItemViewModel> _allLeafItems = new();
    private bool _autoCollapsedByWindow;

    public MainWindowViewModel()
    {
        HomeMenuItem = new NavigationItemViewModel(
            key: "all-tools",
            title: "所有工具",
            description: "浏览全部可用开发工具",
            icon: AppIcons.Home,
            onActivate: OnItemActivated,
            pageFactory: () => new AllToolsViewModel(_allLeafItems));

        SettingsMenuItem = new NavigationItemViewModel(
            key: "settings",
            title: "设置",
            description: "主题、外观与应用偏好设置",
            icon: AppIcons.Settings,
            onActivate: OnItemActivated,
            pageFactory: () => new SettingsViewModel());

        BuildMenuTree();

        // 默认展开第一个分组并定位到“所有工具”页面
        if (MenuGroups.Count > 0)
        {
            MenuGroups[0].IsExpanded = true;
        }

        NavigateTo(HomeMenuItem);
    }

    [ObservableProperty]
    private bool _isPaneOpen = true;

    public double PaneWidth => IsPaneOpen ? 268 : 56;

    [ObservableProperty]
    private string _searchQuery = string.Empty;

    [ObservableProperty]
    private PageViewModelBase? _currentPage;

    public NavigationItemViewModel HomeMenuItem { get; }
    public NavigationItemViewModel SettingsMenuItem { get; }
    public ObservableCollection<NavigationItemViewModel> MenuGroups { get; } = new();

    partial void OnIsPaneOpenChanged(bool value)
    {
        OnPropertyChanged(nameof(PaneWidth));
        if (!value)
        {
            foreach (var group in MenuGroups)
            {
                group.IsExpanded = false;
            }
        }
    }

    partial void OnSearchQueryChanged(string value)
    {
        var query = (value ?? string.Empty).Trim();
        var hasQuery = !string.IsNullOrEmpty(query);

        foreach (var group in MenuGroups)
        {
            var groupMatches = hasQuery && group.Title.Contains(query, StringComparison.OrdinalIgnoreCase);
            var anyChildVisible = false;

            foreach (var child in group.Children)
            {
                var matches = !hasQuery
                    || groupMatches
                    || child.Title.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || child.Description.Contains(query, StringComparison.OrdinalIgnoreCase);

                child.IsVisible = matches;
                if (matches) anyChildVisible = true;
            }

            group.IsVisible = !hasQuery || anyChildVisible;
            if (hasQuery && anyChildVisible)
            {
                group.IsExpanded = true;
            }
        }
    }

    [RelayCommand]
    private void TogglePane()
    {
        _autoCollapsedByWindow = false;
        IsPaneOpen = !IsPaneOpen;
    }

    public void UpdateResponsivePane(double windowWidth)
    {
        if (windowWidth < SidebarCollapseThreshold)
        {
            if (IsPaneOpen)
            {
                _autoCollapsedByWindow = true;
                IsPaneOpen = false;
            }
        }
        else if (_autoCollapsedByWindow)
        {
            _autoCollapsedByWindow = false;
            IsPaneOpen = true;
        }
    }

    private void BuildMenuTree()
    {
        var converters = CreateGroup("converters", "转换类型工具", AppIcons.Converters,
            CreateTool("any_2_any_codec", "序列化转换", "数据序列化与标记格式转换", AppIcons.FileSwap, "转换类型工具",
                () => new SerializationBridgeViewModel()),
            
            CreateTool("timestamp", "时间戳", "时间戳转换工具", AppIcons.Clock, "转换类型工具",
                () => new TimestampConverterViewModel()),
            CreateTool("number-base", "进制转换", "二进制、八进制、十进制与十六进制互转", AppIcons.Hash, "转换类型工具",
                () => new PlaceholderToolViewModel("进制转换", "二进制、八进制、十进制与十六进制互转（示例占位页面，可按需实现）", AppIcons.Hash)));

        var encoders = CreateGroup("encoders", "编码 / 解码类型工具", AppIcons.Encoders,
            CreateTool("base64", "Base64 文本", "UTF-8 文本与 Base64 互相编解码", AppIcons.Encoders, "编码 / 解码类型工具",
                () => new Base64ViewModel()),
            CreateTool("url-codec", "URL 编解码", "对 URL 字符串进行转义与反转义", AppIcons.Link, "编码 / 解码类型工具",
                () => new PlaceholderToolViewModel("URL 编解码", "对 URL 字符串进行转义与反转义（示例占位页面，可按需实现）", AppIcons.Link)));

        var formatters = CreateGroup("formatters", "格式化类型工具", AppIcons.Formatters,
            CreateTool("json-formatter", "JSON 格式化", "美化、压缩并校验 JSON 数据", AppIcons.Braces, "格式化类型工具",
                () => new JsonFormatterViewModel()));

        var textTools = CreateGroup("text", "文本处理类型工具", AppIcons.Text,
            CreateTool("string-utils", "字符串实用工具", "大小写与命名风格转换及文本统计", AppIcons.Text, "文本处理类型工具",
                () => new StringUtilitiesViewModel()));

        MenuGroups.Add(converters);
        MenuGroups.Add(encoders);
        MenuGroups.Add(formatters);
        MenuGroups.Add(textTools);
    }

    private NavigationItemViewModel CreateGroup(
        string key,
        string title,
        Avalonia.Media.Geometry icon,
        params NavigationItemViewModel[] children)
    {
        var group = new NavigationItemViewModel(key, title, string.Empty, icon, OnItemActivated);
        foreach (var child in children)
        {
            group.Children.Add(child);
            _allLeafItems.Add(child);
        }
        return group;
    }

    private NavigationItemViewModel CreateTool(
        string key,
        string title,
        string description,
        Avalonia.Media.Geometry icon,
        string category,
        Func<PageViewModelBase> pageFactory)
    {
        return new NavigationItemViewModel(key, title, description, icon, OnItemActivated, pageFactory, category);
    }

    private void OnItemActivated(NavigationItemViewModel item)
    {
        if (item.HasChildren)
        {
            if (!IsPaneOpen)
            {
                _autoCollapsedByWindow = false;
                IsPaneOpen = true;
                item.IsExpanded = true;
            }
            else
            {
                item.IsExpanded = !item.IsExpanded;
            }
            return;
        }

        NavigateTo(item);
    }

    private void NavigateTo(NavigationItemViewModel item)
    {
        if (item.PageFactory is null) return;

        ClearSelections();
        item.IsSelected = true;

        // 如果从“所有工具”卡片点进来，自动展开对应父分组（仅在侧边栏展开时）
        if (IsPaneOpen)
        {
            var parentGroup = MenuGroups.FirstOrDefault(g => g.Children.Contains(item));
            if (parentGroup is not null)
            {
                parentGroup.IsExpanded = true;
            }
        }

        if (!_pageCache.TryGetValue(item.Key, out var page))
        {
            page = item.PageFactory();
            _pageCache[item.Key] = page;
        }

        CurrentPage = page;
    }

    private void ClearSelections()
    {
        HomeMenuItem.IsSelected = false;
        SettingsMenuItem.IsSelected = false;

        foreach (var group in MenuGroups)
        {
            group.IsSelected = false;
            foreach (var child in group.Children)
            {
                child.IsSelected = false;
            }
        }
    }
}
