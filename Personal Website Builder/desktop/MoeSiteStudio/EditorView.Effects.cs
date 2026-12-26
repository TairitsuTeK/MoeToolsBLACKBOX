using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MoeSiteStudio;

public partial class EditorView
{
    /// <summary>效果库里的「＋ 创建自定义特效」入口磁贴。</summary>
    private Button BuildCreateEffectTile()
    {
        var row = new Grid { VerticalAlignment = VerticalAlignment.Center };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.Children.Add(new Border
        {
            Width = 26, Height = 26, CornerRadius = new CornerRadius(8), Background = Ui.BrGrad,
            Child = new TextBlock
            {
                Text = "＋", FontSize = 14, FontWeight = FontWeights.Bold, Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            },
        });
        var lab = Ui.Text("创建特效", 12, Ui.BrPrimaryStrong, bold: true);
        lab.Margin = new Thickness(6, 0, 0, 0);
        lab.TextTrimming = TextTrimming.CharacterEllipsis;
        Grid.SetColumn(lab, 1);
        row.Children.Add(lab);
        var tile = Ui.TileButton(row, () => OpenEffectStudio(null));
        tile.Width = 122;
        tile.Margin = new Thickness(2, 0, 2, 5);
        tile.BorderBrush = Ui.BrPrimary;
        tile.Background = Ui.BrPrimarySoft;
        System.Windows.Automation.AutomationProperties.SetName(tile, L.T("创建自定义特效"));
        tile.ToolTip = L.IsEn
            ? "Create custom effect: build position / motion / intensity / speed / particles with blocks, save as a preset"
            : "创建自定义特效：用萌站积木设置位置 / 运动 / 强度 / 速度 / 粒子，保存为预设后可在效果库和组件交互的特效积木里调用";
        return tile;
    }

    /// <summary>效果库里已保存的自定义特效预设磁贴：单击 / 拖拽添加为自定义特效区块，右键可编辑或删除。</summary>
    private Button BuildCustomPresetTile(FxPreset preset)
    {
        var tile = BuildLibraryTile("effectcustom:" + preset.Id, preset.Name, "自定义特效预设", "✧", "#7a5af5", "#ece6ff", true);
        tile.ToolTip = L.IsEn
            ? $"Custom effect preset · {preset.Name}\nClick to add as whole-page background particles (default), drag to the structure list / page; right-click to edit / delete"
            : $"自定义特效预设 · {preset.Name}\n单击添加（默认作为整个页面的背景粒子），或拖到结构列表 / 页面；右键可编辑 / 删除预设";
        var menu = new ContextMenu();
        var edit = new MenuItem { Header = L.T("✎ 编辑预设") };
        edit.Click += (s, e) => OpenEffectStudio(preset);
        menu.Items.Add(edit);
        var del = new MenuItem { Header = L.T("🗑 删除预设") };
        del.Click += (s, e) =>
        {
            if (!Dlg.Confirm(_win, "删除自定义特效", $"确定删除特效预设「{preset.Name}」吗？\n已经放在页面或组件交互里的特效仍然保留并正常工作。")) return;
            FxPresetStore.Delete(preset.Id);
            RefreshLibrary();
            RefreshDetailKeepTabIfOpen();
            _win.Toast($"已删除特效预设「{preset.Name}」");
        };
        menu.Items.Add(del);
        tile.ContextMenu = menu;
        return tile;
    }

    private void OpenEffectStudio(FxPreset existing)
    {
        var saved = EffectStudioDialog.Show(_win, existing);
        if (saved == null) return;
        var applied = ApplyPresetToPageBlocks(saved);
        if (applied > 0)
        {
            MarkDirty();
            RefreshBlockList();
            _previewTimer.Stop();
            _previewTimer.Start();
        }
        RefreshLibrary();
        // 已打开的「可视化交互」标签页重建，让新预设立刻出现在「特效」积木分类里
        RefreshDetailKeepTabIfOpen();
        _win.Toast(existing == null
            ? $"已保存自定义特效预设「{saved.Name}」" + (applied > 0 ? $"（已同步更新 {applied} 个页面特效）" : "")
            : $"已更新自定义特效预设「{saved.Name}」" + (applied > 0 ? $"（已同步更新 {applied} 个页面特效）" : ""));
    }

