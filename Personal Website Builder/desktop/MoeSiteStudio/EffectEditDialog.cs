using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MoeSiteStudio;

/// <summary>「飘落花瓣 / 闪烁星光」修改窗口的返回值。</summary>
public sealed class ParticleEditResult
{
    public bool Fullscreen;
    public int Count;
    public double Speed;
    public string Color = "";
}

/// <summary>「鼠标光晕」修改窗口的返回值。</summary>
public sealed class GlowEditResult
{
    public int Size;
    public string Color = "";
}

/// <summary>
/// 修改内置页面特效的小窗口（文字类特效可修改显示文字；保存后立即生效）。
/// 页面特效不走组件详细设置那一套逻辑，而是通过双击直接打开修改。
/// </summary>
public static class EffectEditDialog
{
    public static string ShowText(Window owner, string effectLabel, string hint, string text)
    {
        string result = null;
        var dlg = Dlg.MakeWindow(owner, "修改页面特效 · " + effectLabel, 480, 280);
        var root = new StackPanel { Margin = new Thickness(20, 6, 20, 16) };
        root.Children.Add(Ui.Text(hint, 11.5, Ui.BrMuted, wrap: true));
        var box = Ui.Input(text ?? "", null, true, 84);
        box.Margin = new Thickness(0, 8, 0, 0);
        root.Children.Add(Ui.Field("显示文字", box));
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        row.Children.Add(Ui.Btn("取消", false, () => dlg.Close()));
        var ok = Ui.Btn("💾 保存修改", true, () =>
        {
            result = box.Text ?? "";
            dlg.Close();
        });
        ok.Margin = new Thickness(8, 0, 0, 0);
        row.Children.Add(ok);
        root.Children.Add(row);
        dlg.Body = root;
        dlg.SizeToContent = SizeToContent.Height;
        dlg.ClearValue(FrameworkElement.HeightProperty);
        dlg.Loaded += (s, e) => { try { box.Focus(); box.SelectAll(); } catch { } };
        dlg.ShowDialog();
        return result;
    }

    /// <summary>修改「飘落花瓣 / 闪烁星光」：整页全屏开关、粒子数量、播放速度、粒子颜色（均可即时生效）。</summary>
    public static ParticleEditResult ShowParticle(Window owner, string effectLabel, int count, double speed, string color, bool fullscreen, int defaultCount, bool isStars)
    {
        ParticleEditResult result = null;
        var dlg = Dlg.MakeWindow(owner, "修改页面特效 · " + effectLabel, 520, 380);
        var root = new StackPanel { Margin = new Thickness(20, 6, 20, 16) };
        var particleName = isStars ? "星星" : "花瓣";
        root.Children.Add(Ui.Text($"调整「{effectLabel}」的粒子数量、播放速度与颜色，保存后立即生效。", 11.5, Ui.BrMuted, wrap: true));

        var bgOn = fullscreen;
        var bgCheck = Ui.Check("作为整个页面的背景粒子（默认全屏生效；关闭后只在区块位置显示）", bgOn, b => bgOn = b);
        bgCheck.Margin = new Thickness(0, 10, 0, 10);
        root.Children.Add(bgCheck);

        var cnt = Math.Clamp(count, 1, 120);
        root.Children.Add(Ui.Field($"{particleName}数量", Ui.SliderRow(1, 120, cnt, " 个", v => cnt = Math.Clamp(v, 1, 120)),
            $"默认 {defaultCount} 个；数量越多画面越密集"));

        var spd = Math.Clamp(speed <= 0 ? 1 : speed, 0.2, 4);
        var spdGrid = new Grid();
        spdGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        spdGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var spdSlider = new Slider { Minimum = 0.2, Maximum = 4, Value = spd, IsSnapToTickEnabled = true, TickFrequency = 0.1, VerticalAlignment = VerticalAlignment.Center };
        var spdText = Ui.Text($"x{spd:0.0} 倍", 12, Ui.BrMuted, bold: true);
        spdText.Margin = new Thickness(8, 0, 0, 0);
        spdText.MinWidth = 58;
        spdSlider.ValueChanged += (s, e) =>
        {
            spd = Math.Clamp(Math.Round(spdSlider.Value, 1), 0.2, 4);
            spdText.Text = $"x{spd:0.0} 倍";
        };
        Grid.SetColumn(spdSlider, 0);
        spdGrid.Children.Add(spdSlider);
        Grid.SetColumn(spdText, 1);
        spdGrid.Children.Add(spdText);
        root.Children.Add(Ui.Field("播放速度", spdGrid, "0.2–4 倍：数值越大飘落 / 闪烁越快"));

        var pickedColor = (color ?? "").Trim();
        var swatch = new Border
        {
            Width = 32, Height = 30, CornerRadius = new CornerRadius(8),
            Background = string.IsNullOrEmpty(pickedColor) ? Ui.BrSoftBg : Ui.HexBrush(pickedColor, Ui.BrSoftBg),
            BorderBrush = Ui.BrBorderStrong, BorderThickness = new Thickness(1),
            Cursor = System.Windows.Input.Cursors.Hand, ToolTip = L.T("点击选择颜色"),
        };
        swatch.MouseLeftButtonDown += (s, e) =>
        {
            var picked = Dlg.PickColor(dlg, string.IsNullOrWhiteSpace(pickedColor) ? (isStars ? "#ffd166" : "#ff9ec7") : pickedColor, isStars ? "选择星星颜色" : "选择花瓣颜色");
            if (picked != null)
            {
                pickedColor = picked;
                swatch.Background = Ui.HexBrush(picked, Ui.BrSoftBg);
            }
        };
        var colorRow = new StackPanel { Orientation = Orientation.Horizontal };
        colorRow.Children.Add(swatch);
        var colorReset = Ui.Btn("默认色（跟随主题）", false, () =>
        {
            pickedColor = "";
            swatch.Background = Ui.BrSoftBg;
        }, small: true);
        colorReset.Margin = new Thickness(8, 0, 0, 0);
        colorRow.Children.Add(colorReset);
        root.Children.Add(Ui.Field("粒子颜色（留空 = 跟随主题色）", colorRow));

        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        row.Children.Add(Ui.Btn("取消", false, () => dlg.Close()));
        var ok = Ui.Btn("💾 保存修改", true, () =>
        {
            result = new ParticleEditResult
            {
                Fullscreen = bgOn,
                Count = Math.Clamp(cnt, 1, 120),
                Speed = Math.Clamp(Math.Round(spd, 1), 0.2, 4),
                Color = pickedColor ?? "",
            };
            dlg.Close();
        });
        ok.Margin = new Thickness(8, 0, 0, 0);
        row.Children.Add(ok);
        root.Children.Add(row);
        dlg.Body = root;
        dlg.SizeToContent = SizeToContent.Height;
        dlg.ClearValue(FrameworkElement.HeightProperty);
        dlg.ShowDialog();
        return result;
    }

