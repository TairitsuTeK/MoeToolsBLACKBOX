using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace MoeSiteStudio;

/// <summary>
/// 粒子图片绘制窗口：64×64 像素画布，支持画笔 / 橡皮 / 颜色 / 笔刷大小 / 清空 / 导入图片，
/// 保存后返回 PNG data URL（写入自定义特效的粒子配置，随预设一起保存与导出）。
/// </summary>
public static class ParticleDrawDialog
{
    private const int Size = 64;
    private const int Display = 256;

    private static readonly string[] Palette =
    {
        "#ffffff", "#ffd6e7", "#ff6fa5", "#ffb703", "#ffe066", "#7cd6f0",
        "#35b7d8", "#4fb8dc", "#6f8cff", "#8b5cf6", "#2fc8b8", "#16a34a",
    };

    /// <summary>把 PNG data URL 解码为 WPF 图像（用于自定义粒子缩略图）。</summary>
    public static ImageSource BitmapFromDataUrl(string dataUrl)
    {
        try
        {
            var comma = dataUrl?.IndexOf(',') ?? -1;
            if (comma < 0) return null;
            var bytes = Convert.FromBase64String(dataUrl.Substring(comma + 1));
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.StreamSource = new MemoryStream(bytes);
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>把外部图片导入为 64×64 的 PNG data URL（保持比例、居中、透明背景）。</summary>
    public static string ImportAsDataUrl(string filePath)
    {
        if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return null;
        var src = new BitmapImage();
        src.BeginInit();
        src.CacheOption = BitmapCacheOption.OnLoad;
        src.UriSource = new Uri(filePath, UriKind.Absolute);
        src.EndInit();
        src.Freeze();
        var pixels = new byte[Size * Size * 4];
        DrawIntoPixels(src, pixels);
        return EncodePng(BitmapSource.Create(Size, Size, 96, 96, PixelFormats.Bgra32, null, pixels, Size * 4));
    }

    private static string EncodePng(BitmapSource source)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(source));
        using var ms = new MemoryStream();
        encoder.Save(ms);
        return "data:image/png;base64," + Convert.ToBase64String(ms.ToArray());
    }

