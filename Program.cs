using System.Drawing;
using System.Windows.Forms;

namespace DeepChat;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetDefaultFont(new Font("Microsoft YaHei UI", 9f));
        Application.Run(new MainForm());
    }
}

/// <summary>从嵌入资源加载应用图标（app.ico）。</summary>
internal static class AppIcon
{
    public static Icon? Load()
    {
        try
        {
            using var s = typeof(AppIcon).Assembly.GetManifestResourceStream("DeepChat.app.ico");
            return s != null ? new Icon(s) : null;
        }
        catch
        {
            return null;
        }
    }
}
