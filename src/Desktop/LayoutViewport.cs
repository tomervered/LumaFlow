using System.Drawing;
using System.Windows.Forms;
namespace LumaFlow.Desktop;

/// <summary>Keeps a usable content area when a window is shorter than its controls.</summary>
public sealed class LayoutViewport : Panel
{
    private readonly Control content;
    public LayoutViewport(Control content, Size minimum)
    {
        this.content = content;
        Dock = DockStyle.Fill;
        AutoScroll = true;
        content.Dock = DockStyle.None;
        content.Margin = Padding.Empty;
        content.MinimumSize = minimum;
        Controls.Add(content);
    }
    protected override void OnLayout(LayoutEventArgs e)
    {
        if (content is not null)
        {
            AutoScrollMinSize = content.MinimumSize;
            content.Bounds = new Rectangle(AutoScrollPosition,
                new Size(Math.Max(ClientSize.Width, content.MinimumSize.Width),
                         Math.Max(ClientSize.Height, content.MinimumSize.Height)));
        }
        base.OnLayout(e);
    }
}
