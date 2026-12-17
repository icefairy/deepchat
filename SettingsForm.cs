using System.Drawing;
using System.Windows.Forms;

namespace DeepChat;

/// <summary>设置窗口：增删改常用站点（显示名 + 网址）、设置数据目录。</summary>
internal sealed class SettingsForm : Form
{
    private readonly List<SiteConfig> _sites;
    private readonly ListBox _list = new();
    private readonly TextBox _txtName = new();
    private readonly TextBox _txtUrl = new();
    private readonly TextBox _txtDataDir = new();

    public List<SiteConfig> Sites => _sites;
    public string DataDir => _txtDataDir.Text.Trim();

    public SettingsForm(AppConfig config)
    {
        _sites = config.Sites.Select(s => new SiteConfig { Name = s.Name, Url = s.Url }).ToList();

        Text = "设置 - 常用站点";
        Icon = AppIcon.Load();
        ClientSize = new Size(600, 620);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;

        var lblHint = new Label
        {
            Text = "常用站点（点“＋”号时出现的菜单）：",
            Location = new Point(12, 12),
            AutoSize = true,
        };
        Controls.Add(lblHint);

        _list.Location = new Point(12, 38);
        _list.Size = new Size(310, 470);
        _list.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left;
        _list.IntegralHeight = false;
        _list.DrawMode = DrawMode.OwnerDrawFixed;
        _list.ItemHeight = 24;
        _list.DrawItem += List_DrawItem;
        _list.SelectedIndexChanged += (_, _) => LoadSelectedIntoEditors();
        Controls.Add(_list);

        var lblName = new Label { Text = "显示名称", Location = new Point(340, 38), AutoSize = true };
        Controls.Add(lblName);
        _txtName.Location = new Point(340, 58);
        _txtName.Size = new Size(248, 26);
        _txtName.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        Controls.Add(_txtName);

        var lblUrl = new Label { Text = "网址", Location = new Point(340, 94), AutoSize = true };
        Controls.Add(lblUrl);
        _txtUrl.Location = new Point(340, 114);
        _txtUrl.Size = new Size(248, 26);
        _txtUrl.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        Controls.Add(_txtUrl);

        var btnAdd = new Button { Text = "添加", Location = new Point(340, 156), Size = new Size(118, 32) };
        btnAdd.Click += (_, _) => AddSite();
        Controls.Add(btnAdd);

        var btnUpdate = new Button { Text = "更新选中", Location = new Point(470, 156), Size = new Size(118, 32), Anchor = AnchorStyles.Top | AnchorStyles.Right };
        btnUpdate.Click += (_, _) => UpdateSelected();
        Controls.Add(btnUpdate);

        var btnDelete = new Button { Text = "删除选中", Location = new Point(340, 196), Size = new Size(118, 32) };
        btnDelete.Click += (_, _) => DeleteSelected();
        Controls.Add(btnDelete);

        var btnUp = new Button { Text = "上移", Location = new Point(340, 236), Size = new Size(118, 32) };
        btnUp.Click += (_, _) => MoveSelected(-1);
        Controls.Add(btnUp);

        var btnDown = new Button { Text = "下移", Location = new Point(470, 236), Size = new Size(118, 32), Anchor = AnchorStyles.Top | AnchorStyles.Right };
        btnDown.Click += (_, _) => MoveSelected(+1);
        Controls.Add(btnDown);

        // ---------- 数据目录 ----------
        var lblDataDir = new Label
        {
            Text = @"数据目录（WebView2 缓存/登录态；留空 = %appdata%\deepchat\WebView2；修改后重启生效）",
            Location = new Point(12, 518),
            AutoSize = true,
            Anchor = AnchorStyles.Left | AnchorStyles.Bottom,
        };
        Controls.Add(lblDataDir);

        _txtDataDir.Location = new Point(12, 540);
        _txtDataDir.Size = new Size(404, 26);
        _txtDataDir.Text = config.DataDir;
        _txtDataDir.Anchor = AnchorStyles.Left | AnchorStyles.Bottom | AnchorStyles.Right;
        Controls.Add(_txtDataDir);

        var btnBrowse = new Button { Text = "浏览…", Location = new Point(424, 539), Size = new Size(76, 28), Anchor = AnchorStyles.Bottom | AnchorStyles.Right };
        btnBrowse.Click += (_, _) => BrowseDataDir();
        Controls.Add(btnBrowse);

        var btnDefault = new Button { Text = "默认", Location = new Point(508, 539), Size = new Size(80, 28), Anchor = AnchorStyles.Bottom | AnchorStyles.Right };
        btnDefault.Click += (_, _) => _txtDataDir.Text = "";
        Controls.Add(btnDefault);

        var btnOk = new Button { Text = "确定", Location = new Point(382, 574), Size = new Size(96, 32), Anchor = AnchorStyles.Bottom | AnchorStyles.Right };
        btnOk.DialogResult = DialogResult.OK;
        btnOk.Click += (_, _) => { if (!ValidateAll()) { DialogResult = DialogResult.None; } };
        Controls.Add(btnOk);
        AcceptButton = btnOk;

        var btnCancel = new Button { Text = "取消", Location = new Point(486, 574), Size = new Size(96, 32), Anchor = AnchorStyles.Bottom | AnchorStyles.Right };
        btnCancel.DialogResult = DialogResult.Cancel;
        Controls.Add(btnCancel);
        CancelButton = btnCancel;

        RefreshList(0);
    }

