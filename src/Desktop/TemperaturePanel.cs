using System.Drawing;
using System.Windows.Forms;
namespace LumaFlow.Desktop;

public sealed class TemperaturePanel : UserControl
{
    private readonly CheckedListBox channels = new() { Dock = DockStyle.Right, Width = 210, CheckOnClick = true };
    private readonly Plot plot = new() { Dock = DockStyle.Fill };
    private readonly List<(string Id, string Name)> choices = [("cpu", "CPU"), ("gpu", "GPU"), ("vram", "VRAM"), ("hotspot", "GPU hotspot")];
    public TemperaturePanel()
    {
        Controls.Add(plot);
        Controls.Add(channels);
        foreach (var c in choices)
            channels.Items.Add(c.Name, c.Id is "cpu" or "gpu");
        channels.ItemCheck += (_, _) => BeginInvoke(() => UpdateSelection());
    }
    public void UpdateData(HistoryPoint[] history, SensorReading[] sensors)
    {
        foreach (var sensor in sensors.Where(s => ThermalHistory.Group(s) is "ram" or "ssd" or "vrm" or "board"))
            if (choices.All(c => c.Id != sensor.Id))
            {
                choices.Add((sensor.Id, sensor.Hardware + " · " + sensor.Name));
                channels.Items.Add(choices[^1].Name, false);
            }
        plot.History = history;
        UpdateSelection();
    }
    private void UpdateSelection()
    {
        plot.Selected = channels.CheckedIndices.Cast<int>().Select(i => choices[i]).ToArray();
        plot.Invalidate();
    }
    private sealed class Plot : Control
    {
        public HistoryPoint[] History = []; public (string Id, string Name)[] Selected = [];
        private readonly Color[] palette = [Color.RoyalBlue, Color.SeaGreen, Color.DarkOrange, Color.Firebrick, Color.Teal, Color.SlateBlue];
        public Plot()
        {
            DoubleBuffered = true;
            BackColor = Color.White;
            Tag = "classic-paper";
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            int Px(int value)=>LogicalToDeviceUnits(value);
            if (Height < Px(100) || Width < Px(140))
                return;
            for (int graph = 0; graph < 2; graph++)
            {
                var box = new Rectangle(Px(46), graph * Height / 2 + Px(36), Width - Px(62), Height / 2 - Px(60));
                e.Graphics.DrawRectangle(Pens.LightGray, box);
                e.Graphics.DrawString(graph == 0 ? "CPU / GPU temperatures" : "Component temperatures", Font, Brushes.Black, box.Left, box.Top - Px(28));
                foreach (var tick in new[] { 0, 40, 80, 120 })
                {
                    var y = box.Bottom - box.Height * tick / 120f;
                    e.Graphics.DrawString(tick + "°", Font, Brushes.DimGray, Px(3), y - Font.Height / 2);
                }
                for (int index = 0; index < Selected.Length; index++)
                {
                    var channel = Selected[index];
                    bool main = channel.Id is "cpu" or "gpu" or "vram" or "hotspot";
                    if (main != (graph == 0))
                        continue;
                    using var pen = new Pen(palette[index % palette.Length], 1.5f);
                    PointF? previous = null;
                    foreach (var point in History)
                    {
                        float? value = channel.Id switch
                        {
                            "cpu" => point.Cpu,
                            "gpu" => point.Gpu,
                            "vram" => point.Vram,
                            "hotspot" => point.Hotspot,
                            _ => point.Components?.GetValueOrDefault(channel.Id)
                        };
                        if (value is null || point.Time is null)
                        {
                            previous = null;
                            continue;
                        }
                        var age = (DateTimeOffset.UtcNow - point.Time.Value).TotalSeconds;
                        if (age > 600)
                            continue;
                        var current = new PointF(box.Right - (float)(age / 600) * box.Width, box.Bottom - Math.Clamp(value.Value, 0, 120) / 120 * box.Height);
                        if (previous is { } p)
                            e.Graphics.DrawLine(pen, p, current);
                        previous = current;
                    }
                }
            }
        }
    }
}