    /// <summary>把预设的最新名称与配置同步到项目中所有引用它的自定义特效区块。</summary>
    private int ApplyPresetToPageBlocks(FxPreset preset)
    {
        if (preset == null || Pages == null) return 0;
        var count = 0;
        var cfg = FxPresetStore.CompactConfig(preset.Config);
        foreach (var pn in Pages)
        {
            if (pn is not JsonObject page || page["blocks"] is not JsonArray blocks) continue;
            foreach (var bn in blocks)
            {
                if (bn is not JsonObject b || J.S(b, "type") != "effect") continue;
                var bp = PropsOf(b);
                if (J.S(bp, "effect") != "custom") continue;
                if (J.S(bp, "fxPresetId") == preset.Id)
                {
                    bp["fxName"] = preset.Name;
                    bp["fxConfig"] = cfg;
                    bp.Remove("rawInnerHtml");
                    count++;
                }
            }
        }
        return count;
    }

    private static JsonObject TryParseJsonObject(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        try { return JsonNode.Parse(text) as JsonObject; }
        catch { return null; }
    }

    /// <summary>把字体特效（打字机 / 流光渐变）应用到文字组件上；再次拖入同一效果可移除。</summary>
    private void ApplyTextEffect(string blockId, string effectId)
    {
        if (!IsTextEffect(effectId)) return;
        var block = BlockById(blockId);
        if (block == null || J.S(block, "type") == "effect" || !SupportsTextEffect(block))
        {
            _win.Toast($"请把「{TextEffectLabel(effectId)}」拖到页面里的标题 / 段落 / 引用 / 按钮等文字组件上使用");
            return;
        }
        var props = PropsOf(block);
        var label = TextEffectLabel(effectId);
        if (J.S(props, "textEffect") == effectId)
        {
            props.Remove("textEffect");
            props.Remove("rawInnerHtml");
            MarkDirty();
            RefreshBlockList();
            if (_rightMode == "block") RefreshBasicPanel();
            RefreshDetailKeepTabIfOpen();
            _previewTimer.Stop();
            _previewTimer.Start();
            _win.Toast($"已移除文字组件上的「{label}」特效");
            return;
        }
        props["textEffect"] = effectId;
        props.Remove("rawInnerHtml");
        MarkDirty();
        RefreshBlockList();
        if (_rightMode == "block") RefreshBasicPanel();
        RefreshDetailKeepTabIfOpen();
        _previewTimer.Stop();
        _previewTimer.Start();
        _win.Toast($"已为文字组件应用「{label}」（再次拖入同一组件可移除）");
    }