    private void BrowseDataDir()
    {
        using var dlg = new FolderBrowserDialog
        {
            Description = "选择数据目录（WebView2 缓存 / 登录态）",
            ShowNewFolderButton = true,
            UseDescriptionForTitle = true,
        };
        try
        {
            if (!string.IsNullOrWhiteSpace(_txtDataDir.Text) && Directory.Exists(_txtDataDir.Text.Trim()))
                dlg.InitialDirectory = _txtDataDir.Text.Trim();
            else if (Directory.Exists(AppConfig.Dir))
                dlg.InitialDirectory = AppConfig.Dir;
        }
        catch { /* ignore */ }

        if (dlg.ShowDialog(this) == DialogResult.OK)
            _txtDataDir.Text = dlg.SelectedPath;
    }

    private void List_DrawItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _sites.Count) return;
        var s = _sites[e.Index];
        var selected = (e.State & DrawItemState.Selected) != 0;
        using var bg = new SolidBrush(selected ? SystemColors.Highlight : SystemColors.Window);
        e.Graphics.FillRectangle(bg, e.Bounds);
        var fg = selected ? SystemColors.HighlightText : SystemColors.ControlText;
        TextRenderer.DrawText(e.Graphics, s.Name, Font, new Rectangle(e.Bounds.X + 4, e.Bounds.Y, 120, e.Bounds.Height), fg,
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        TextRenderer.DrawText(e.Graphics, s.Url, Font, new Rectangle(e.Bounds.X + 130, e.Bounds.Y, e.Bounds.Width - 134, e.Bounds.Height),
            selected ? SystemColors.HighlightText : SystemColors.GrayText,
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }

    private void RefreshList(int selectIndex)
    {
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var s in _sites) _list.Items.Add($"{s.Name}   {s.Url}");
        _list.EndUpdate();
        if (_sites.Count > 0)
        {
            _list.SelectedIndex = Math.Clamp(selectIndex, 0, _sites.Count - 1);
            LoadSelectedIntoEditors();
        }
        else
        {
            _txtName.Text = "";
            _txtUrl.Text = "";
        }
    }

    private void LoadSelectedIntoEditors()
    {
        var i = _list.SelectedIndex;
        if (i < 0 || i >= _sites.Count) return;
        _txtName.Text = _sites[i].Name;
        _txtUrl.Text = _sites[i].Url;
    }

    private static string NormalizeUrl(string url)
    {
        url = url.Trim();
        if (url.Length == 0) return url;
        if (!url.Contains("://")) url = "https://" + url;
        return url;
    }

    private bool TryReadEditors(out SiteConfig result)
    {
        result = new SiteConfig();
        var url = NormalizeUrl(_txtUrl.Text);
        var name = _txtName.Text.Trim();
        if (url.Length == 0 || !Uri.TryCreate(url, UriKind.Absolute, out _))
        {
            MessageBox.Show(this, "网址无效，请填写如 https://chat.deepseek.com/ 的完整地址。", "设置",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _txtUrl.Focus();
            return false;
        }
        if (name.Length == 0) name = new Uri(url).Host;
        result.Name = name;
        result.Url = url;
        return true;
    }

    private void AddSite()
    {
        if (!TryReadEditors(out var site)) return;
        _sites.Add(site);
        RefreshList(_sites.Count - 1);
    }

    private void UpdateSelected()
    {
        var i = _list.SelectedIndex;
        if (i < 0) { MessageBox.Show(this, "请先在左侧选中一项。", "设置"); return; }
        if (!TryReadEditors(out var site)) return;
        _sites[i] = site;
        RefreshList(i);
    }

    private void DeleteSelected()
    {
        var i = _list.SelectedIndex;
        if (i < 0) { MessageBox.Show(this, "请先在左侧选中一项。", "设置"); return; }
        _sites.RemoveAt(i);
        RefreshList(i);
    }

    private void MoveSelected(int delta)
    {
        var i = _list.SelectedIndex;
        var j = i + delta;
        if (i < 0 || j < 0 || j >= _sites.Count) return;
        (_sites[i], _sites[j]) = (_sites[j], _sites[i]);
        RefreshList(j);
    }

    private bool ValidateAll()
    {
        for (int i = 0; i < _sites.Count; i++)
        {
            var u = NormalizeUrl(_sites[i].Url);
            if (u.Length == 0 || !Uri.TryCreate(u, UriKind.Absolute, out _))
            {
                MessageBox.Show(this, $"第 {i + 1} 项的网址无效：{_sites[i].Url}", "设置",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _list.SelectedIndex = i;
                return false;
            }
            _sites[i].Url = u;
            if (string.IsNullOrWhiteSpace(_sites[i].Name)) _sites[i].Name = new Uri(u).Host;
        }

        // 数据目录校验：能创建就 OK
        var dd = DataDir;
        if (dd.Length > 0)
        {
            try
            {
                var p = Environment.ExpandEnvironmentVariables(dd);
                if (!Path.IsPathRooted(p)) p = Path.Combine(AppConfig.Dir, p);
                Directory.CreateDirectory(p);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "数据目录无效：" + ex.Message, "设置",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtDataDir.Focus();
                return false;
            }
        }
        return true;
    }
}