    /// <summary>把任意图片按比例绘制到 64×64 透明画布并写出 Bgra32 像素。</summary>
    private static void DrawIntoPixels(BitmapSource src, byte[] pixels)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, Size, Size));
            var scale = Math.Min((double)Size / Math.Max(1, src.PixelWidth), (double)Size / Math.Max(1, src.PixelHeight));
            var w = src.PixelWidth * scale;
            var h = src.PixelHeight * scale;
            dc.DrawImage(src, new Rect((Size - w) / 2, (Size - h) / 2, w, h));
        }
        var rtb = new RenderTargetBitmap(Size, Size, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(visual);
        var pb = new byte[Size * Size * 4];
        rtb.CopyPixels(pb, Size * 4, 0);
        for (int i = 0; i < Size * Size; i++)
        {
            byte a = pb[i * 4 + 3];
            if (a == 0)
            {
                pixels[i * 4] = 0;
                pixels[i * 4 + 1] = 0;
                pixels[i * 4 + 2] = 0;
                pixels[i * 4 + 3] = 0;
                continue;
            }
            byte b = pb[i * 4], g = pb[i * 4 + 1], r = pb[i * 4 + 2];
            if (a < 255)
            {
                b = (byte)Math.Min(255, b * 255 / a);
                g = (byte)Math.Min(255, g * 255 / a);
                r = (byte)Math.Min(255, r * 255 / a);
            }
            pixels[i * 4] = b;
            pixels[i * 4 + 1] = g;
            pixels[i * 4 + 2] = r;
            pixels[i * 4 + 3] = a;
        }
    }

    private static void LoadDataUrlIntoPixels(string dataUrl, byte[] pixels)
    {
        if (BitmapFromDataUrl(dataUrl) is BitmapSource src) DrawIntoPixels(src, pixels);
    }

    private static DrawingBrush CheckerBrush()
    {
        var group = new DrawingGroup();
        group.Children.Add(new GeometryDrawing(Brushes.White, null, new RectangleGeometry(new Rect(0, 0, 16, 16))));
        var tile = Ui.HexBrush("#e6eef4", Brushes.Gainsboro);
        group.Children.Add(new GeometryDrawing(tile, null, new RectangleGeometry(new Rect(0, 0, 8, 8))));
        group.Children.Add(new GeometryDrawing(tile, null, new RectangleGeometry(new Rect(8, 8, 8, 8))));
        return new DrawingBrush(group)
        {
            TileMode = TileMode.Tile,
            Viewport = new Rect(0, 0, 16, 16),
            ViewportUnits = BrushMappingMode.Absolute,
            Stretch = Stretch.None,
        };
    }

    /// <summary>打开绘制窗口；existingDataUrl 不为空时在其基础上继续编辑。返回 PNG data URL，取消返回 null。</summary>
    public static string Show(Window owner, string existingDataUrl)
    {
        var pixels = new byte[Size * Size * 4];
        if (!string.IsNullOrEmpty(existingDataUrl)) LoadDataUrlIntoPixels(existingDataUrl, pixels);
        var wb = new WriteableBitmap(Size, Size, 96, 96, PixelFormats.Bgra32, null);
        void Flush() => wb.WritePixels(new Int32Rect(0, 0, Size, Size), pixels, Size * 4, 0);
        Flush();

        string brushColor = "#ff6fa5";
        int brushSize = 2;
        bool eraser = false;
        string result = null;

        var dlg = Dlg.MakeWindow(owner, "绘制粒子图片", 520, 660);
        var root = new StackPanel { Margin = new Thickness(18, 4, 18, 14) };
        root.Children.Add(Ui.Text("🎨 在 64×64 画布上画出你的粒子图案，保存后会作为「自定义图片粒子」使用。", 12, Ui.BrMuted, wrap: true));

        var pal = new WrapPanel { Margin = new Thickness(0, 8, 0, 4) };
        var swatches = new List<Border>();
        CheckBox eraserBox = null;
        foreach (var c in Palette)
        {
            var color = c;
            var sw = new Border
            {
                Width = 28, Height = 28, CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 0, 6, 6),
                Background = Ui.HexBrush(color, Brushes.White), BorderBrush = Ui.BrBorderStrong, BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand, ToolTip = color,
            };
            swatches.Add(sw);
            sw.MouseLeftButtonDown += (s, e) =>
            {
                brushColor = color;
                eraser = false;
                if (eraserBox != null) eraserBox.IsChecked = false;
                foreach (var x in swatches)
                {
                    x.BorderBrush = Ui.BrBorderStrong;
                    x.BorderThickness = new Thickness(1);
                }
                sw.BorderBrush = Ui.BrPrimary;
                sw.BorderThickness = new Thickness(2);
            };
            pal.Children.Add(sw);
        }
        var customColor = Ui.Btn("自定义颜色…", false, () =>
        {
            var picked = Dlg.PickColor(dlg, brushColor, "选择画笔颜色");
            if (picked == null) return;
            brushColor = picked;
            eraser = false;
            if (eraserBox != null) eraserBox.IsChecked = false;
        }, small: true);
        customColor.Margin = new Thickness(0, 0, 0, 6);
        pal.Children.Add(customColor);
        root.Children.Add(pal);
        swatches[2].BorderBrush = Ui.BrPrimary;
        swatches[2].BorderThickness = new Thickness(2);

        var tools = new WrapPanel { Margin = new Thickness(0, 2, 0, 8) };
        eraserBox = Ui.Check("橡皮擦", false, b => eraser = b);
        eraserBox.Margin = new Thickness(0, 0, 14, 0);
        eraserBox.VerticalAlignment = VerticalAlignment.Center;
        tools.Children.Add(eraserBox);
        var sizePanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
        var sizeLabel = Ui.Text("笔刷 2px", 12, Ui.BrMuted, bold: true);
        sizeLabel.VerticalAlignment = VerticalAlignment.Center;
        sizeLabel.Margin = new Thickness(0, 0, 6, 0);
        var sizeSlider = new Slider { Minimum = 1, Maximum = 8, Value = 2, Width = 110, IsSnapToTickEnabled = true, TickFrequency = 1, VerticalAlignment = VerticalAlignment.Center };
        sizeSlider.ValueChanged += (s, e) =>
        {
            brushSize = (int)Math.Round(sizeSlider.Value);
            sizeLabel.Text = $"笔刷 {brushSize}px";
        };
        sizePanel.Children.Add(sizeLabel);
        sizePanel.Children.Add(sizeSlider);
        tools.Children.Add(sizePanel);
        tools.Children.Add(Ui.Btn("清空画布", false, () =>
        {
            Array.Clear(pixels, 0, pixels.Length);
            Flush();
        }, small: true));
        root.Children.Add(tools);

        var canvasHost = new Border
        {
            Width = Display, Height = Display, HorizontalAlignment = HorizontalAlignment.Center,
            BorderBrush = Ui.BrBorderStrong, BorderThickness = new Thickness(1), Background = CheckerBrush(),
            Cursor = Cursors.Cross, Margin = new Thickness(0, 4, 0, 8), ClipToBounds = true,
        };
        var canvasImage = new Image { Source = wb, Stretch = Stretch.Fill, Width = Display, Height = Display };
        RenderOptions.SetBitmapScalingMode(canvasImage, BitmapScalingMode.NearestNeighbor);
        canvasHost.Child = canvasImage;
        root.Children.Add(canvasHost);

        Color ParseColor(string hex)
        {
            try { return (Color)ColorConverter.ConvertFromString(hex); }
            catch { return Colors.HotPink; }
        }
        void PaintDot(int cx, int cy)
        {
            var r = Math.Max(0.6, brushSize / 2.0);
            var reach = (int)Math.Ceiling(r);
            for (int dy = -reach; dy <= reach; dy++)
            {
                for (int dx = -reach; dx <= reach; dx++)
                {
                    if (dx * dx + dy * dy > r * r) continue;
                    int x = cx + dx, y = cy + dy;
                    if (x < 0 || y < 0 || x >= Size || y >= Size) continue;
                    int i = (y * Size + x) * 4;
                    if (eraser)
                    {
                        pixels[i] = 0;
                        pixels[i + 1] = 0;
                        pixels[i + 2] = 0;
                        pixels[i + 3] = 0;
                    }
                    else
                    {
                        var col = ParseColor(brushColor);
                        pixels[i] = col.B;
                        pixels[i + 1] = col.G;
                        pixels[i + 2] = col.R;
                        pixels[i + 3] = 255;
                    }
                }
            }
        }
        bool drawingStroke = false;
        int lastX = -1, lastY = -1;
        (int x, int y) PointOf(MouseEventArgs e)
        {
            var p = e.GetPosition(canvasHost);
            int x = (int)Math.Floor(p.X / Display * Size);
            int y = (int)Math.Floor(p.Y / Display * Size);
            return (Math.Clamp(x, 0, Size - 1), Math.Clamp(y, 0, Size - 1));
        }
        void StrokeTo(int x, int y)
        {
            if (lastX < 0)
            {
                PaintDot(x, y);
            }
            else
            {
                var steps = Math.Max(Math.Abs(x - lastX), Math.Abs(y - lastY));
                if (steps == 0) PaintDot(x, y);
                for (int s = 1; s <= steps; s++)
                    PaintDot(lastX + (x - lastX) * s / steps, lastY + (y - lastY) * s / steps);
            }
            lastX = x;
            lastY = y;
            Flush();
        }
        canvasHost.MouseLeftButtonDown += (s, e) =>
        {
            drawingStroke = true;
            lastX = -1;
            lastY = -1;
            var pt = PointOf(e);
            StrokeTo(pt.x, pt.y);
            canvasHost.CaptureMouse();
            e.Handled = true;
        };
        canvasHost.MouseMove += (s, e) =>
        {
            if (!drawingStroke) return;
            var pt = PointOf(e);
            StrokeTo(pt.x, pt.y);
        };
        canvasHost.MouseLeftButtonUp += (s, e) =>
        {
            drawingStroke = false;
            lastX = -1;
            lastY = -1;
            canvasHost.ReleaseMouseCapture();
            e.Handled = true;
        };

        var tip = Ui.Text("提示：画布的透明区域不会显示；保存后粒子会按大小自动缩放，适合画星星、花瓣、爱心等单张图案。", 10.5, Ui.BrFaint, wrap: true);
        tip.Margin = new Thickness(0, 0, 0, 6);
        root.Children.Add(tip);

        var actions = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 4, 0, 0) };
        var importBtn = Ui.Btn("📁 导入图片", false, () =>
        {
            var ofd = new OpenFileDialog { Title = "选择粒子图片", Filter = "图片文件|*.png;*.jpg;*.jpeg;*.gif;*.webp;*.bmp;*.ico|所有文件|*.*" };
            if (ofd.ShowDialog(dlg) != true) return;
            try
            {
                var src = new BitmapImage();
                src.BeginInit();
                src.CacheOption = BitmapCacheOption.OnLoad;
                src.UriSource = new Uri(ofd.FileName, UriKind.Absolute);
                src.EndInit();
                src.Freeze();
                Array.Clear(pixels, 0, pixels.Length);
                DrawIntoPixels(src, pixels);
                Flush();
            }
            catch (Exception ex)
            {
                Dlg.Warn(dlg, "导入图片失败：" + ex.Message);
            }
        });
        importBtn.Margin = new Thickness(0, 0, 8, 0);
        actions.Children.Add(importBtn);
        actions.Children.Add(Ui.Btn("取消", false, () => dlg.Close()));
        var ok = Ui.Btn("✓ 使用这张图片", true, () =>
        {
            var src = BitmapSource.Create(Size, Size, 96, 96, PixelFormats.Bgra32, null, pixels, Size * 4);
            result = EncodePng(src);
            dlg.Close();
        });
        ok.Margin = new Thickness(8, 0, 0, 0);
        actions.Children.Add(ok);
        root.Children.Add(actions);

        dlg.Body = root;
        dlg.ShowDialog();
        return result;
    }
}
