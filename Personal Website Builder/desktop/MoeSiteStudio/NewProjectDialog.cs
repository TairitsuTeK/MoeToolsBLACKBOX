using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace MoeSiteStudio;

/// <summary>
/// 大幅简化后的「选择模板 / 新建项目」窗口：只保留模板缩略图（一行）+ 项目名称（默认保存到「文档\MoeSiteProjects」）。
/// 软件启动时自动弹出；关闭窗口后编辑页保持灰色禁用状态，可通过「文件 → 新建项目」再次打开。
/// </summary>
public class NewProjectDialog : ModernWindow
{
    private readonly JsonArray _templates;
    private string _templateId = "";
    private readonly TextBox _nameBox;
    private readonly TextBlock _error;
    private readonly TextBlock _folderText;
    private readonly List<(Border box, string id)> _optionBoxes = new();
    private string _parentDir;

    public string ResultDir { get; private set; }
    public JsonObject ResultProject { get; private set; }

    /// <summary>用户确认创建（或选择打开已有项目）后为 true；取消 / 关闭窗口时为 false。</summary>
    public bool Accepted { get; private set; }

    /// <summary>用户在简化窗口里选择「打开已有项目…」：由主窗口接着弹出文件夹选择框。</summary>
    public bool RequestOpenExisting { get; private set; }

    public NewProjectDialog(MainWindow win, string templateId)
        : base(win, L.T("新建项目"), 690, 470)
    {
        _parentDir = MainWindow.DefaultProjectsRoot;
        JsonArray templates = null;
        try { templates = Core.Call("templates.list", null) as JsonArray; } catch { }
        _templates = templates ?? new JsonArray();
        foreach (var tn in _templates)
            if (tn is JsonObject to) { _templateId = J.S(to, "id"); break; }
        if (!string.IsNullOrEmpty(templateId))
            foreach (var tn in _templates)
                if (tn is JsonObject to && J.S(to, "id") == templateId) { _templateId = templateId; break; }

        var root = new DockPanel { Margin = new Thickness(20, 2, 20, 12), LastChildFill = true };

        var head = Ui.Text("选一个模板，起个名字，马上开始搭建 ✨", 12.5, Ui.BrMuted, wrap: true);
        head.Margin = new Thickness(2, 0, 0, 8);
        DockPanel.SetDock(head, Dock.Top);
        root.Children.Add(head);

        // 底部：左侧「打开已有项目…」，右侧「取消 / 开始创建」
        var footer = new Grid { Margin = new Thickness(0, 8, 0, 0) };
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var openExisting = Ui.Btn("📂 打开已有项目…", false, () => { RequestOpenExisting = true; Accepted = true; Close(); }, small: true);
        openExisting.HorizontalAlignment = HorizontalAlignment.Left;
        openExisting.ToolTip = L.T("打开一个已有的项目文件夹（里面要有 project.json）");
        footer.Children.Add(openExisting);
        var btns = new StackPanel { Orientation = Orientation.Horizontal };
        btns.Children.Add(Ui.Btn("取消", false, () => Close()));
        var create = Ui.Btn("✦ 开始创建", true, Create);
        create.Margin = new Thickness(10, 0, 0, 0);
        btns.Children.Add(create);
        Grid.SetColumn(btns, 1);
        footer.Children.Add(btns);
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);

        var body = new StackPanel();
        body.Children.Add(Ui.Field("选择起始模板", BuildOptions()));
        _nameBox = Ui.Input(SuggestDefaultName());
        _nameBox.KeyDown += (s, e) => { if (e.Key == Key.Enter) Create(); };
        body.Children.Add(Ui.Field("项目名称", _nameBox));

        var locRow = new Grid();
        locRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        locRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _folderText = Ui.Text("", 11.5, Ui.BrMuted);
        _folderText.TextTrimming = TextTrimming.CharacterEllipsis;
        _folderText.VerticalAlignment = VerticalAlignment.Center;
        locRow.Children.Add(_folderText);
        var change = Ui.Btn("更改…", false, ChangeFolder, small: true);
        change.Margin = new Thickness(8, 0, 0, 0);
        Grid.SetColumn(change, 1);
        locRow.Children.Add(change);
        body.Children.Add(Ui.Field("保存位置", locRow, "会在该位置下新建一个以项目名命名的文件夹"));

