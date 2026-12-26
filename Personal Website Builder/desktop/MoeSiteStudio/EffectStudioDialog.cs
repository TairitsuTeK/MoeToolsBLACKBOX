using System.Globalization;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Microsoft.Win32;

namespace MoeSiteStudio;

/// <summary>
/// 「创建 / 编辑自定义特效」窗口（复选框模式）：
/// 勾选需要的大类后，下方会列出该类具体可以添加的内容（粒子 / 运动 / 强度 / 速度 / 位置）；
/// 粒子可以叠加多种，并支持用户自己绘制或导入单张粒子图片后使用（以 data URL 保存进预设配置）。
/// </summary>
public static class EffectStudioDialog
{
    private sealed class ParticleRow
    {
        public string Shape = "";
        public string Image = "";
        public bool Checked;
        public int Count = 24;
        public string Color = "";
        public CheckBox Box;
        public Border Swatch;
        public TextBox CountBox;
    }

    private static readonly (string Shape, string Label, string Glyph)[] BuiltinParticles =
    {
        ("star", "星星粒子", "✦"), ("petal", "花瓣粒子", "❀"), ("heart", "爱心粒子", "♥"), ("confetti", "彩纸粒子", "▮"),
        ("dot", "圆点粒子", "●"), ("snow", "雪花粒子", "❄"), ("bubble", "气泡粒子", "○"),
    };

    private static readonly (string Value, string Label)[] PositionOptions =
    {
        ("self", "元素本身"), ("click", "点击位置"), ("cursor", "跟随鼠标"), ("center", "屏幕中心"),
        ("top", "页面顶部"), ("random", "随机位置"), ("selector", "指定元素选择器"),
    };

    private static readonly (string Value, string Label)[] MotionOptions =
    {
        ("up", "向上飘"), ("down", "向下落"), ("burst", "向外扩散"), ("implode", "向内汇聚"),
        ("swing", "左右摆动"), ("spin", "旋转飞舞"), ("bounce", "上下弹跳"), ("random", "随机飘散"),
    };

    private static string OptionLabel((string Value, string Label)[] options, string value)
    {
        foreach (var o in options) if (o.Value == value) return o.Label;
        return options[0].Label;
    }

