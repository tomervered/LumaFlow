using System.Drawing;
using System.Text.Json;
using System.Windows.Forms;
using LumaFlow.Effects;
namespace LumaFlow.Desktop;

public sealed class StudioPanel : UserControl
{
    private readonly LightingService lighting;
    private SceneConfig scene;
    private LayoutConfig layout;
    private readonly ComboBox preset = new() { Width = 180, DropDownStyle = ComboBoxStyle.DropDownList }, section = new() { Width = 100, DropDownStyle = ComboBoxStyle.DropDownList }, items = new() { Width = 230, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly RecordEditor properties = new() { Dock = DockStyle.Fill };
    private readonly NumericUpDown brightness = new() { Maximum = 100, Value = 25, Width = 85 }, motion = new() { Minimum = 1, Maximum = 100, Value = 40, Width = 85 };
    private readonly LedCanvas canvas = new() { Dock = DockStyle.Fill };
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 100 };
    private SceneRenderer? renderer;
    private readonly HashSet<int> selected = [];
    private LedPoint[] points = [];
    private string deviceSignature = "";
    // Stable device keys, not discovery IDs: IDs can change after USB topology changes while this panel is open.
    private string[]? selectedKeys;
    private bool busy;
    private readonly Label targetSummary = new() { AutoSize = true, Anchor = AnchorStyles.Left };
    private readonly Label applyStatus = new() { AutoSize = true, Anchor = AnchorStyles.Left };
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool Active
    {
        set
        {
            timer.Enabled = value && Visible;
            if (value)
                UpdatePreview();
        }
    }
    private static T Clone<T>(T value) => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value))!;
    public StudioPanel(LightingService lighting)
    {
        this.lighting = lighting;
        properties.Devices = () => lighting.Devices;
        properties.Groups = () => layout?.Groups ?? [];
        scene = Clone(lighting.Scene);
        layout = Clone(lighting.Layout);
        selectedKeys = lighting.SelectedKeys;
        brightness.Value = (decimal)Math.Clamp(lighting.Current.Brightness, 0, 100);
        motion.Value = (decimal)Math.Clamp(lighting.Current.Speed, 1, 100);
        var bar = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 4, RowCount = 2, Padding = new(6) };
        bar.ColumnStyles.Add(new(SizeType.Percent, 100));
        for (int i = 0; i < 3; i++)
            bar.ColumnStyles.Add(new(SizeType.AutoSize));
        bar.RowStyles.Add(new(SizeType.AutoSize));
        bar.RowStyles.Add(new(SizeType.AutoSize));
        var actions = new ToolStrip { Dock = DockStyle.Fill, GripStyle = ToolStripGripStyle.Hidden, CanOverflow = true, AutoSize = true };
        var root = new TableLayoutPanel { ColumnCount = 1, RowCount = 3, Padding = new(6) };
        root.ColumnStyles.Add(new(SizeType.Percent, 100));
        root.RowStyles.Add(new(SizeType.AutoSize));
        root.RowStyles.Add(new(SizeType.AutoSize));
        root.RowStyles.Add(new(SizeType.Percent, 100));
        void Button(string text, Func<Task> action)
        {
            async void Run(object? sender, EventArgs e)
            {
                // Ignore repeated clicks while a lighting operation is still running; overlapping
                // Apply/Pause requests could otherwise finish in an order the user did not choose.
                if (busy)
                    return;
                busy = true;
                UseWaitCursor = true;
                try
                {
                    await action();
                    renderer = null;
                }
                catch (Exception error)
                {
                    applyStatus.Text = text + " failed: " + error.Message;
                    MessageBox.Show(error.Message, "Lighting");
                }
                finally
                {
                    busy = false;
                    UseWaitCursor = false;
                }
            }
            int column = text switch
            {
                "Load preset" => 1,
                "Apply scene" => 2,
                "Pause" => 3,
                _ => -1
            };
            if (column >= 0)
            {
                var button = new Button { Text = text, AutoSize = true, Anchor = AnchorStyles.Left | AnchorStyles.Right };
                button.Click += Run;
                bar.Controls.Add(button, column, 0);
            }
            else
            {
                var button = new ToolStripButton(text) { DisplayStyle = ToolStripItemDisplayStyle.Text };
                button.Click += Run;
                actions.Items.Add(button);
            }
        }
        preset.Dock = DockStyle.Fill;
        preset.Margin = new(3, 6, 3, 3);
        bar.Controls.Add(preset, 0, 0);
        preset.Items.AddRange(EffectFields.Presets.Select(p => (object)p.Name).ToArray());
        preset.SelectedIndex = Array.FindIndex(EffectFields.Presets, p => p.Name == scene.Name);
        void LoadPreset()
        {
            if (preset.SelectedIndex < 0)
                return;
            scene = Clone(EffectFields.Presets[preset.SelectedIndex].Scene);
            RefreshItems();
            applyStatus.Text = "Ready: " + scene.Name;
        }
        Button("Load preset", () => { LoadPreset(); return Task.CompletedTask; });
        var levels = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 4, Padding = new(0, 4, 0, 0) };
        levels.ColumnStyles.Add(new(SizeType.AutoSize));
        levels.ColumnStyles.Add(new(SizeType.Percent, 50));
        levels.ColumnStyles.Add(new(SizeType.AutoSize));
        levels.ColumnStyles.Add(new(SizeType.Percent, 50));
        levels.Controls.Add(new Label { Text = "Brightness %", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
        levels.Controls.Add(brightness, 1, 0);
        levels.Controls.Add(new Label { Text = "Motion %", AutoSize = true, Anchor = AnchorStyles.Left }, 2, 0);
        levels.Controls.Add(motion, 3, 0);
        brightness.Dock = motion.Dock = DockStyle.Fill;
        bar.Controls.Add(levels, 0, 1);
        bar.SetColumnSpan(levels, 4);
        bar.RowStyles.Add(new(SizeType.AutoSize));
        bar.RowCount = 3;
        bar.Controls.Add(targetSummary, 0, 2);
        bar.SetColumnSpan(targetSummary, 4);
        bar.SizeChanged += (_, _) => targetSummary.MaximumSize = new(Math.Max(1, bar.ClientSize.Width - bar.Padding.Horizontal - 12), 0);
        async Task Apply(bool enabled)
        {
            StudioRules.Validate(scene);
            StudioRules.Validate(layout);
            LedMapping.CheckOverlap(layout, lighting.Devices);
            if (enabled && !lighting.Devices.Any(d => d.Leds > 0 && IsTarget(d)))
                throw new ArgumentException("Choose an RGB device with configured LEDs in Devices.");
            // One validated service call: a failure keeps the previous live scene instead of leaving lighting paused.
            await lighting.ApplyStudio(new(scene, enabled, (float)brightness.Value, (float)motion.Value, layout), keepTargets: false, selectedKeys);
            applyStatus.Text = (enabled ? "Applied: " : "Saved paused: ") + scene.Name;
        }
        Button("Devices", () =>
        {
            using var dialog = new Form { Text = "Lighting devices", ClientSize = new(420, 300), StartPosition = FormStartPosition.CenterParent };
            var list = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true };
            var devices = lighting.Devices;
            foreach (var device in devices)
                list.Items.Add(device.Name, IsTarget(device));
            var save = new Button { Text = "Use selection", Dock = DockStyle.Bottom, DialogResult = DialogResult.OK };
            dialog.Controls.Add(list);
            dialog.Controls.Add(save);
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                selectedKeys = list.CheckedIndices.Cast<int>().Select(i => devices[i].Key).ToArray();
                UpdateTargets();
                renderer = null;
            }
            return Task.CompletedTask;
        });
        Button("Apply scene", () => Apply(true));
        Button("Save paused", () => Apply(false));
        Button("Pause", async () => { await lighting.Apply(lighting.Current with { Enabled = false }); applyStatus.Text = "Paused: " + scene.Name; });
        Button("Export", () => { using var d = new SaveFileDialog() { Filter = "Scene JSON|*.json", FileName = "LumaFlow-scene.json" }; if (d.ShowDialog() == DialogResult.OK) File.WriteAllText(d.FileName, JsonSerializer.Serialize(new StudioBundle(1, layout, scene), new JsonSerializerOptions() { WriteIndented = true })); return Task.CompletedTask; });
        Button("Import", () => { using var d = new OpenFileDialog() { Filter = "Scene JSON|*.json" }; if (d.ShowDialog() == DialogResult.OK) { var bundle = JsonSerializer.Deserialize<StudioBundle>(File.ReadAllText(d.FileName), new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? throw new ArgumentException("Invalid scene"); StudioRules.Validate(bundle.Scene); StudioRules.Validate(bundle.Layout); scene = bundle.Scene; layout = bundle.Layout; RefreshItems(); } return Task.CompletedTask; });
        Button("LED color", async () => { using var d = new ColorDialog() { FullOpen = true }; if (d.ShowDialog() == DialogResult.OK) await SetColors($"#{d.Color.R:x2}{d.Color.G:x2}{d.Color.B:x2}"); });
        Button("Clear colors", () => SetColors(null));
        Button("Locate LED", async () => { if (selected.Count != 1) throw new ArgumentException("Select one LED on the canvas."); var p = points[selected.Single()]; var device = lighting.Devices.Single(d => d.Key == p.DeviceKey); await lighting.Identify(device.Id, p.Led); });
        Button("Header counts", async () =>
        {
            using var dialog = new Form() { Text = "Physical LED counts", ClientSize = new(500, 420), StartPosition = FormStartPosition.CenterParent, AutoScaleMode = AutoScaleMode.Dpi };
            var flow = new FlowLayoutPanel() { Dock = DockStyle.Fill, AutoScroll = true, FlowDirection = FlowDirection.TopDown };
            var edits = new List<(int Device, int Zone, NumericUpDown Input)>();
            foreach (var device in lighting.Devices)
                foreach (var zone in device.ZoneDetails.Where(z => z.Configurable))
                {
                    flow.Controls.Add(new Label() { Text = device.Name + " · " + zone.Name, AutoSize = true });
                    var input = new NumericUpDown() { Maximum = 500, Value = zone.Count };
                    flow.Controls.Add(input);
                    edits.Add((device.Id, zone.Index, input));
                }
            var save = new Button() { Text = "Pause and save", AutoSize = true, DialogResult = DialogResult.OK };
            flow.Controls.Add(save);
            dialog.Controls.Add(flow);
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                await lighting.Apply(lighting.Current with
                {
                    Enabled = false
                });
                foreach (var device in lighting.Devices.Where(d => edits.Any(e => e.Device == d.Id)))
                {
                    var counts = device.ZoneDetails.Select(z => edits.First(e => e.Device == device.Id && e.Zone == z.Index).Input.Value).Select(v => (int)v).ToArray();
                    await lighting.Configure(device.Id, counts);
                }
                renderer = null;
                applyStatus.Text = "LED counts saved. Lighting is paused; Apply scene to resume.";
            }
        });
        var workspace = new TableLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        var preview = ClassicStyle.Frame("LED layout", canvas);
        var editor = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        editor.ColumnStyles.Add(new(SizeType.Percent, 100));
        editor.RowStyles.Add(new(SizeType.AutoSize));
        editor.RowStyles.Add(new(SizeType.Percent, 100));
        var chooser = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, RowCount = 2 };
        chooser.ColumnStyles.Add(new(SizeType.Percent, 35));
        chooser.ColumnStyles.Add(new(SizeType.Percent, 65));
        chooser.RowStyles.Add(new(SizeType.AutoSize));
        chooser.RowStyles.Add(new(SizeType.AutoSize));
        section.Dock = items.Dock = DockStyle.Fill;
        chooser.Controls.Add(section, 0, 0);
        chooser.Controls.Add(items, 1, 0);
        section.Items.AddRange(["Scene", "Mapping", "Layer"]);
        var add = new Button() { Text = "Add", AutoSize = true };
        var remove = new Button() { Text = "Remove", AutoSize = true };
        add.Dock = remove.Dock = DockStyle.Fill;
        chooser.Controls.Add(add, 0, 1);
        chooser.Controls.Add(remove, 1, 1);
        add.Click += (_, _) => { if (section.Text == "Layer" && scene.Layers.Length < 12) scene = scene with { Layers = [.. scene.Layers, new(Guid.NewGuid().ToString("N"), "wave")] }; else if (section.Text == "Mapping" && lighting.Devices.FirstOrDefault() is { } d && layout.Groups.Length < 128) layout = layout with { Groups = [.. layout.Groups, new(Guid.NewGuid().ToString("N"), "New piece", d.Key)] }; RefreshItems(); };
        remove.Click += (_, _) => { if (items.SelectedIndex < 0) return; if (section.Text == "Layer" && scene.Layers.Length > 1) scene = scene with { Layers = scene.Layers.Where((_, i) => i != items.SelectedIndex).ToArray() }; if (section.Text == "Mapping") layout = layout with { Groups = layout.Groups.Where((_, i) => i != items.SelectedIndex).ToArray() }; RefreshItems(); };
        editor.Controls.Add(chooser, 0, 0);
        editor.Controls.Add(ClassicStyle.Frame("Edit selection", properties), 0, 1);
        bool? stacked = null;
        void Arrange()
        {
            bool next = workspace.Width < LogicalToDeviceUnits(900);
            if (next == stacked)
                return;
            stacked = next;
            workspace.SuspendLayout();
            workspace.Controls.Clear();
            workspace.ColumnStyles.Clear();
            workspace.RowStyles.Clear();
            workspace.ColumnCount = next ? 1 : 2;
            workspace.RowCount = next ? 2 : 1;
            workspace.ColumnStyles.Add(new(SizeType.Percent, next ? 100 : 52));
            if (next)
            {
                workspace.RowStyles.Add(new(SizeType.Percent, 42));
                workspace.RowStyles.Add(new(SizeType.Percent, 58));
            }
            else
            {
                workspace.ColumnStyles.Add(new(SizeType.Percent, 48));
                workspace.RowStyles.Add(new(SizeType.Percent, 100));
            }
            workspace.Controls.Add(preview, 0, 0);
            workspace.Controls.Add(editor, next ? 0 : 1, next ? 1 : 0);
            workspace.ResumeLayout(true);
        }
        workspace.SizeChanged += (_, _) => Arrange();
        Arrange();
        root.Controls.Add(bar, 0, 0);
        root.Controls.Add(actions, 0, 1);
        root.Controls.Add(workspace, 0, 2);
        root.RowStyles.Add(new(SizeType.AutoSize));
        root.RowCount = 4;
        root.Controls.Add(applyStatus, 0, 3);
        applyStatus.Text = "Editing: " + scene.Name;
        Controls.Add(new LayoutViewport(root, new(640, 640)));
        section.SelectedIndexChanged += (_, _) => RefreshItems();
        items.SelectedIndexChanged += (_, _) => properties.SelectedObject = section.Text == "Layer" ? scene.Layers.ElementAtOrDefault(items.SelectedIndex) : section.Text == "Mapping" ? layout.Groups.ElementAtOrDefault(items.SelectedIndex) : scene;
        properties.PropertyValueChanged += (_, _) => renderer = null;
        section.SelectedIndex = 0;
        canvas.MouseDown += (_, e) => { if (points.Length == 0) return; var nearest = Enumerable.Range(0, points.Length).MinBy(i => { var pt = canvas.Position(points[i]); return Math.Pow(pt.X - e.X, 2) + Math.Pow(pt.Y - e.Y, 2); }); if ((ModifierKeys & Keys.Control) == 0) selected.Clear(); if (!selected.Add(nearest)) selected.Remove(nearest); canvas.Selected = selected; canvas.Invalidate(); };
        preset.SelectedIndexChanged += (_, _) => LoadPreset();
        UpdateTargets();
        timer.Tick += (_, _) => UpdatePreview();
        VisibleChanged += (_, _) => { if (!Visible) timer.Stop(); };
    }
    private bool IsTarget(LumaFlow.NativeRgb.RgbDevice d) => selectedKeys is null || selectedKeys.Contains(d.Key);
    private void UpdateTargets()
    {
        var devices = lighting.Devices;
        var targets = devices.Where(IsTarget).ToArray();
        // A detected chain with no configured length must not look like a working target.
        targetSummary.Text = devices.Length == 0 ? "No RGB devices detected" : targets.Length == 0 ? "Targets: none — choose Devices" : "Targets: " + string.Join(", ", targets.Select(d => d.Leds > 0 ? d.Name : d.Name + " (LED count not set — use Header counts)"));
    }
    private void RefreshItems()
    {
        renderer = null;
        items.Items.Clear();
        items.Items.AddRange(section.Text == "Layer" ? scene.Layers.Select(l => (object)l.Effect).ToArray() : section.Text == "Mapping" ? layout.Groups.Select(g => (object)g.Name).ToArray() : ["Scene properties"]);
        if (items.Items.Count > 0)
            items.SelectedIndex = 0;
    }
    private async Task SetColors(string? color)
    {
        if (selected.Count == 0)
            throw new ArgumentException("Select LEDs on the canvas; Ctrl selects several.");
        foreach (var group in selected.Select(i => points[i]).GroupBy(p => p.DeviceKey))
            await lighting.SetLedColors(lighting.Devices.Single(d => d.Key == group.Key).Id, group.Select(p => p.Led).ToArray(), color);
    }
    private void UpdatePreview()
    {
        try
        {
            var devices = lighting.Devices;
            var signature = string.Join('|', devices.Select(d => d.Key + ":" + d.Leds));
            if (signature != deviceSignature)
            {
                deviceSignature = signature;
                UpdateTargets();
                renderer = null;
                layout = new(LedMapping.Groups(layout, devices));
                selected.Clear();
                RefreshItems();
            }
            if (renderer is null)
            {
                StudioRules.Validate(scene);
                StudioRules.Validate(layout);
                points = LedMapping.Resolve(layout, devices);
                renderer = new(scene, points, devices.Where(IsTarget).ToArray());
                canvas.Points = points;
            }
            canvas.Colors = renderer.Render(Environment.TickCount64 / 1000d * (double)motion.Value / 40, lighting.InputSnapshot, (float)brightness.Value);
            canvas.Invalidate();
        }
        catch { renderer = null; }
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing)
            timer.Dispose();
        base.Dispose(disposing);
    }
}

