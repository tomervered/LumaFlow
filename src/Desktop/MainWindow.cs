using System.Drawing;
using System.Text.Json;
using System.Windows.Forms;
namespace LumaFlow.Desktop;

public sealed class MainWindow : Form
{
    private readonly HardwareService hardware;
    private readonly LightingService lighting;
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 1000 };

    private readonly TabControl tabs = new() { Dock = DockStyle.Fill };
    private readonly Label[] metrics = Enumerable.Range(0, 4).Select(_ => new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, Font = new("Tahoma", 11), Tag = "classic-paper" }).ToArray();
    private readonly DataGridView sensors = new() { Dock = DockStyle.Fill, ReadOnly = true, AutoGenerateColumns = true, AllowUserToAddRows = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill };
    private readonly ToolStripStatusLabel status = new() { Spring=true, TextAlign=ContentAlignment.MiddleLeft, AutoToolTip=true };
    private bool exiting;
    private bool refreshing;
    public MainWindow(HardwareService hardware, LightingService lighting, Settings settings, LumaFlow.Security.PairingService pairing, IHostApplicationLifetime lifetime)
    {
        SuspendLayout();
        this.hardware = hardware;
        this.lighting = lighting;
        AutoScaleDimensions = new(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "LumaFlow";
        Font = new("Tahoma", 10);
        ClientSize = new(1180, 800);
        MinimumSize = new(760, 540);
        StartPosition = FormStartPosition.CenterScreen;
        var overview = new TabPage("Overview");
        var cooling = new TabPage("Cooling");
        var rgb = new TabPage("Lighting");
        tabs.ItemSize = new(115, 30);
        tabs.SizeMode = TabSizeMode.Fixed;
        tabs.TabPages.AddRange([overview, rgb, cooling]);
        var overviewFlow = new TableLayoutPanel { Dock=DockStyle.Fill,AutoSize=true,ColumnCount=3,RowCount=1,Padding=new(8) };
        overviewFlow.ColumnStyles.Add(new(SizeType.AutoSize));overviewFlow.ColumnStyles.Add(new(SizeType.AutoSize));overviewFlow.ColumnStyles.Add(new(SizeType.Percent,100));
        var metricRow = new TableLayoutPanel { Dock = DockStyle.Top, Height = 94, ColumnCount = 4, RowCount=1, Padding = new(8, 8, 8, 0) };
        metricRow.RowStyles.Add(new(SizeType.Percent,100));
        var titles = new[] { "CPU", "GPU", "Memory", "Disk" };
        for (var i = 0; i < 4; i++)
        {
            metricRow.ColumnStyles.Add(new(SizeType.Percent, 25));
            var frame = ClassicStyle.Frame(titles[i], metrics[i]);
            frame.Margin = new(3);
            metricRow.Controls.Add(frame, i, 0);
        }
        var phone = new Button() { Text = "Connect phone", AutoSize = true };
        phone.Click += (_, _) => PhoneDialog.ShowPairing(this, settings, pairing);
        phone.Anchor=AnchorStyles.Left;overviewFlow.Controls.Add(phone,0,0);
        var chart = new TemperaturePanel() { Dock = DockStyle.Fill };
        var overviewSplit = new SplitContainer() { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, Size = new(900, 550), SplitterDistance = 350, Panel2Collapsed = true };
        overviewSplit.Panel1.Controls.Add(chart);
        overviewSplit.Panel2.Controls.Add(sensors);
        var expandSensors = new CheckBox() { Text = "Show sensors", AutoSize = true };
        expandSensors.CheckedChanged += (_, _) => overviewSplit.Panel2Collapsed = !expandSensors.Checked;
        expandSensors.Anchor=AnchorStyles.Left;overviewFlow.Controls.Add(expandSensors,1,0);
        var overviewRows=new TableLayoutPanel {ColumnCount=1,RowCount=3};
        overviewRows.ColumnStyles.Add(new(SizeType.Percent,100));overviewRows.RowStyles.Add(new(SizeType.Absolute,94));overviewRows.RowStyles.Add(new(SizeType.AutoSize));overviewRows.RowStyles.Add(new(SizeType.Percent,100));
        metricRow.Dock=overviewFlow.Dock=DockStyle.Fill;
        overviewRows.Controls.Add(metricRow,0,0);overviewRows.Controls.Add(overviewFlow,0,1);overviewRows.Controls.Add(overviewSplit,0,2);
        overview.Controls.Add(new LayoutViewport(overviewRows,new(640,440)));
        var nativeFans = new FanPanel(hardware, settings) { Dock = DockStyle.Fill };
        cooling.Controls.Add(nativeFans);
        var studio = new StudioPanel(lighting) { Dock = DockStyle.Fill };
        rgb.Controls.Add(studio);
        var strip = new StatusStrip();
        strip.Items.Add(status);
        Controls.Add(tabs);
        Controls.Add(strip);
        ClassicStyle.Apply(this);
        FormClosing += (_, e) => { if (!exiting) { e.Cancel = true; Hide(); } };
        VisibleChanged += (_, _) => { timer.Enabled = Visible && WindowState != FormWindowState.Minimized; if (timer.Enabled) RefreshReadings(); };
        Resize += (_, _) => { timer.Enabled = Visible && WindowState != FormWindowState.Minimized; studio.Active = timer.Enabled && tabs.SelectedTab == rgb; };
        timer.Tick += (_, _) => RefreshReadings();
        tabs.SelectedIndexChanged += (_, _) => { studio.Active = tabs.SelectedTab == rgb && Visible; RefreshReadings(); };

        async void RefreshReadings()
        {
            if (refreshing || !Visible || WindowState == FormWindowState.Minimized)
                return;
            refreshing = true;
            try
            {
                var snapshot = await Task.Run(() => hardware.Snapshot("overview", true));
                if (IsDisposed || !Visible)
                    return;
                var u = snapshot.Utilization;
                string Value(float? value) => value?.ToString("0.0") ?? "—";
                metrics[0].Text = $"{Value(snapshot.Cpu)} °C   ·   {Value(u.CpuLoad)}%";
                metrics[1].Text = $"{Value(snapshot.Gpu?.Value)} °C   ·   {Value(u.GpuLoad)}%";
                metrics[2].Text = $"{Value(u.RamUsed)} / {Value(u.RamTotal)} GB";
                metrics[3].Text = $"{Value(u.DiskLoad)}% active";
                if (tabs.SelectedTab == overview)
                {
                    chart.UpdateData(hardware.History, snapshot.Sensors);
                    if (expandSensors.Checked)
                        sensors.DataSource = snapshot.Sensors.Select(s => new { s.Name, s.Hardware, s.Type, s.Value, s.Min, s.Max }).ToArray();
                }
                if (tabs.SelectedTab == cooling)
                    nativeFans.RefreshFans();
                studio.Active = tabs.SelectedTab == rgb;
                status.Text = snapshot.Status + "   |   " + lighting.Status + "   |   Close to keep running in tray";
            }
            finally { refreshing = false; }
        }
        this.RefreshReadings = RefreshReadings;
        ResumeLayout(true);
        tabs.ItemSize=LogicalToDeviceUnits(new Size(115,30));
    }
    private readonly Action RefreshReadings;
    public void ExitDesktop()
    {
        exiting = true;
        Close();
    }
    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (!Visible)
            foreach (Control page in tabs.TabPages)
                foreach (Control c in page.Controls)
                    if (c is StudioPanel s)
                        s.Active = false;
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Dispose();

        }
        base.Dispose(disposing);
    }
}