    public static FxPreset Show(Window owner, FxPreset existing, string contextHint = null)
    {
        var cfg = existing?.Config;
        var posValue = J.S(cfg, "position", "self");
        if (!PositionOptions.Any(o => o.Value == posValue)) posValue = "self";
        var selectorValue = J.S(cfg, "selector", "");
        var motionObj = J.Obj(cfg, "motion");
        var moveValue = motionObj != null ? J.S(motionObj, "move", "up") : J.S(cfg, "motion", "up");
        if (!MotionOptions.Any(o => o.Value == moveValue)) moveValue = "up";
        var distance = motionObj != null ? Math.Clamp(J.I(motionObj, "distance", 60), 10, 400) : 60;
        var intensity = Math.Clamp(J.I(cfg, "intensity", 5), 1, 10);
        double.TryParse(J.S(cfg, "speed", "1"), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedSpeed);
        if (parsedSpeed <= 0) parsedSpeed = 1;
        var speed = Math.Clamp(Math.Round(parsedSpeed, 2), 0.2, 4);

        var builtinRows = new Dictionary<string, ParticleRow>();
        foreach (var p in BuiltinParticles)
            builtinRows[p.Shape] = new ParticleRow { Shape = p.Shape, Count = 24, Checked = existing == null && p.Shape == "star" };
        var customRows = new List<ParticleRow>();
        if (existing != null && cfg?["particles"] is JsonArray pa)
        {
            foreach (var pn in pa)
            {
                if (pn is not JsonObject po) continue;
                var shape = J.S(po, "shape", "star");
                var count = Math.Clamp(J.I(po, "count", 24), 1, 120);
                var color = J.S(po, "color", "");
                var image = J.S(po, "image", "");
                if (shape == "image" && !string.IsNullOrEmpty(image))
                {
                    customRows.Add(new ParticleRow { Shape = "image", Image = image, Checked = true, Count = count, Color = color });
                }
                else if (builtinRows.TryGetValue(shape, out var row))
                {
                    row.Checked = true;
                    row.Count = count;
                    row.Color = color;
                }
            }
        }
        if (builtinRows.Values.All(r => !r.Checked) && customRows.Count == 0) builtinRows["star"].Checked = true;

        bool posOn = true, motOn = true, intOn = true, spdOn = true, parOn = true;
        var pageEffectMode = !string.IsNullOrWhiteSpace(contextHint);
        FxPreset result = null;
        var dlg = Dlg.MakeWindow(owner, existing == null ? "创建自定义特效" : "编辑自定义特效", 1000, 770);

        var root = new Grid { Margin = new Thickness(18, 4, 18, 16) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // 顶部：标题 + 预设名称
        var head = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        var namePanel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        var nameLabel = Ui.Text("预设名称", 11.5, Ui.BrMuted, bold: true);
        nameLabel.VerticalAlignment = VerticalAlignment.Center;
        nameLabel.Margin = new Thickness(0, 0, 6, 0);
        namePanel.Children.Add(nameLabel);
        var nameBox = Ui.Input(existing?.Name ?? "我的自定义特效");
        nameBox.Width = 240;
        nameBox.ToolTip = "保存后显示在左侧效果库和组件交互的特效积木里；鼠标悬停在页面虚线框上也会显示这个名字";
        System.Windows.Automation.AutomationProperties.SetName(nameBox, "预设名称");
        namePanel.Children.Add(nameBox);
        DockPanel.SetDock(namePanel, Dock.Right);
        head.Children.Add(namePanel);
        var titleStack = new StackPanel();
        titleStack.Children.Add(Ui.Text("✨ 自定义特效", 15.5, Ui.BrText, bold: true));
        var subtitle = Ui.Text("勾选需要的大类并设置下方内容，保存后立即生效", 11, Ui.BrMuted);
        subtitle.Margin = new Thickness(0, 3, 0, 0);
        titleStack.Children.Add(subtitle);
        if (!string.IsNullOrWhiteSpace(contextHint))
        {
            var ctx = Ui.Text(contextHint, 11, Ui.BrPrimaryStrong, wrap: true);
            ctx.Margin = new Thickness(0, 5, 0, 0);
            titleStack.Children.Add(ctx);
        }
        head.Children.Add(titleStack);
        root.Children.Add(head);

        // 效果摘要条
        var summaryBorder = new Border
        {
            Background = Ui.BrPrimarySoft, BorderBrush = Ui.BrBorder, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 7, 10, 7), Margin = new Thickness(0, 0, 0, 10),
        };
        var summaryDock = new DockPanel();
        var summaryLabel = Ui.Text("效果摘要", 11, Ui.BrPrimaryStrong, bold: true);
        summaryLabel.VerticalAlignment = VerticalAlignment.Center;
        summaryLabel.Margin = new Thickness(0, 0, 10, 0);
        summaryDock.Children.Add(summaryLabel);
        var summaryText = Ui.Text("", 11.5, Ui.BrText, wrap: true);
        summaryText.VerticalAlignment = VerticalAlignment.Center;
        summaryDock.Children.Add(summaryText);
        summaryBorder.Child = summaryDock;
        Grid.SetRow(summaryBorder, 1);
        root.Children.Add(summaryBorder);

        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Padding = new Thickness(0, 0, 6, 0),
        };
        var cats = new StackPanel();
        scroll.Content = cats;
        Grid.SetRow(scroll, 2);
        root.Children.Add(scroll);

