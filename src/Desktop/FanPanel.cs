using System.Windows.Forms;
namespace LumaFlow.Desktop;

public sealed class FanPanel : UserControl
{
    private readonly HardwareService hardware;
    private readonly Settings settings;
    private readonly ComboBox fans = new() { Width = 300, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox mode = new() { Width = 120, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox role = new() { Width = 100, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox source = new() { Width = 210, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox feedback = new() { Width = 250, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly NumericUpDown speed = new() { Maximum = 100, Value = 40 }, minimum = new() { Maximum = 100 }, rpm = new() { Maximum = 6000, Increment = 50, Value = 1000 }, critical = new() { Minimum = 60, Maximum = 90, Value = 85 };
    private readonly DataGridView points = new() { Dock = DockStyle.Fill, AutoGenerateColumns = false, AllowUserToAddRows = true };
    private readonly Label reading = new() { AutoSize = true };
    private FanReading[] readings = [];
    private string signature = "";
    public FanPanel(HardwareService hardware, Settings settings)
    {
        this.hardware = hardware;
        this.settings = settings;
        var bar = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 4, Padding = new(8) };
        bar.ColumnStyles.Add(new(SizeType.AutoSize));
        bar.ColumnStyles.Add(new(SizeType.Percent, 50));
        bar.ColumnStyles.Add(new(SizeType.AutoSize));
        bar.ColumnStyles.Add(new(SizeType.Percent, 50));
        var actions = new ToolStrip { Dock=DockStyle.Fill,GripStyle=ToolStripGripStyle.Hidden,CanOverflow=true };
        int field = 0;
        void Add(string label, Control control)
        {
            int row = field / 2, col = (field % 2) * 2;
            field++;
            if (bar.RowCount <= row)
            {
                bar.RowCount = row + 1;
                bar.RowStyles.Add(new(SizeType.AutoSize));
            }
            bar.Controls.Add(new Label { Text = label, AutoSize = true, Margin = new(6, 8, 6, 6) }, col, row);
            control.Dock = DockStyle.Fill;
            control.Margin = new(6);
            bar.Controls.Add(control, col + 1, row);
        }
        void Button(string label, Action action)
        {
            var b = new ToolStripButton(label) { DisplayStyle=ToolStripItemDisplayStyle.Text };
            b.Click += (_, _) => { try { action(); } catch (Exception e) { MessageBox.Show(e.Message, "Fan control"); } };
            actions.Items.Add(b);
        }
        Add("Fan", fans);
        Add("Role", role);
        role.Items.AddRange(["unknown", "cpu", "case", "gpu", "pump"]);
        Button("Save role", () => hardware.SetRole(Current.Id, role.Text));
        mode.Items.AddRange(["curve", "manual", "rpm", "auto"]);
        Add("Mode", mode);
        Add("Temperature", source);
        source.Items.AddRange(["cpu", "gpu", "max"]);
        source.SelectedIndex = 0;
        Add("Duty %", speed);
        Add("Minimum %", minimum);
        Add("Target RPM", rpm);
        Add("Full speed °C", critical);
        Add("RPM sensor", feedback);
        Button("Confirm RPM sensor", () => hardware.ConfirmFeedback(Current.Id, feedback.Text));
        Button("Apply", () => { points.EndEdit(); var curve = points.Rows.Cast<DataGridViewRow>().Where(r => !r.IsNewRow).Select(r => new CurvePoint(Convert.ToSingle(r.Cells[0].Value), Convert.ToSingle(r.Cells[1].Value))).ToArray(); var applied = hardware.Apply(Current.Id, new(mode.Text, source.Text, (float)speed.Value, curve, (float)minimum.Value, (float)critical.Value, (float)rpm.Value, feedback.Text)); lock (settings) { settings.FanPresets[Current.Id] = applied; settings.Save(); } });
        Button("Restore firmware", () => hardware.ReleaseAll());
        var liveReading=new ToolStripLabel();actions.Items.Add(new ToolStripSeparator());actions.Items.Add(liveReading);
        reading.TextChanged+=(_,_)=>liveReading.Text=reading.Text;
        points.AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill;
        points.Columns.Add(new DataGridViewTextBoxColumn() { HeaderText = "Temperature °C", MinimumWidth = 120 });
        points.Columns.Add(new DataGridViewTextBoxColumn() { HeaderText = "Output %", MinimumWidth = 100 });
        var note = new Label { AutoSize=true, Dock=DockStyle.Fill, Padding=new(8), Margin=Padding.Empty, Text="CPU minimum 15%. Other fans allow zero. Missing or critical temperatures force full speed. Pumps use firmware." };
        var root=new TableLayoutPanel {ColumnCount=1,RowCount=4,Padding=new(6)};
        root.ColumnStyles.Add(new(SizeType.Percent,100));root.RowStyles.Add(new(SizeType.AutoSize));root.RowStyles.Add(new(SizeType.AutoSize));root.RowStyles.Add(new(SizeType.Percent,100));root.RowStyles.Add(new(SizeType.AutoSize));
        bar.Dock=DockStyle.Fill;
        root.Controls.Add(bar,0,0);root.Controls.Add(actions,0,1);root.Controls.Add(ClassicStyle.Frame("Curve editor",points),0,2);root.Controls.Add(note,0,3);
        root.SizeChanged+=(_,_)=>{var max=new System.Drawing.Size(Math.Max(1,root.ClientSize.Width-root.Padding.Horizontal-8),0);if(note.MaximumSize!=max)note.MaximumSize=max;};
        Controls.Add(new LayoutViewport(root,new(640,500)));
        fans.SelectedIndexChanged += (_, _) => LoadFan();
    }
    private FanReading Current => fans.SelectedIndex >= 0 && fans.SelectedIndex < readings.Length ? readings[fans.SelectedIndex] : throw new ArgumentException("Select a connected fan.");
    public void RefreshFans()
    {
        var next = hardware.Fans.Where(f => f.Connected).ToArray();
        Enabled = next.Length > 0;
        var key = string.Join('|', next.Select(f => f.Id + f.Role));
        if (key != signature)
        {
            signature = key;
            readings = next;
            fans.Items.Clear();
            fans.Items.AddRange(next.Select(f => (object)$"{f.Name} · {f.Role}").ToArray());
            if (next.Length > 0)
                fans.SelectedIndex = 0;
        }
        else
            readings = next;
        if (fans.SelectedIndex >= 0)
            reading.Text = $"{Current.Rpm:0} RPM · {Current.Value:0}%";
    }
    private void LoadFan()
    {
        if (fans.SelectedIndex < 0)
            return;
        var f = Current;
        var rule = f.Rule ?? settings.FanPresets.GetValueOrDefault(f.Id) ?? new("curve", "cpu", 40, [new(30, 30), new(60, 65), new(85, 100)]);
        role.SelectedItem = f.Role;
        mode.SelectedItem = rule.Mode;
        source.Items.Clear();
        source.Items.AddRange(["cpu", "gpu", "max"]);
        source.Items.AddRange(hardware.Sensors.Where(ThermalHistory.IsMeasurement).Select(s => (object)s.Id).ToArray());
        source.SelectedItem = rule.Source;
        speed.Minimum = minimum.Minimum = (decimal)f.Minimum;
        speed.Value = Math.Clamp((decimal)rule.Speed, speed.Minimum, 100);
        minimum.Value = Math.Clamp((decimal)rule.Minimum, minimum.Minimum, 100);
        rpm.Minimum = f.Role == "cpu" ? 200 : 0;
        rpm.Value = Math.Clamp((decimal)rule.TargetRpm, rpm.Minimum, 6000);
        critical.Value = (decimal)rule.Critical;
        feedback.Items.Clear();
        feedback.Items.AddRange(hardware.Sensors.Where(s => s.Type == "Fan" && SensorIdentity.SameController(f.Id, s.Id)).Select(s => (object)s.Id).ToArray());
        feedback.SelectedItem = f.RpmSensor;
        points.Rows.Clear();
        foreach (var p in rule.Points)
            points.Rows.Add(p.Temperature, p.Speed);
    }
}
