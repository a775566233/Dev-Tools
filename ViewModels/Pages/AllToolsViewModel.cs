using System.Collections.Generic;
using System.Collections.ObjectModel;
using DEV_TOOLS.Models;

namespace DEV_TOOLS.ViewModels.Pages;

public partial class AllToolsViewModel : PageViewModelBase
{
    public AllToolsViewModel(IEnumerable<NavigationItemViewModel> tools)
        : base("所有工具", "选择一个开发工具快速开始使用", AppIcons.Home)
    {
        Tools = new ObservableCollection<NavigationItemViewModel>(tools);
    }

    public ObservableCollection<NavigationItemViewModel> Tools { get; }
}
