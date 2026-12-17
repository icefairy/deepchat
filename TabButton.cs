using System.Drawing;
using System.Windows.Forms;

namespace DeepChat;

/// <summary>标签页按钮：左边标题（自动省略），右边关闭 ✕。</summary>
internal sealed class TabButton : Panel
{
    private const int CloseWidth = 22;
    private const int MaxTitleWidth = 190;

    private readonly Label _title;
    private readonly Label _close;
    private bool _active;

    public event EventHandler? Selected;
    public event EventHandler? CloseClicked;

    public TabButton(string title)
    {
        Height = 30;
        Margin = new Padding(0, 3, 4, 0);
        BackColor = Theme.BarBg;
        Cursor = Cursors.Hand;

        _title = new Label
        {
            AutoEllipsis = true,
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleLeft,
            Dock = DockStyle.Fill,
            Padding = new Padding(10, 0, 0, 0),
            ForeColor = Theme.TabText,
            Font = new Font("Microsoft YaHei UI", 9.5f),
            Text = title,
            Cursor = Cursors.Hand,
        };
        _close = new Label
        {
            Text = "✕",
            Dock = DockStyle.Right,
            Width = CloseWidth,
            TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = Theme.TabCloseText,
            Font = new Font("Microsoft YaHei UI", 8.5f),
            Cursor = Cursors.Hand,
        };

        Controls.Add(_title); // 先加 Fill
        Controls.Add(_close); // 后加 Right（先被停靠）

        Width = CalcWidth(title);

        _title.Click += (_, _) => Selected?.Invoke(this, EventArgs.Empty);
        Click += (_, _) => Selected?.Invoke(this, EventArgs.Empty);
        _close.Click += (_, _) => CloseClicked?.Invoke(this, EventArgs.Empty);
        _close.MouseEnter += (_, _) => _close.ForeColor = Theme.TabActiveText;
        _close.MouseLeave += (_, _) => _close.ForeColor = Theme.TabCloseText;
    }

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string Title
    {
        get => _title.Text;
        set
        {
            _title.Text = value;
            Width = CalcWidth(value);
        }
    }

    public void SetActive(bool active)
    {
        _active = active;
        BackColor = active ? Theme.TabActiveBg : Theme.BarBg;
        _title.ForeColor = active ? Theme.TabActiveText : Theme.TabText;
    }

    private static int CalcWidth(string title)
    {
        var s = title;
        if (s.Length > 30) s = s[..30];
        var w = TextRenderer.MeasureText(s, new Font("Microsoft YaHei UI", 9.5f)).Width + 10 + CloseWidth + 14;
        if (w > MaxTitleWidth + CloseWidth) w = MaxTitleWidth + CloseWidth;
        if (w < 90) w = 90;
        return w;
    }
}