        TextBlock sumPar = null, sumMot = null, sumInt = null, sumSpd = null, sumPos = null;
        void UpdateSummary()
        {
            var particleParts = new List<string>();
            foreach (var p in BuiltinParticles)
            {
                var row = builtinRows[p.Shape];
                if (row.Checked) particleParts.Add(p.Label.Replace("粒子", "") + "×" + Math.Clamp(row.Count, 1, 120));
            }
            foreach (var row in customRows)
                if (row.Checked && !string.IsNullOrEmpty(row.Image)) particleParts.Add("图片×" + Math.Clamp(row.Count, 1, 120));
            var particleSummary = particleParts.Count > 0 ? string.Join("、", particleParts) : (parOn ? "未选择" : "默认星星×24");
            var parts = new List<string> { "粒子：" + particleSummary };
            if (motOn) parts.Add("运动：" + OptionLabel(MotionOptions, moveValue) + "（" + distance + "px）");
            if (intOn) parts.Add("强度：" + intensity + " 级");
            if (spdOn) parts.Add("速度：x" + speed.ToString("0.0", CultureInfo.InvariantCulture));
            if (posOn && !pageEffectMode) parts.Add("位置：" + OptionLabel(PositionOptions, posValue) + (posValue == "selector" && !string.IsNullOrWhiteSpace(selectorValue) ? " " + selectorValue.Trim() : ""));
            summaryText.Text = string.Join("  ·  ", parts);
            if (sumPar != null) sumPar.Text = (parOn ? "" : "已关闭 · ") + particleSummary;
            if (sumMot != null) sumMot.Text = (motOn ? "" : "已关闭 · ") + OptionLabel(MotionOptions, moveValue) + " · " + distance + "px";
            if (sumInt != null) sumInt.Text = (intOn ? "" : "已关闭 · ") + intensity + " 级";
            if (sumSpd != null) sumSpd.Text = (spdOn ? "" : "已关闭 · ") + "x" + speed.ToString("0.0", CultureInfo.InvariantCulture);
            if (sumPos != null) sumPos.Text = (posOn ? "" : "已关闭 · ") + OptionLabel(PositionOptions, posValue);
        }

