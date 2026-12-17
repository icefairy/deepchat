using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace DeepChat;

internal sealed class MainForm : Form
{
    private readonly AppConfig _config;
    private CoreWebView2Environment? _env;

    private readonly Panel _topPanel = new() { Dock = DockStyle.Top, Height = 38, BackColor = Theme.BarBg };
    private readonly FlowLayoutPanel _tabBar = new()
    {
        Dock = DockStyle.Fill,
        FlowDirection = FlowDirection.LeftToRight,
        WrapContents = false,
        AutoScroll = true,
        BackColor = Theme.BarBg,
        Padding = new Padding(6, 0, 0, 0),
    };
    private readonly Panel _content = new() { Dock = DockStyle.Fill, BackColor = Theme.ContentBg };
    private readonly Button _btnNew = MakeStripButton("＋");
    private readonly Button _btnSettings = MakeStripButton("⚙");

    private readonly List<TabEntry> _tabs = new();
    private TabEntry? _active;

    // 下载通知：窗口内 toast + 托盘气泡
    private Panel? _toast;
    private Label? _toastLabel;
    private System.Windows.Forms.Timer? _toastTimer;
    private Action? _toastClick;
    private NotifyIcon? _tray;

    private sealed class TabEntry
    {
        public string Url = "";
        public string Title = "";
        /// <summary>WebView2 按需创建：没被激活过的标签不占渲染进程</summary>
        public WebView2? View;
        public TabButton Button = null!;
        public bool Suspended;
    }

    public MainForm()
    {
        _config = AppConfig.Load();

        Text = "DeepChat";
        Icon = AppIcon.Load();
        Width = Math.Max(600, _config.WindowWidth);
        Height = Math.Max(400, _config.WindowHeight);
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(520, 320);
        BackColor = Theme.BarBg;
        KeyPreview = true;

        // 顶部右侧：⚙ / ＋ （Dock=Right）
        var rightPanel = new Panel { Dock = DockStyle.Right, Width = 80, BackColor = Theme.BarBg };
        _btnNew.Dock = DockStyle.Right;
        _btnNew.Width = 40;
        _btnSettings.Dock = DockStyle.Right;
        _btnSettings.Width = 40;
        rightPanel.Controls.Add(_btnSettings); // 先加 = 最右
        rightPanel.Controls.Add(_btnNew);
        _topPanel.Controls.Add(_tabBar);       // Fill
        _topPanel.Controls.Add(rightPanel);    // Right

        Controls.Add(_content);   // Fill
        Controls.Add(_topPanel);  // Top

        _btnNew.Click += (_, _) => ShowNewTabMenu();
        _btnSettings.Click += (_, _) => OpenSettings();

        _btnNew.MouseEnter += (_, _) => _btnNew.BackColor = Theme.ButtonHoverBg;
        _btnNew.MouseLeave += (_, _) => _btnNew.BackColor = Theme.BarBg;
        _btnSettings.MouseEnter += (_, _) => _btnSettings.BackColor = Theme.ButtonHoverBg;
        _btnSettings.MouseLeave += (_, _) => _btnSettings.BackColor = Theme.BarBg;

        // 托盘图标（下载完成时弹系统气泡通知，双击打开下载文件夹）
        _tray = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Text = "DeepChat",
            Visible = true,
        };
        _tray.DoubleClick += (_, _) => OpenDownloadFolder();