public sealed class LedCanvas : Control
{
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public LedPoint[] Points { get; set; } = [];
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Dictionary<string, uint[]> Colors { get; set; } = [];
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public HashSet<int> Selected { get; set; } = [];
    public LedCanvas()
    {
        DoubleBuffered = true;
        BackColor = Color.FromArgb(30, 32, 35);
    }
    public PointF Position(LedPoint p)
    {
        float size = Math.Max(1, Math.Min(ClientSize.Width, ClientSize.Height) - 40);
        return new((ClientSize.Width - size) / 2 + p.X * size, (ClientSize.Height - size) / 2 + p.Y * size);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        for (int i = 0; i < Points.Length; i++)
        {
            var p = Points[i];
            var xy = Position(p);
            uint c = Colors.TryGetValue(p.DeviceKey, out var colors) && p.Led < colors.Length ? colors[p.Led] : 0;
            using var brush = new SolidBrush(Color.FromArgb((int)(c & 255), (int)((c >> 8) & 255), (int)((c >> 16) & 255)));
            e.Graphics.FillEllipse(brush, xy.X - 7, xy.Y - 7, 14, 14);
            e.Graphics.DrawEllipse(Selected.Contains(i) ? Pens.White : Pens.Gray, xy.X - 8, xy.Y - 8, 16, 16);
        }
    }
}
