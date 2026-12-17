using System.Drawing;
using Microsoft.Win32;

namespace DeepChat;

/// <summary>界面配色：跟随 Windows 的浅色/深色设置，读不到时默认浅色。</summary>
internal static class Theme
{
    public static readonly bool IsLight;
    public static readonly Color BarBg;        // 顶部标签栏背景
    public static readonly Color TabActiveBg;  // 激活标签背景
    public static readonly Color TabText;
    public static readonly Color TabActiveText;
    public static readonly Color TabCloseText;
    public static readonly Color ButtonHoverBg;
    public static readonly Color ButtonText;
    public static readonly Color ContentBg;    // 内容区 / 网页底色

    static Theme()
    {
        var light = true;
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            if (k?.GetValue("AppsUseLightTheme") is int v) light = v != 0;
        }
        catch
        {
            // 默认浅色
        }
        IsLight = light;

        if (light)
        {
            BarBg = Color.FromArgb(243, 243, 243);
            TabActiveBg = Color.White;
            TabText = Color.FromArgb(96, 98, 104);
            TabActiveText = Color.FromArgb(20, 22, 26);
            TabCloseText = Color.FromArgb(130, 132, 140);
            ButtonHoverBg = Color.FromArgb(222, 224, 228);
            ButtonText = Color.FromArgb(60, 62, 68);
            ContentBg = Color.White;
        }
        else
        {
            BarBg = Color.FromArgb(30, 31, 34);
            TabActiveBg = Color.FromArgb(43, 45, 49);
            TabText = Color.FromArgb(175, 178, 188);
            TabActiveText = Color.White;
            TabCloseText = Color.FromArgb(130, 133, 142);
            ButtonHoverBg = Color.FromArgb(55, 58, 64);
            ButtonText = Color.FromArgb(200, 203, 210);
            ContentBg = Color.FromArgb(30, 31, 34);
        }
    }
}
