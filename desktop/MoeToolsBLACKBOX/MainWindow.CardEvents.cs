using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MoeToolsBLACKBOX;

public partial class MainWindow
{
    /// <summary>磁贴交互：悬停放大高亮；单击选中并显示工具说明；双击启动；键盘 Enter / 空格启动。</summary>
    private void WireLauncherTile(Border tile, ToolEntry tool)
    {
        Ui.AddHoverScale(tile, 1.04, 120);
        tile.MouseEnter += (s, e) => { if (_selectedToolId != tool.Id) tile.Background = Ui.BrHover; };
        tile.MouseLeave += (s, e) => { if (_selectedToolId != tool.Id) tile.Background = Brushes.Transparent; };
        tile.GotKeyboardFocus += (s, e) =>
        {
            if (ReferenceEquals(Keyboard.FocusedElement, tile)) SelectTool(tool);
        };
        tile.MouseLeftButtonDown += (s, e) =>
        {
            tile.Focus();
            SelectTool(tool);
            if (e.ClickCount == 2) LaunchTool(tool);
            e.Handled = true;
        };
        tile.KeyDown += (s, e) =>
        {
            if (e.Key == Key.Enter || e.Key == Key.Space)
            {
                LaunchTool(tool);
                e.Handled = true;
            }
        };
    }
}
