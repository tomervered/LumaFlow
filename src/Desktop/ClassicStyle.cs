using System.Drawing;
using System.Windows.Forms;
namespace LumaFlow.Desktop;

public static class ClassicStyle
{
    public static readonly Color Gray = Color.FromArgb(192, 192, 192), Navy = Color.FromArgb(0, 0, 128);
    public static void Apply(Control root)
    {
        root.BackColor = Gray;
        root.ForeColor = Color.Black;
        foreach (Control c in root.Controls)
            Apply(c);
        if (Equals(root.Tag, "classic-caption"))
        {
            root.BackColor = Navy;
            root.ForeColor = Color.White;
        }
        if (Equals(root.Tag, "classic-paper"))
            root.BackColor = Color.White;
        if (root is Button b)
        {
            b.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            b.FlatStyle = FlatStyle.Standard;
            b.UseVisualStyleBackColor = false;
            if (b.MinimumSize.IsEmpty) b.MinimumSize = new(78, 28);
            b.Padding = new(6, 2, 6, 2);
        }
        if (root is TextBoxBase or ComboBox or NumericUpDown or PropertyGrid)
            root.BackColor = Color.White;
        if (root is DataGridView grid)
        {
            grid.BackgroundColor = Color.White;
            grid.EnableHeadersVisualStyles = false;
            grid.ColumnHeadersDefaultCellStyle.BackColor = Gray;
            grid.BorderStyle = BorderStyle.Fixed3D;
            grid.RowHeadersVisible = false;
        }
    }
    public static Panel Frame(string title, Control content)
    {
        var frame = new Panel { Dock = DockStyle.Fill, BorderStyle = BorderStyle.Fixed3D, Padding = new(6) };
        var caption = new Label { Tag = "classic-caption", Text = "  " + title, Dock = DockStyle.Top, Height = 25, BackColor = Navy, ForeColor = Color.White, Font = new("Tahoma", 9, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft };
        var rows = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = Padding.Empty };
        rows.ColumnStyles.Add(new(SizeType.Percent, 100));
        rows.RowStyles.Add(new(SizeType.Absolute, 25));
        rows.RowStyles.Add(new(SizeType.Percent, 100));
        caption.Dock = DockStyle.Fill;
        caption.Margin = Padding.Empty;
        content.Dock = DockStyle.Fill;
        content.Margin = new(0, 5, 0, 0);
        rows.Controls.Add(caption, 0, 0);
        rows.Controls.Add(content, 0, 1);
        frame.Controls.Add(rows);
        return frame;
    }
}
