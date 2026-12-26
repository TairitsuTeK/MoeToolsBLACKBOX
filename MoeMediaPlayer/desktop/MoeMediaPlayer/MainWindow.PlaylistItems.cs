using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace MoeMediaPlayer;

public partial class MainWindow
{
    private sealed class PlaylistRowRef
    {
        public Border Row;
        public TextBlock Sub;
        public TextBlock GlyphText;
        public bool Selected;
    }

    private static string ItemSubText(MediaItem item) => (item.IsVideoGuess ? "视频" : "音频") + " · " + item.Ext.ToUpperInvariant();

    /// <summary>播放列表列表变化时重建行；仅切换当前曲目时只更新选中态（避免整表重建造成卡顿）。</summary>
    private void RefreshPlaylist()
    {
        if (_listPanel == null) return;
        if (_renderedPlaylistVersion == _playlistVersion && _listRows.Count == _playlist.Count)
        {
            UpdatePlaylistSelection();
            return;
        }
        RebuildPlaylistRows();
    }

    private void RebuildPlaylistRows()
    {
        var m = _layout;
        _listPanel.Children.Clear();
        _listRows.Clear();
        _listCount.Text = $"{_playlist.Count} 项";
        _listEmpty.Visibility = _playlist.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        for (int i = 0; i < _playlist.Count; i++)
        {
            int idx = i;
            var item = _playlist[i];
            var selected = i == _currentIndex;
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var glyphSize = m.ListIconSize;
            var glyphText = new TextBlock
            {
                Text = item.IsVideoGuess ? "▶" : "♪", FontSize = Math.Round(glyphSize * 0.43), FontWeight = FontWeights.Bold,
                Foreground = item.IsVideoGuess ? Ui.HexBrush("#3b82c4", Ui.BrPrimaryStrong) : Ui.HexBrush("#e0568c", Ui.BrPrimaryStrong),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            };
            var glyph = new Border
            {
                Width = glyphSize, Height = glyphSize, CornerRadius = new CornerRadius(glyphSize * 0.28), VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 7, 0),
                Background = item.IsVideoGuess ? Ui.HexBrush("#e0f2fe", Ui.BrPrimarySoft) : Ui.HexBrush("#ffe4ef", Ui.BrPrimarySoft),
                Child = glyphText,
            };
            grid.Children.Add(glyph);
            var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            info.Children.Add(new TextBlock { Text = item.Name, FontSize = Ui.Fs(12), FontWeight = FontWeights.SemiBold, Foreground = Ui.BrText, TextTrimming = TextTrimming.CharacterEllipsis });
            var sub = new TextBlock { Text = ItemSubText(item), FontSize = Ui.Fs(10.5), Foreground = Ui.BrMuted, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 1, 0, 0) };
            info.Children.Add(sub);
            Grid.SetColumn(info, 1);
            grid.Children.Add(info);
            var remove = Ui.Btn("✕", false, () => RemoveAt(idx), small: true);
            remove.Padding = new Thickness(6, 2, 6, 2);
            remove.MinWidth = 24;
            remove.FontSize = Ui.Fs(10);
            remove.ToolTip = "从播放列表移除";
            remove.VerticalAlignment = VerticalAlignment.Center;
            remove.PreviewMouseLeftButtonDown += (s, e) => e.Handled = true;
            Grid.SetColumn(remove, 2);
            grid.Children.Add(remove);
            var row = new Border
            {
                Background = selected ? Ui.BrPrimarySoft : Ui.BrPanelSoft,
                BorderBrush = selected ? Ui.BrPrimary : Ui.BrBorder,
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(m.ListItemRadius),
                Padding = new Thickness(m.ListRowPadding), Margin = new Thickness(0, 0, 0, m.ListRowMargin),
                Child = grid, Cursor = Cursors.Hand, ToolTip = item.Path,
            };
            row.MouseLeftButtonDown += (s, e) =>
            {
                e.Handled = true;
                PlayIndex(idx);
            };
            row.MouseEnter += (s, e) => { if (idx != _currentIndex) { row.BorderBrush = Ui.BrPrimary; row.Background = Ui.BrHover; } };
            row.MouseLeave += (s, e) => { if (idx != _currentIndex) { row.BorderBrush = Ui.BrBorder; row.Background = Ui.BrPanelSoft; } };
            _listPanel.Children.Add(row);
            _listRows.Add(new PlaylistRowRef { Row = row, Sub = sub, GlyphText = glyphText, Selected = selected });
        }
        _renderedPlaylistVersion = _playlistVersion;
    }

    private void UpdatePlaylistSelection()
    {
        for (int i = 0; i < _listRows.Count && i < _playlist.Count; i++)
        {
            var r = _listRows[i];
            bool selected = i == _currentIndex;
            if (r.Selected == selected) continue;
            r.Selected = selected;
            r.Row.Background = selected ? Ui.BrPrimarySoft : Ui.BrPanelSoft;
            r.Row.BorderBrush = selected ? Ui.BrPrimary : Ui.BrBorder;
        }
    }

    private void UpdatePlaylistItemAppearance(int idx)
    {
        if (idx < 0 || idx >= _listRows.Count || idx >= _playlist.Count) return;
        var item = _playlist[idx];
        var r = _listRows[idx];
        if (r.Sub != null) r.Sub.Text = ItemSubText(item);
        if (r.GlyphText != null)
        {
            r.GlyphText.Text = item.IsVideoGuess ? "▶" : "♪";
            r.GlyphText.Foreground = item.IsVideoGuess ? Ui.HexBrush("#3b82c4", Ui.BrPrimaryStrong) : Ui.HexBrush("#e0568c", Ui.BrPrimaryStrong);
        }
    }
}