        // 大类卡片：标题行复选框 + 右侧摘要；勾选后才展开下方具体内容
        Border AddCategory(string glyph, string title, string hint, Action<bool> onToggle, out StackPanel content, out TextBlock headerSummary)
        {
            var card = new Border
            {
                Background = Ui.BrPanel, BorderBrush = Ui.BrBorder, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12), Padding = new Thickness(12, 9, 12, 11), Margin = new Thickness(0, 0, 0, 8),
            };
            var sp = new StackPanel();
            headerSummary = Ui.Text("", 10.5, Ui.BrMuted);
            headerSummary.VerticalAlignment = VerticalAlignment.Center;
            headerSummary.Margin = new Thickness(10, 0, 2, 0);
            headerSummary.TextTrimming = TextTrimming.CharacterEllipsis;
            var cb = new CheckBox
            {
                IsChecked = true, FontSize = 13.5 * Ui.FontScale, FontWeight = FontWeights.Bold, Foreground = Ui.BrText,
                VerticalContentAlignment = VerticalAlignment.Center, Content = $"{glyph} {title}",
            };
            var headRow = new Grid();
            headRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            headRow.Children.Add(cb);
            Grid.SetColumn(headerSummary, 1);
            headRow.Children.Add(headerSummary);
            var body = new StackPanel { Margin = new Thickness(2, 9, 0, 0) };
            content = body;
            cb.Checked += (s, e) => { body.Visibility = Visibility.Visible; onToggle?.Invoke(true); UpdateSummary(); };
            cb.Unchecked += (s, e) => { body.Visibility = Visibility.Collapsed; onToggle?.Invoke(false); UpdateSummary(); };
            sp.Children.Add(headRow);
            var hintText = Ui.Text(hint, 10.5, Ui.BrFaint, wrap: true);
            hintText.Margin = new Thickness(22, 2, 0, 0);
            sp.Children.Add(hintText);
            sp.Children.Add(body);
            card.Child = sp;
            cats.Children.Add(card);
            return card;
        }

        // 复选风格的互斥选项组（整齐的等宽网格；取消选中时回到第一项）
        UniformGrid ExclusiveGroup((string Value, string Label)[] options, string initial, Action<string> onPick, int columns = 4)
        {
            var grid = new UniformGrid { Columns = columns, Margin = new Thickness(0, 0, 0, 2) };
            var boxes = new Dictionary<string, CheckBox>();
            var current = initial;
            var sync = false;
            foreach (var (val, label) in options)
            {
                var v = val;
                var cb = new CheckBox
                {
                    Content = label, IsChecked = current == v, Margin = new Thickness(0, 0, 12, 8),
                    FontSize = 12.5 * Ui.FontScale, Foreground = Ui.BrText, VerticalContentAlignment = VerticalAlignment.Center,
                };
                cb.Checked += (s, e) =>
                {
                    if (sync) return;
                    sync = true;
                    current = v;
                    foreach (var kv in boxes) if (kv.Key != v && kv.Value.IsChecked == true) kv.Value.IsChecked = false;
                    sync = false;
                    onPick?.Invoke(v);
                    UpdateSummary();
                };
                cb.Unchecked += (s, e) =>
                {
                    if (sync || current != v) return;
                    var fallback = options[0].Value;
                    sync = true;
                    current = fallback;
                    if (boxes.TryGetValue(fallback, out var fb)) fb.IsChecked = true;
                    sync = false;
                    onPick?.Invoke(fallback);
                    UpdateSummary();
                };
                boxes[v] = cb;
                grid.Children.Add(cb);
            }
            return grid;
        }

        // 1. 粒子内容（整齐的表格式列表，可叠加多种内置粒子和自定义图片粒子）
        AddCategory("✨", "粒子内容", "勾选要添加的粒子（可叠加多种）；也可以自己绘制或导入单个粒子图片", b => parOn = b, out var parBody, out sumPar);
        var rowsPanel = new StackPanel();
        var thumbImages = new Dictionary<ParticleRow, Image>();

        Grid RowGrid()
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(196) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(76) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            return g;
        }

        Border BuildParticleRow(ParticleRow row, string label, string glyph, bool custom)
        {
            var g = RowGrid();
            g.Margin = new Thickness(0, 3, 0, 3);
            var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            row.Box = new CheckBox
            {
                Content = (string.IsNullOrEmpty(glyph) ? "" : glyph + " ") + label, IsChecked = row.Checked,
                FontSize = 12.5 * Ui.FontScale, Foreground = Ui.BrText, VerticalAlignment = VerticalAlignment.Center,
            };
            row.Box.Checked += (s, e) => { row.Checked = true; UpdateSummary(); };
            row.Box.Unchecked += (s, e) => { row.Checked = false; UpdateSummary(); };
            left.Children.Add(row.Box);
            if (custom)
            {
                var img = new Image { Width = 26, Height = 26, Stretch = Stretch.Uniform, Source = ParticleDrawDialog.BitmapFromDataUrl(row.Image) };
                thumbImages[row] = img;
                left.Children.Add(new Border
                {
                    Width = 30, Height = 30, CornerRadius = new CornerRadius(7), Background = Brushes.White, BorderBrush = Ui.BrBorder,
                    BorderThickness = new Thickness(1), Margin = new Thickness(10, 0, 0, 0), Child = img,
                });
            }
            g.Children.Add(left);

            row.CountBox = Ui.Input(row.Count.ToString(), null);
            row.CountBox.Width = 48;
            row.CountBox.Margin = new Thickness(0, 0, 8, 0);
            row.CountBox.HorizontalContentAlignment = HorizontalAlignment.Center;
            row.CountBox.ToolTip = "粒子数量（1–120）";
            row.CountBox.TextChanged += (s, e) =>
            {
                if (int.TryParse((row.CountBox.Text ?? "").Trim(), out var n))
                {
                    row.Count = Math.Clamp(n, 1, 120);
                    UpdateSummary();
                }
            };
            Grid.SetColumn(row.CountBox, 1);
            g.Children.Add(row.CountBox);

            var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (!custom)
            {
                row.Swatch = new Border
                {
                    Width = 26, Height = 26, CornerRadius = new CornerRadius(7), BorderBrush = Ui.BrBorderStrong, BorderThickness = new Thickness(1),
                    Background = string.IsNullOrWhiteSpace(row.Color) ? Ui.BrSoftBg : Ui.HexBrush(row.Color, Ui.BrSoftBg),
                    Cursor = System.Windows.Input.Cursors.Hand, ToolTip = "点击选择粒子颜色",
                };
                row.Swatch.MouseLeftButtonDown += (s, e) =>
                {
                    var picked = Dlg.PickColor(Window.GetWindow(g) ?? dlg, string.IsNullOrWhiteSpace(row.Color) ? "#4fb8dc" : row.Color, "选择粒子颜色");
                    if (picked != null)
                    {
                        row.Color = picked;
                        row.Swatch.Background = Ui.HexBrush(picked, Ui.BrSoftBg);
                    }
                };
                right.Children.Add(row.Swatch);
                var reset = Ui.Btn("默认色", false, () =>
                {
                    row.Color = "";
                    if (row.Swatch != null) row.Swatch.Background = Ui.BrSoftBg;
                }, small: true);
                reset.Margin = new Thickness(6, 0, 0, 0);
                right.Children.Add(reset);
            }
            else
            {
                var edit = Ui.Btn("✏ 改图", false, () =>
                {
                    var url = ParticleDrawDialog.Show(Window.GetWindow(g) ?? dlg, row.Image);
                    if (url == null) return;
                    row.Image = url;
                    if (thumbImages.TryGetValue(row, out var img) && img != null) img.Source = ParticleDrawDialog.BitmapFromDataUrl(url);
                }, small: true);
                right.Children.Add(edit);
                var del = Ui.Btn("删除", false, () =>
                {
                    customRows.Remove(row);
                    rowsPanel.Children.Remove(g);
                    UpdateSummary();
                }, small: true);
                del.Margin = new Thickness(6, 0, 0, 0);
                del.ToolTip = "删除这个自定义粒子";
                right.Children.Add(del);
            }
            Grid.SetColumn(right, 2);
            g.Children.Add(right);

            return new Border
            {
                Child = g, BorderBrush = Ui.BrBorder, BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(0, 2, 0, 3), Margin = new Thickness(0, 0, 0, 1),
            };
        }

        var tableStack = new StackPanel();
        var headerGrid = RowGrid();
        headerGrid.Margin = new Thickness(0, 0, 0, 5);
        headerGrid.Children.Add(Ui.Text("粒子类型", 10.5, Ui.BrMuted, bold: true));
        var h1 = Ui.Text("数量", 10.5, Ui.BrMuted, bold: true);
        Grid.SetColumn(h1, 1);
        headerGrid.Children.Add(h1);
        var h2 = Ui.Text("颜色 / 操作", 10.5, Ui.BrMuted, bold: true);
        Grid.SetColumn(h2, 2);
        headerGrid.Children.Add(h2);
        tableStack.Children.Add(new Border
        {
            Child = headerGrid, BorderBrush = Ui.BrBorder, BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(0, 0, 0, 4), Margin = new Thickness(0, 0, 0, 2),
        });
        tableStack.Children.Add(rowsPanel);

        foreach (var p in BuiltinParticles)
            rowsPanel.Children.Add(BuildParticleRow(builtinRows[p.Shape], p.Label, p.Glyph, false));

        void AddCustomRow(ParticleRow row, bool append = true)
        {
            if (append) customRows.Add(row);
            rowsPanel.Children.Add(BuildParticleRow(row, "自定义图片粒子", "", true));
            UpdateSummary();
        }
        foreach (var row in customRows.ToList()) AddCustomRow(row, false);

        parBody.Children.Add(new Border
        {
            Background = Ui.BrPanelSoft, BorderBrush = Ui.BrBorder, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 10, 10, 6), Child = tableStack,
        });

        var addRow = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        var drawBtn = Ui.Btn("🎨 绘制粒子图片", false, () =>
        {
            var url = ParticleDrawDialog.Show(dlg, null);
            if (url == null) return;
            AddCustomRow(new ParticleRow { Shape = "image", Image = url, Checked = true, Count = 24 });
        }, small: true);
        drawBtn.Margin = new Thickness(0, 0, 8, 6);
        addRow.Children.Add(drawBtn);
        var importBtn = Ui.Btn("📁 导入粒子图片", false, () =>
        {
            var ofd = new OpenFileDialog { Title = "选择一张粒子图片", Filter = "图片文件|*.png;*.jpg;*.jpeg;*.gif;*.webp;*.bmp;*.ico|所有文件|*.*" };
            if (ofd.ShowDialog(dlg) != true) return;
            try
            {
                var url = ParticleDrawDialog.ImportAsDataUrl(ofd.FileName);
                if (url == null) return;
                AddCustomRow(new ParticleRow { Shape = "image", Image = url, Checked = true, Count = 24 });
            }
            catch (Exception ex)
            {
                Dlg.Warn(dlg, "导入粒子图片失败：" + ex.Message);
            }
        }, small: true);
        importBtn.Margin = new Thickness(0, 0, 0, 6);
        addRow.Children.Add(importBtn);
        parBody.Children.Add(addRow);
        var addHint = Ui.Text("自定义粒子以 64×64 以内的小图（data URL）随预设一起保存，导出网站时无需额外图片文件。", 10.5, Ui.BrFaint, wrap: true);
        parBody.Children.Add(addHint);

        // 2. 运动方式
        AddCategory("💫", "运动方式", "选择粒子的运动轨迹与幅度", b => motOn = b, out var motBody, out sumMot);
        motBody.Children.Add(ExclusiveGroup(MotionOptions, moveValue, v => moveValue = v));
        motBody.Children.Add(Ui.Field("运动幅度", Ui.SliderRow(10, 400, distance, "px", v => { distance = v; UpdateSummary(); })));

        // 3. 效果强度
        AddCategory("🔥", "效果强度", "影响粒子数量、大小与运动幅度（1–10 级）", b => intOn = b, out var intBody, out sumInt);
        intBody.Children.Add(Ui.SliderRow(1, 10, intensity, " 级", v => { intensity = v; UpdateSummary(); }));

        // 4. 播放速度
        AddCategory("⚡", "播放速度", "调整粒子播放快慢（0.2–4 倍）", b => spdOn = b, out var spdBody, out sumSpd);
        var spdGrid = new Grid { Margin = new Thickness(0, 2, 0, 0) };
        spdGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        spdGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var spdSlider = new Slider { Minimum = 0.2, Maximum = 4, Value = speed, IsSnapToTickEnabled = true, TickFrequency = 0.1, VerticalAlignment = VerticalAlignment.Center };
        var spdText = Ui.Text($"x{speed:0.0} 倍", 12, Ui.BrMuted, bold: true);
        spdText.Margin = new Thickness(8, 0, 0, 0);
        spdText.MinWidth = 58;
        spdSlider.ValueChanged += (s, e) =>
        {
            speed = Math.Clamp(Math.Round(spdSlider.Value, 2), 0.2, 4);
            spdText.Text = $"x{speed:0.0} 倍";
            UpdateSummary();
        };
        Grid.SetColumn(spdSlider, 0);
        spdGrid.Children.Add(spdSlider);
        Grid.SetColumn(spdText, 1);
        spdGrid.Children.Add(spdText);
        spdBody.Children.Add(spdGrid);

        // 5. 效果位置（只在组件交互中触发时生效；页面特效是整页全屏背景，从页面特效打开时不显示这一项）
        TextBox selectorBox = null;
        if (!pageEffectMode)
        {
            AddCategory("📍", "效果位置", "添加到页面默认整页全屏生效（自动铺满页面，忽略此处位置）；此处位置只在组件交互中触发时生效", b => posOn = b, out var posBody, out sumPos);
            var selectorRow = new StackPanel { Margin = new Thickness(0, 2, 0, 0), Visibility = posValue == "selector" ? Visibility.Visible : Visibility.Collapsed };
            selectorBox = Ui.Input(selectorValue, t => { selectorValue = t ?? ""; UpdateSummary(); });
            selectorRow.Children.Add(Ui.Field("CSS 选择器（例如 .card 或 #about）", selectorBox));
            posBody.Children.Add(ExclusiveGroup(PositionOptions, posValue, v =>
            {
                posValue = v;
                selectorRow.Visibility = v == "selector" ? Visibility.Visible : Visibility.Collapsed;
                UpdateSummary();
            }));
            posBody.Children.Add(selectorRow);
        }

        // 底部：说明 + 操作按钮
        var footer = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(Ui.Btn("取消", false, () => dlg.Close()));
        var save = Ui.Btn(existing == null ? "💾 保存为预设" : "💾 保存修改", true, () => { });
        save.Margin = new Thickness(8, 0, 0, 0);
        save.Click += (s, e) =>
        {
            var name = (nameBox.Text ?? "").Trim();
            if (name.Length == 0)
            {
                Dlg.Info(dlg, "请先给特效预设起个名字，方便在其他地方调用。", "还差一个名字");
                nameBox.Focus();
                return;
            }
            var particles = new JsonArray();
            if (parOn)
            {
                foreach (var p in BuiltinParticles)
                {
                    var row = builtinRows[p.Shape];
                    if (!row.Checked) continue;
                    particles.Add(new JsonObject
                    {
                        ["shape"] = row.Shape,
                        ["count"] = Math.Clamp(row.Count, 1, 120),
                        ["color"] = (row.Color ?? "").Trim(),
                    });
                }
                foreach (var row in customRows)
                {
                    if (!row.Checked || string.IsNullOrEmpty(row.Image)) continue;
                    particles.Add(new JsonObject
                    {
                        ["shape"] = "image",
                        ["image"] = row.Image,
                        ["count"] = Math.Clamp(row.Count, 1, 120),
                        ["color"] = "",
                    });
                }
                if (particles.Count == 0)
                {
                    Dlg.Info(dlg, "请至少勾选一种粒子，或取消勾选「粒子内容」使用默认的星星粒子。", "还没有勾选粒子");
                    return;
                }
            }
            if (particles.Count == 0)
                particles.Add(new JsonObject { ["shape"] = "star", ["count"] = 24, ["color"] = "" });
            var config = new JsonObject
            {
                ["position"] = posOn ? posValue : "self",
                ["selector"] = posOn && posValue == "selector"
                    ? (selectorBox != null ? (selectorBox.Text ?? "").Trim() : selectorValue.Trim())
                    : "",
                ["motion"] = new JsonObject
                {
                    ["move"] = motOn ? moveValue : "up",
                    ["distance"] = motOn ? Math.Clamp(distance, 10, 400) : 60,
                },
                ["intensity"] = intOn ? Math.Clamp(intensity, 1, 10) : 5,
                ["speed"] = Math.Round(spdOn ? Math.Clamp(speed, 0.2, 4) : 1.0, 2),
                ["particles"] = particles,
            };
            var blocks = existing?.Blocks?.DeepClone() as JsonArray ?? new JsonArray();
            result = FxPresetStore.Save(existing?.Id, name, blocks, config);
            dlg.DialogResult = true;
        };
        buttons.Children.Add(save);
        DockPanel.SetDock(buttons, Dock.Right);
        footer.Children.Add(buttons);
        var hint = Ui.Text("保存后显示在左侧「效果库」；添加到页面默认以整页背景粒子生效，悬停虚线框显示名称，双击虚线框内即可修改。", 10.5, Ui.BrMuted, wrap: true);
        hint.VerticalAlignment = VerticalAlignment.Center;
        hint.Margin = new Thickness(0, 0, 12, 0);
        footer.Children.Add(hint);
        Grid.SetRow(footer, 3);
        root.Children.Add(footer);

        UpdateSummary();
        dlg.Body = root;
        dlg.Loaded += (s, e) => { try { nameBox.Focus(); nameBox.SelectAll(); } catch { } };
        dlg.ShowDialog();
        return result;
    }
}
