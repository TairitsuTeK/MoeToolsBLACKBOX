using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MoeToolsBLACKBOX;

public partial class MainWindow
{
    /// <summary>工具图标磁贴：图标 + 名称（参考图吧工具箱的图标网格布局，水色系样式）。</summary>
    private Border BuildLauncherTile(ToolEntry tool)
    {
        var img = new Image
        {
            Source = IconLoader.Load(tool.IconResource),
            Width = 64, Height = 64,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
        var label = new TextBlock
        {
            Text = tool.EnglishName,
            FontSize = Ui.Fs(12),
            HorizontalAlignment = HorizontalAlignment.Center,
            TextAlignment = TextAlignment.Center,
            Margin = new Thickness(0, 8, 0, 0),
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        var sp = new StackPanel();
        sp.Children.Add(img);
        sp.Children.Add(label);
        var tile = new Border
        {
            Width = 124,
            Padding = new Thickness(8, 10, 8, 8),
            Margin = new Thickness(0, 0, 6, 10),
            CornerRadius = new CornerRadius(12),
            Background = Brushes.Transparent,
            BorderBrush = Brushes.Transparent,
            BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand,
            Focusable = true,
            FocusVisualStyle = null,
            Tag = tool.Id,
            Child = sp,
            ToolTip = tool.Name + " · " + tool.EnglishName + "\n" + L.T("双击打开"),
        };
        AutomationProperties.SetName(tile, tool.Name + " · " + tool.EnglishName);
        _tiles[tool.Id] = (tile, label);
        WireLauncherTile(tile, tool);
        return tile;
    }

    /// <summary>按当前分类重建工具图标网格（全部工具 / 网站工具 / 媒体工具）。</summary>
    private void BuildToolGrid()
    {
        if (_gridHost == null) return;
        _gridHost.Children.Clear();
        _tiles.Clear();
        foreach (var tool in _tools)
        {
            if (_category == "site" && tool.Id != ToolCatalog.SiteStudioId) continue;
            if (_category == "media" && tool.Id != ToolCatalog.MediaPlayerId) continue;
            _gridHost.Children.Add(BuildLauncherTile(tool));
        }
        PaintTiles();
    }
}
