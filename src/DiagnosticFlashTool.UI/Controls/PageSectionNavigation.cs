using System.Windows.Controls;

namespace DiagnosticFlashTool.UI.Controls;

/// <summary>在固定的页内分类之间切换。选中分类后，始终保留一个活动项。</summary>
public sealed class PageSectionNavigation : ListBox
{
    protected override void OnSelectionChanged(SelectionChangedEventArgs e)
    {
        // 单选列表允许 Ctrl + 单击取消选择，导航栏取消后会隐藏对应的内容页。
        if (SelectedIndex < 0 && e.RemovedItems.Count == 1 && Items.Contains(e.RemovedItems[0]))
        {
            SetCurrentValue(SelectedItemProperty, e.RemovedItems[0]);
            return;
        }

        base.OnSelectionChanged(e);
    }
}