        _error = Ui.Text("", 12, Ui.BrDanger, wrap: true);
        _error.Margin = new Thickness(2, 0, 0, 0);
        body.Children.Add(_error);

        root.Children.Add(new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = body,
        });

        PaintFolder();
        Body = root;
        Loaded += (s, e) => { _nameBox.Focus(); _nameBox.SelectAll(); };
    }

    private UIElement BuildOptions()
    {
        var grid = new UniformGrid { Columns = Math.Max(1, _templates.Count) };
        foreach (var tn in _templates)
        {
            if (tn is not JsonObject t) continue;
            var id = J.S(t, "id");
            var thumb = LandingView.BuildTemplateThumb(t);
            var thumbBox = new Border
            {
                Height = 78, CornerRadius = new CornerRadius(10), ClipToBounds = true,
                Child = new Viewbox { Stretch = Stretch.Uniform, Child = thumb },
            };
            var name = Ui.Text($"{J.S(t, "emoji")} {J.S(t, "name")}", 12.5, Ui.BrText, bold: true);
            name.HorizontalAlignment = HorizontalAlignment.Center;
            name.TextTrimming = TextTrimming.CharacterEllipsis;
            name.Margin = new Thickness(2, 6, 2, 0);
            var stack = new StackPanel();
            stack.Children.Add(thumbBox);
            stack.Children.Add(name);
            var box = new Border
            {
                BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(14), Padding = new Thickness(6), Margin = new Thickness(4, 2, 4, 2),
                Background = Ui.BrPanel, BorderBrush = Ui.BrBorder, Cursor = Cursors.Hand, Child = stack,
                ToolTip = J.S(t, "tagline"),
            };
            box.MouseLeftButtonUp += (s, e) => { _templateId = id; PaintOptions(); };
            _optionBoxes.Add((box, id));
            grid.Children.Add(box);
        }
        PaintOptions();
        return grid;
    }

    private void PaintOptions()
    {
        foreach (var (box, id) in _optionBoxes)
        {
            var on = id == _templateId;
            box.BorderBrush = on ? Ui.BrPrimary : Ui.BrBorder;
            box.Background = on ? Ui.BrPrimarySoft : Ui.BrPanel;
        }
    }

    private void PaintFolder() => _folderText.Text = "📁 " + _parentDir;

    private static string SuggestDefaultName()
    {
        var root = MainWindow.DefaultProjectsRoot;
        for (int i = 1; i < 1000; i++)
        {
            var name = i == 1 ? "我的小站" : "我的小站" + i;
            try { if (!Directory.Exists(Path.Combine(root, name))) return name; } catch { return name; }
        }
        return "我的小站";
    }

    private void ChangeFolder()
    {
        var start = Directory.Exists(_parentDir) ? _parentDir : MainWindow.DefaultProjectsRoot;
        var dlg = new OpenFolderDialog { Title = L.T("选择保存位置"), InitialDirectory = Directory.Exists(start) ? start : null };
        if (dlg.ShowDialog(this) == true) { _parentDir = dlg.FolderName; PaintFolder(); }
    }

    private void Create()
    {
        var name = _nameBox.Text.Trim();
        if (string.IsNullOrEmpty(name)) { _error.Text = L.T("请先填写项目名称"); _nameBox.Focus(); return; }
        if (string.IsNullOrEmpty(_templateId)) { _error.Text = L.T("请先选择一个模板"); return; }
        try
        {
            var data = Core.Call("project.create", new { parentDir = _parentDir, name, templateId = _templateId });
            ResultDir = J.S(data, "dir");
            ResultProject = J.Obj(data, "project");
            Accepted = true;
            Close();
        }
        catch (Exception ex)
        {
            _error.Text = L.T("创建失败：") + ex.Message;
            try { _nameBox.Focus(); _nameBox.SelectAll(); } catch { }
        }
    }
}