    /// <summary>修改「鼠标光晕」：光晕大小与颜色（保存后立即生效）。</summary>
    public static GlowEditResult ShowCursorGlow(Window owner, string effectLabel, int size, string color)
    {
        GlowEditResult result = null;
        var dlg = Dlg.MakeWindow(owner, "修改页面特效 · " + effectLabel, 500, 320);
        var root = new StackPanel { Margin = new Thickness(20, 6, 20, 16) };
        root.Children.Add(Ui.Text("调整鼠标光晕的大小与颜色，保存后立即生效。", 11.5, Ui.BrMuted, wrap: true));

        var sz = Math.Clamp(size <= 0 ? 32 : size, 12, 200);
        root.Children.Add(Ui.Field("光晕大小", Ui.SliderRow(12, 200, sz, "px", v => sz = Math.Clamp(v, 12, 200)),
            "默认 32px；跟随鼠标移动的柔和光晕"));

        var pickedColor = (color ?? "").Trim();
        var swatch = new Border
        {
            Width = 32, Height = 30, CornerRadius = new CornerRadius(8),
            Background = string.IsNullOrEmpty(pickedColor) ? Ui.BrSoftBg : Ui.HexBrush(pickedColor, Ui.BrSoftBg),
            BorderBrush = Ui.BrBorderStrong, BorderThickness = new Thickness(1),
            Cursor = System.Windows.Input.Cursors.Hand, ToolTip = L.T("点击选择颜色"),
        };
        swatch.MouseLeftButtonDown += (s, e) =>
        {
            var picked = Dlg.PickColor(dlg, string.IsNullOrWhiteSpace(pickedColor) ? "#4fb8dc" : pickedColor, "选择光晕颜色");
            if (picked != null)
            {
                pickedColor = picked;
                swatch.Background = Ui.HexBrush(picked, Ui.BrSoftBg);
            }
        };
        var colorRow = new StackPanel { Orientation = Orientation.Horizontal };
        colorRow.Children.Add(swatch);
        var colorReset = Ui.Btn("默认色（跟随主题）", false, () =>
        {
            pickedColor = "";
            swatch.Background = Ui.BrSoftBg;
        }, small: true);
        colorReset.Margin = new Thickness(8, 0, 0, 0);
        colorRow.Children.Add(colorReset);
        root.Children.Add(Ui.Field("光晕颜色（留空 = 跟随主题色）", colorRow));

        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        row.Children.Add(Ui.Btn("取消", false, () => dlg.Close()));
        var ok = Ui.Btn("💾 保存修改", true, () =>
        {
            result = new GlowEditResult { Size = Math.Clamp(sz, 12, 200), Color = pickedColor ?? "" };
            dlg.Close();
        });
        ok.Margin = new Thickness(8, 0, 0, 0);
        row.Children.Add(ok);
        root.Children.Add(row);
        dlg.Body = root;
        dlg.SizeToContent = SizeToContent.Height;
        dlg.ClearValue(FrameworkElement.HeightProperty);
        dlg.ShowDialog();
        return result;
    }
}
