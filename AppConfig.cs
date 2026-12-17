using System.Text.Json;

namespace DeepChat;

public sealed class SiteConfig
{
    public string Name { get; set; } = "";
    public string Url { get; set; } = "";
}

public sealed class AppConfig
{
    public List<SiteConfig> Sites { get; set; } = new();
    /// <summary>上次退出时打开的标签页（按顺序存 URL）</summary>
    public List<string> LastTabs { get; set; } = new();
    public int ActiveTab { get; set; }
    public int WindowWidth { get; set; } = 1200;
    public int WindowHeight { get; set; } = 820;

    /// <summary>数据目录（WebView2 缓存 / 登录态）。留空 = 默认 %appdata%\deepchat\WebView2</summary>
    public string DataDir { get; set; } = "";

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string Dir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "deepchat");

    public static string FilePath => Path.Combine(Dir, "config.json");

    /// <summary>默认 WebView2 用户数据目录（cookie/登录态都在这里）</summary>
    public static string DefaultWebViewDataDir => Path.Combine(Dir, "WebView2");

    /// <summary>实际生效的数据目录（相对路径按配置目录解析，支持环境变量）</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string ResolvedDataDir
    {
        get
        {
            if (string.IsNullOrWhiteSpace(DataDir)) return DefaultWebViewDataDir;
            var p = Environment.ExpandEnvironmentVariables(DataDir.Trim());
            if (!Path.IsPathRooted(p)) p = Path.Combine(Dir, p);
            return p;
        }
    }

    /// <summary>系统“下载”文件夹（读注册表，支持被重定向到其它盘的情况）</summary>
    public static string DownloadsDir
    {
        get
        {
            try
            {
                using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders");
                if (k?.GetValue("{374DE290-123F-4565-9164-39C4925E467B}") is string p && p.Length > 0)
                    return Environment.ExpandEnvironmentVariables(p);
            }
            catch
            {
                // 回落到默认路径
            }
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        }
    }

    public static AppConfig Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var cfg = JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(FilePath), JsonOpts);
                if (cfg != null)
                {
                    cfg.Normalize();
                    return cfg;
                }
            }
        }
        catch
        {
            // 配置损坏时回落到默认配置
        }

        var d = new AppConfig();
        d.Sites.Add(new SiteConfig { Name = "DeepSeek", Url = "https://chat.deepseek.com/" });
        d.Sites.Add(new SiteConfig { Name = "豆包", Url = "https://www.doubao.com/chat/" });
        return d;
    }

    public void Normalize()
    {
        Sites ??= new List<SiteConfig>();
        LastTabs ??= new List<string>();
        DataDir ??= "";
        Sites = Sites.Where(s => s != null && !string.IsNullOrWhiteSpace(s.Url))
                     .Select(s => new SiteConfig { Name = string.IsNullOrWhiteSpace(s.Name) ? s.Url : s.Name.Trim(), Url = s.Url.Trim() })
                     .ToList();
        LastTabs = LastTabs.Where(u => !string.IsNullOrWhiteSpace(u)).ToList();
        if (WindowWidth < 400) WindowWidth = 1200;
        if (WindowHeight < 300) WindowHeight = 820;
    }

    /// <summary>诊断日志（追加写，失败忽略）</summary>
    public static void Log(string msg)
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.AppendAllText(Path.Combine(Dir, "app.log"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {msg}{Environment.NewLine}");
        }
        catch
        {
            // ignore
        }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, JsonOpts));
        }
        catch
        {
            // 保存失败不阻塞退出
        }
    }
}