    /// <summary>
    /// 双击修改页面特效：自定义特效打开复选框特效工作台；文字类特效修改文字；
    /// 其它内置特效（花瓣 / 星光 / 鼠标光晕）已按默认配置生效，无需设置。
    /// 页面特效不使用组件的选中 / 详细设置逻辑。
    /// </summary>
    private void OpenEffectEdit(string id)
    {
        if (string.IsNullOrEmpty(id)) return;
        var block = BlockById(id);
        if (block == null || J.S(block, "type") != "effect") return;
        var p = PropsOf(block);
        var kind = J.S(p, "effect", "typewriter");
        if (kind == "custom")
        {
            var preset = FxPresetStore.Find(J.S(p, "fxPresetId"));
            var target = preset;
            if (target == null)
            {
                // 预设已被删除：用当前区块配置临时创建一个可编辑的预设（保存后会生成新的预设并绑定到该特效）
                target = new FxPreset
                {
                    Id = "",
                    Name = J.S(p, "fxName", "我的自定义特效"),
                    Blocks = new JsonArray(),
                    Config = TryParseJsonObject(J.S(p, "fxConfig")) ?? new JsonObject(),
                };
            }
            var saved = EffectStudioDialog.Show(_win, target,
                "当前特效已添加到页面并整页全屏生效：✨ 粒子、💫 运动、🔥 强度、⚡ 速度会直接作用于整页背景粒子（📍 效果位置只在组件交互中触发时生效，需要调整时可在效果库右键该预设选择「编辑预设」）。");
            if (saved == null) return;
            ApplyPresetToPageBlocks(saved);
            p["effect"] = "custom";
            p["fxPresetId"] = saved.Id;
            p["fxName"] = saved.Name;
            p["fxConfig"] = FxPresetStore.CompactConfig(saved.Config);
            if (p["fxBg"] == null) p["fxBg"] = true;
            p.Remove("rawInnerHtml");
            MarkDirty();
            RefreshLibrary();
            RefreshBlockList();
            RefreshBasicPanelSafe();
            _previewTimer.Stop();
            _previewTimer.Start();
            _win.Toast($"已更新页面特效「{saved.Name}」");
            return;
        }
        var meta = EffectOf(kind);
        var label = meta?.Label ?? "页面特效";
        if (kind == "typewriter" || kind == "gradienttext")
        {
            var text = EffectEditDialog.ShowText(_win, label, "修改这个特效显示的文字，保存后立即生效。", J.S(p, "text"));
            if (text == null) return;
            p["text"] = text;
            MarkDirty();
            RefreshBlockList();
            _previewTimer.Stop();
            _previewTimer.Start();
            _win.Toast($"已更新页面特效「{label}」");
            return;
        }
        if (IsBuiltinParticleEffect(kind))
        {
            var isStars = kind == "stars";
            var defaultCount = isStars ? 26 : 14;
            var count = J.I(p, "fxCount", defaultCount);
            if (count < 1 || count > 120) count = defaultCount;
            var speed = 1.0;
            if (double.TryParse(J.S(p, "fxSpeed", "1"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var parsed) && parsed > 0)
                speed = Math.Clamp(parsed, 0.2, 4);
            var res = EffectEditDialog.ShowParticle(_win, label, count, speed, J.S(p, "fxColor"), J.B(p, "fxBg", true), defaultCount, isStars);
            if (res == null) return;
            p["fxBg"] = res.Fullscreen;
            p["fxCount"] = res.Count;
            p["fxSpeed"] = res.Speed;
            if (string.IsNullOrEmpty(res.Color)) p.Remove("fxColor");
            else p["fxColor"] = res.Color;
            p.Remove("rawInnerHtml");
            MarkDirty();
            RefreshBlockList();
            _previewTimer.Stop();
            _previewTimer.Start();
            _win.Toast($"已更新页面特效「{label}」");
            return;
        }
        if (kind == "cursor-glow")
        {
            var size = J.I(p, "fxSize", 32);
            if (size < 12 || size > 200) size = 32;
            var res = EffectEditDialog.ShowCursorGlow(_win, label, size, J.S(p, "fxColor"));
            if (res == null) return;
            p["fxSize"] = res.Size;
            if (string.IsNullOrEmpty(res.Color)) p.Remove("fxColor");
            else p["fxColor"] = res.Color;
            p.Remove("rawInnerHtml");
            MarkDirty();
            RefreshBlockList();
            _previewTimer.Stop();
            _previewTimer.Start();
            _win.Toast($"已更新页面特效「{label}」");
            return;
        }
        Dlg.Info(_win, $"「{label}」已按默认配置生效，无需额外设置。\n可以在左侧「页面效果」中调整顺序或删除它。", "修改页面特效 · " + label);
    }

    /// <summary>效果库模式下的「页面效果」列表行：不走组件选中逻辑，双击直接修改，按钮排序或删除（右键无任何反应）。</summary>
    private Border BuildEffectRow(JsonObject block, int index, int count, int globalIndex)
    {
        var id = J.S(block, "id");
        var p = PropsOf(block);
        var kind = J.S(p, "effect", "typewriter");
        string glyph, tone, toneBg, title, summary;
        if (kind == "custom")
        {
            glyph = "✧";
            tone = "#7a5af5";
            toneBg = "#ece6ff";
            title = "自定义 · " + J.S(p, "fxName", "未命名预设");
            summary = (J.B(p, "fxBg", true) ? "整页背景粒子" : "页面粒子特效") + " · 双击修改";
        }
        else
        {
            var meta = EffectOf(kind);
            glyph = meta?.Glyph ?? "✨";
            tone = meta?.Tone ?? "#7a5af5";
            toneBg = meta?.ToneBg ?? "#ece6ff";
            title = meta?.Label ?? "页面特效";
            if (IsBuiltinParticleEffect(kind))
            {
                var def = kind == "stars" ? 26 : 14;
                var cnt = J.I(p, "fxCount", def);
                if (cnt < 1 || cnt > 120) cnt = def;
                var sp = 1.0;
                if (double.TryParse(J.S(p, "fxSpeed", "1"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var parsed) && parsed > 0)
                    sp = Math.Clamp(parsed, 0.2, 4);
                summary = (J.B(p, "fxBg", true) ? "整页全屏" : "区块内") + $" · {cnt} 个 · x{sp:0.0} · 双击修改";
            }
            else if (kind == "cursor-glow")
            {
                var sz = J.I(p, "fxSize", 32);
                if (sz < 12 || sz > 200) sz = 32;
                summary = $"跟随鼠标 · {sz}px · 双击修改";
            }
            else
            {
                summary = (meta?.Hint ?? "页面特效") + " · 双击修改";
            }
        }
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var num = Ui.Text((index + 1).ToString(), 11, Ui.BrFaint, bold: true);
        num.HorizontalAlignment = HorizontalAlignment.Center;
        grid.Children.Add(num);

        var glyphBox = new Border
        {
            Width = 26, Height = 26, CornerRadius = new CornerRadius(8), Background = Ui.HexBrush(toneBg, Ui.BrSoftBg),
            Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = glyph, FontSize = glyph.Length > 2 ? 9.5 : 12.5, FontWeight = FontWeights.Bold,
                Foreground = Ui.HexBrush(tone, Ui.BrPrimaryStrong), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            },
        };
        Grid.SetColumn(glyphBox, 1);
        grid.Children.Add(glyphBox);

        var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        info.Children.Add(Ui.Text(title, 12.5, Ui.BrText, bold: true));
        var sum = Ui.Text(summary, 10.5, Ui.BrMuted);
        sum.TextTrimming = TextTrimming.CharacterEllipsis;
        info.Children.Add(sum);
        _rowSummaries[id] = sum;
        Grid.SetColumn(info, 2);
        grid.Children.Add(info);

        var acts = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        Button Mini(string text, string tip, Action act)
        {
            var b = Ui.Btn(text, false, act, small: true);
            b.Padding = new Thickness(6, 2, 6, 2);
            b.MinWidth = 24;
            b.ToolTip = L.T(tip);
            b.Margin = new Thickness(2, 0, 0, 0);
            return b;
        }
        if (index > 0) acts.Children.Add(Mini("↑", "上移", () => MoveBlockBy(id, -1)));
        if (index < count - 1) acts.Children.Add(Mini("↓", "下移", () => MoveBlockBy(id, 1)));
        acts.Children.Add(Mini("✕", "删除特效", () => DeleteBlock(id)));
        Grid.SetColumn(acts, 3);
        grid.Children.Add(acts);

        var row = new Border
        {
            Background = Ui.BrPanelSoft, BorderBrush = Ui.BrBorder, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(11),
            Padding = new Thickness(5), Margin = new Thickness(0, 0, 0, 5), Child = grid, Cursor = System.Windows.Input.Cursors.Hand, Tag = id,
            ToolTip = L.T("双击修改特效 · ↑↓ 排序 · ✕ 删除"),
        };
        row.MouseLeftButtonDown += (s, e) =>
        {
            if (e.ClickCount == 2) OpenEffectEdit(id);
            e.Handled = true;
        };
        row.MouseEnter += (s, e) => { row.BorderBrush = Ui.BrPrimary; row.Background = Ui.BrHover; };
        row.MouseLeave += (s, e) => { row.BorderBrush = Ui.BrBorder; row.Background = Ui.BrPanelSoft; };
        return row;
    }
}