        // 窗口内 toast（点击打开下载文件夹）
        _toast = new Panel { BackColor = Color.FromArgb(52, 55, 62), Height = 42, Width = 380, Visible = false };
        _toastLabel = new Label
        {
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(235, 237, 240),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(14, 0, 14, 0),
            AutoEllipsis = true,
            Cursor = Cursors.Hand,
        };
        _toastLabel.Click += (_, _) => _toastClick?.Invoke();
        _toast.Controls.Add(_toastLabel);
        Controls.Add(_toast);
        _toastTimer = new System.Windows.Forms.Timer();
        _toastTimer.Tick += (_, _) =>
        {
            _toastTimer!.Stop();
            _toast!.Visible = false;
        };
    }

    private static Button MakeStripButton(string text) => new()
    {
        Text = text,
        FlatStyle = FlatStyle.Flat,
        ForeColor = Theme.ButtonText,
        BackColor = Theme.BarBg,
        Font = new Font("Microsoft YaHei UI", 11f),
        TabStop = false,
        Cursor = Cursors.Hand,
        Margin = new Padding(0),
        Padding = new Padding(0),
    };

    protected override async void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        try
        {
            var dataDir = _config.ResolvedDataDir;
            Directory.CreateDirectory(dataDir);
            AppConfig.Log($"数据目录: {dataDir}");
            _env = await CoreWebView2Environment.CreateAsync(null, dataDir);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this,
                "无法初始化 WebView2 运行时（需要本机已安装 Edge / WebView2 Runtime）：\n" + ex.Message,
                "DeepChat", MessageBoxButtons.OK, MessageBoxIcon.Error);
            Close();
            return;
        }

        var urls = _config.LastTabs.ToList();
        if (urls.Count == 0)
            urls = _config.Sites.Select(s => s.Url).ToList();

        if (urls.Count == 0)
        {
            OpenSettings();
            return;
        }

        AppConfig.Log($"启动，恢复 {urls.Count} 个标签");
        foreach (var u in urls)
            CreateTab(u, activate: false);

        var idx = Math.Clamp(_config.ActiveTab, 0, _tabs.Count - 1);
        await ActivateTabAsync(_tabs[idx]);
    }

    // ---------------- 标签页 ----------------

    /// <summary>登记一个标签（还不创建 WebView2，等激活时才真正加载）。</summary>
    private TabEntry CreateTab(string url, bool activate)
    {
        var entry = new TabEntry { Url = url, Title = HostOf(url) };
        entry.Button = new TabButton(entry.Title);
        entry.Button.Selected += async (_, _) => await ActivateTabAsync(entry);
        entry.Button.CloseClicked += async (_, _) => await CloseTabAsync(entry);

        // 右键菜单：刷新 / 关闭
        var menu = new ContextMenuStrip();
        var miReload = new ToolStripMenuItem("刷新");
        miReload.Click += (_, _) => entry.View?.CoreWebView2?.Reload();
        var miClose = new ToolStripMenuItem("关闭标签页");
        miClose.Click += async (_, _) => await CloseTabAsync(entry);
        menu.Items.Add(miReload);
        menu.Items.Add(miClose);
        entry.Button.ContextMenuStrip = menu;

        _tabs.Add(entry);
        _tabBar.Controls.Add(entry.Button);
        entry.Button.BringToFront();

        if (activate)
            _ = ActivateTabAsync(entry);

        return entry;
    }

    /// <summary>首次激活时才创建 WebView2 并导航（多标签内存的主要节省点）。</summary>
    private async Task CreateViewAsync(TabEntry entry)
    {
        if (_env == null) throw new InvalidOperationException("WebView2 环境未初始化");

        var wv = new WebView2
        {
            Dock = DockStyle.Fill,
            DefaultBackgroundColor = Theme.ContentBg,
        };
        _content.Controls.Add(wv);
        _ = wv.Handle; // 强制创建句柄

        await wv.EnsureCoreWebView2Async(_env);

        entry.View = wv;
        wv.Visible = false;

        var core = wv.CoreWebView2;
        core.DocumentTitleChanged += (_, _) =>
        {
            var t = core.DocumentTitle;
            if (string.IsNullOrWhiteSpace(t)) t = HostOf(entry.Url);
            entry.Title = t.Trim();
            entry.Button.Title = Truncate(entry.Title, 22);
            if (ReferenceEquals(_active, entry)) UpdateWindowTitle();
        };
        core.SourceChanged += (_, _) =>
        {
            var s = core.Source;
            if (!string.IsNullOrEmpty(s)) entry.Url = s;
        };
        core.NewWindowRequested += (_, args) =>
        {
            args.Handled = true;
            var u = args.Uri;
            if (!string.IsNullOrWhiteSpace(u))
                CreateTab(u, activate: true);
        };
        core.PermissionRequested += (_, args) =>
        {
            // 允许读剪贴板（复制按钮），其余保持默认
            if (args.PermissionKind == CoreWebView2PermissionKind.ClipboardRead)
                args.State = CoreWebView2PermissionState.Allow;
        };
        core.ProcessFailed += (_, args) =>
        {
            if (args.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited)
            {
                try { core.Reload(); } catch { /* ignore */ }
            }
        };
        core.DownloadStarting += (_, args) => OnDownloadStarting(args);

        core.Navigate(entry.Url);
        AppConfig.Log($"加载 '{entry.Title}' {entry.Url}");
    }

    private async Task ActivateTabAsync(TabEntry tab)
    {
        if (ReferenceEquals(_active, tab)) return;
        var prev = _active;
        _active = tab;

        foreach (var t in _tabs)
            t.Button.SetActive(ReferenceEquals(t, tab));

        if (tab.View == null)
        {
            await CreateViewAsync(tab);
            if (!ReferenceEquals(_active, tab))
            {
                // 期间用户又切到别的标签了：把自己藏起来，交给新的激活流程处理
                if (tab.View != null) tab.View.Visible = false;
                return;
            }
        }

        var view = tab.View!;
        if (tab.Suspended && view.CoreWebView2 != null)
        {
            try
            {
                view.CoreWebView2.Resume();
                AppConfig.Log($"resume '{tab.Title}'");
            }
            catch { /* ignore */ }
            tab.Suspended = false;
        }

        view.Visible = true;
        view.BringToFront();
        UpdateWindowTitle();

        if (prev != null && !ReferenceEquals(prev, tab) && prev.View != null)
        {
            prev.View.Visible = false;
            if (!prev.Suspended && prev.View.CoreWebView2 != null)
            {
                try
                {
                    var r = prev.View.CoreWebView2.TrySuspendAsync();
                    if (r is Task<bool> tb)
                        prev.Suspended = await tb;
                    else
                    {
                        await r;
                        prev.Suspended = true;
                    }
                    AppConfig.Log($"suspend '{prev.Title}' => {prev.Suspended}");
                }
                catch (Exception ex)
                {
                    prev.Suspended = false; // 例如页面正在播放音频时挂起会失败，忽略
                    AppConfig.Log($"suspend '{prev.Title}' 失败: {ex.Message}");
                }
            }
        }
    }

    private async Task CloseTabAsync(TabEntry tab)
    {
        var idx = _tabs.IndexOf(tab);
        if (idx < 0) return;

        var wasActive = ReferenceEquals(_active, tab);
        _tabs.RemoveAt(idx);
        _tabBar.Controls.Remove(tab.Button);
        tab.Button.Dispose();

        if (tab.View != null)
        {
            _content.Controls.Remove(tab.View);
            try { tab.View.Dispose(); } catch { /* ignore */ }
            tab.View = null;
        }

        if (wasActive)
        {
            _active = null;
            if (_tabs.Count > 0)
            {
                var next = _tabs[Math.Min(idx, _tabs.Count - 1)];
                await ActivateTabAsync(next);
            }
            else
            {
                await OpenDefaultTabAsync();
            }
        }
        UpdateWindowTitle();
    }

    private async Task OpenDefaultTabAsync()
    {
        var site = _config.Sites.FirstOrDefault();
        if (site == null)
        {
            OpenSettings();
            return;
        }
        var entry = CreateTab(site.Url, activate: false);
        await ActivateTabAsync(entry);
    }

    // ---------------- 下载 + 通知 ----------------

    private void OnDownloadStarting(CoreWebView2DownloadStartingEventArgs args)
    {
        var op = args.DownloadOperation;
        var name = "";
        try { name = Path.GetFileName(args.ResultFilePath); } catch { /* ignore */ }
        if (string.IsNullOrWhiteSpace(name)) name = "download.bin";
        name = SanitizeFileName(name);

        string target;
        try
        {
            var dir = AppConfig.DownloadsDir;
            Directory.CreateDirectory(dir);
            target = UniquePath(Path.Combine(dir, name));
            args.ResultFilePath = target;
            args.Handled = true; // 用我们的路径，不弹 WebView2 默认的下载提示
        }
        catch
        {
            target = args.ResultFilePath; // 拿不到下载目录就交给 WebView2 默认处理
            _ = name;
        }

        var fileName = Path.GetFileName(target);
        AppConfig.Log($"下载开始: {target}");
        ShowToast($"正在下载：{fileName}", 3000, OpenDownloadFolder);

        op.StateChanged += (_, _) =>
        {
            switch (op.State)
            {
                case CoreWebView2DownloadState.Completed:
                    AppConfig.Log($"下载完成: {target}");
                    ShowToast($"下载完成：{fileName}（点击打开下载文件夹）", 6000, OpenDownloadFolder);
                    Notify("下载完成", fileName);
                    break;
                case CoreWebView2DownloadState.Interrupted:
                    AppConfig.Log($"下载中断: {fileName} reason={op.InterruptReason}");
                    ShowToast($"下载失败：{fileName}", 6000, OpenDownloadFolder);
                    Notify("下载失败", fileName);
                    break;
            }
        };
    }

    private static string SanitizeFileName(string name)
    {
        foreach (var c in Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');
        return name.Trim();
    }

    private static string UniquePath(string path)
    {
        if (!File.Exists(path)) return path;
        var dir = Path.GetDirectoryName(path) ?? "";
        var stem = Path.GetFileNameWithoutExtension(path);
        var ext = Path.GetExtension(path);
        for (int i = 1; i < 10000; i++)
        {
            var p = Path.Combine(dir, $"{stem} ({i}){ext}");
            if (!File.Exists(p)) return p;
        }
        return Path.Combine(dir, $"{stem} ({Guid.NewGuid():N}){ext}");
    }

    private void ShowToast(string text, int autoHideMs = 4000, Action? onClick = null)
    {
        if (_toast == null || _toastLabel == null || _toastTimer == null) return;
        _toastLabel.Text = text;
        _toastClick = onClick;
        _toast.Location = new Point(
            Math.Max(0, ClientSize.Width - _toast.Width - 18),
            Math.Max(0, ClientSize.Height - _toast.Height - 18));
        _toast.Visible = true;
        _toast.BringToFront();
        _toastTimer.Stop();
        _toastTimer.Interval = Math.Max(1000, autoHideMs);
        _toastTimer.Start();
    }

    private void Notify(string title, string text)
    {
        try { _tray?.ShowBalloonTip(3000, title, text, ToolTipIcon.Info); } catch { /* ignore */ }
    }

    private static void OpenDownloadFolder()
    {
        try
        {
            var dir = AppConfig.DownloadsDir;
            Directory.CreateDirectory(dir);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dir}\"") { UseShellExecute = true });
        }
        catch
        {
            // ignore
        }
    }

    // ---------------- 新建标签菜单 / 设置 ----------------

    private void ShowNewTabMenu()
    {
        var menu = new ContextMenuStrip();
        if (_config.Sites.Count == 0)
        {
            var it = new ToolStripMenuItem("（还没有站点，点击打开设置…）");
            it.Click += (_, _) => OpenSettings();
            menu.Items.Add(it);
        }
        else
        {
            foreach (var site in _config.Sites)
            {
                var url = site.Url;
                var it = new ToolStripMenuItem($"{site.Name}    {site.Url}");
                it.Click += (_, _) => CreateTab(url, activate: true);
                menu.Items.Add(it);
            }
        }
        menu.Items.Add(new ToolStripSeparator());
        var dl = new ToolStripMenuItem("打开下载文件夹");
        dl.Click += (_, _) => OpenDownloadFolder();
        menu.Items.Add(dl);
        var st = new ToolStripMenuItem("设置…");
        st.Click += (_, _) => OpenSettings();
        menu.Items.Add(st);

        menu.Show(_btnNew, new Point(0, _btnNew.Height));
    }

    private void OpenSettings()
    {
        using var dlg = new SettingsForm(_config);
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            var oldDir = _config.ResolvedDataDir;
            _config.Sites = dlg.Sites;
            _config.DataDir = dlg.DataDir;
            _config.Save();
            if (!string.Equals(oldDir, _config.ResolvedDataDir, StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show(this, "数据目录已修改，重启 DeepChat 后生效。", "DeepChat",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
    }

    // ---------------- 杂项 ----------------

    private void UpdateWindowTitle()
    {
        Text = _active != null ? $"{_active.Title} - DeepChat" : "DeepChat";
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _config.WindowWidth = Width;
        _config.WindowHeight = Height;
        _config.LastTabs = _tabs.Select(t => t.Url).Where(u => !string.IsNullOrWhiteSpace(u)).ToList();
        _config.ActiveTab = _active != null ? Math.Max(0, _tabs.IndexOf(_active)) : 0;
        _config.Save();
        try
        {
            _toastTimer?.Stop();
            if (_tray != null)
            {
                _tray.Visible = false;
                _tray.Dispose();
                _tray = null;
            }
        }
        catch { /* ignore */ }
        base.OnFormClosing(e);
    }

    private static string HostOf(string url)
    {
        try { return new Uri(url).Host; } catch { return url; }
    }

    private static string Truncate(string s, int max)
        => s.Length <= max ? s : s[..(max - 1)] + "…";
}
