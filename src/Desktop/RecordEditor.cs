using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using LumaFlow.Effects;
using LumaFlow.NativeRgb;
namespace LumaFlow.Desktop;

/// <summary>Edits cloned scene records with labelled native controls rather than a developer property grid.</summary>
public sealed class RecordEditor : UserControl
{
    public Func<RgbDevice[]> Devices = () => [];
    public Func<MapGroup[]> Groups = () => [];
    public event EventHandler? PropertyValueChanged;
    private object? selected;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public object? SelectedObject
    {
        get => selected; set
        {
            selected = value;
            Render();
        }
    }
    private sealed record Choice(string Value, string Name)
    {
        public override string ToString() => Name;
    }
    private void Render()
    {
        SuspendLayout();
        foreach (Control c in Controls.Cast<Control>().ToArray())
            c.Dispose();
        Controls.Clear();
        AutoScroll = true;
        if (selected is null)
        {
            ResumeLayout();
            return;
        }
        var target = selected;
        var table = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, Padding = new(8) };
        table.ColumnStyles.Add(new(SizeType.AutoSize));
        table.ColumnStyles.Add(new(SizeType.Percent,100));
        foreach (PropertyDescriptor p in TypeDescriptor.GetProperties(target))
        {
            if (p.Name is "Id" or "Layers")
                continue;
            var effect = target as EffectLayer;
            if (effect is not null && (p.Name is "AudioGain" or "AudioResponse" or "BassGain" or "MidGain" or "TrebleGain") && effect.Effect is not ("audio" or "spectrum"))
                continue;
            var value = p.GetValue(target);
            string title = System.Text.RegularExpressions.Regex.Replace(p.Name, "([a-z])([A-Z])", "$1 $2");
            title = p.Name switch
            {
                "Color2" => "Second color",
                "DeviceKey" => "Device",
                "GroupId" => "Apply to",
                "AudioGain" => "Audio sensitivity",
                "Space" => "Coordinates",
                _ => title
            };
            Control editor;
            void Set(object? next)
            {
                try
                {
                    p.SetValue(target, next);
                    PropertyValueChanged?.Invoke(this, EventArgs.Empty);
                    if (p.Name == "Effect")
                        BeginInvoke(() => { if (ReferenceEquals(selected, target)) Render(); });
                }
                catch (Exception ex) { MessageBox.Show(ex.Message, "Invalid value"); }
            }
            Choice[]? choices = p.Name switch
            {
                "Effect" => EffectFields.Catalog.Select(e => new Choice(e.Id, e.Name)).ToArray(),
                "DeviceKey" => Devices().Select(d => new Choice(d.Key, d.Name)).ToArray(),
                "GroupId" => new[] { new Choice("", "Every mapped LED") }.Concat(Groups().Select(g => new Choice(g.Id, g.Name))).ToArray(),
                "Shape" => new[] { "line", "ring", "fan", "grid", "point" }.Select(s => new Choice(s, s == "fan" ? "Fan ring" : s)).ToArray(),
                "Blend" => new[] { "replace", "add", "screen", "multiply", "max" }.Select(s => new Choice(s, s)).ToArray(),
                "Space" => [new("layout", "Canvas positions"), new("path", "LED order"), new("radial", "Distance from center")],
                "AudioResponse" => [new("level", "Band level"), new("changes", "Changes in each band"), new("hybrid", "Level + changes")],
                _ => null
            };
            if (choices is not null)
            {
                var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
                combo.Items.AddRange(choices);
                combo.SelectedItem = choices.FirstOrDefault(c => c.Value == (value?.ToString() ?? ""));
                combo.SelectedIndexChanged += (_, _) => { if (combo.SelectedItem is Choice choice) Set(choice.Value.Length == 0 && p.Name == "GroupId" ? null : choice.Value); };
                editor = combo;
            }
            else if (p.PropertyType == typeof(bool))
            {
                var check = new CheckBox { Checked = (bool)(value ?? false), Dock = DockStyle.Fill };
                check.CheckedChanged += (_, _) => Set(check.Checked);
                editor = check;
            }
            else if (p.PropertyType == typeof(float) || p.PropertyType == typeof(int))
            {
                var (min, max) = p.Name switch
                {
                    "X" or "Y" or "Density" => (0m, 1m),
                    "Width" => target is EffectLayer ? (.005m, 1m) : target is CaptureRegion ? (.01m, 1m) : (0m, 2m),
                    "Height" => target is CaptureRegion ? (.01m, 1m) : (0m, 2m),
                    "Opacity" => (0m, 100m),
                    "Speed" => (0m, 8m),
                    "Scale" => (.1m, 20m),
                    "AudioGain" => (.1m, 8m),
                    "BassGain" or "MidGain" or "TrebleGain" => (0m, 8m),
                    "Smoothing" => (0m, 2000m),
                    "Gamma" => (.5m, 3m),
                    "Monitor" => (0m, 31m),
                    "Zone" => (0m, 1024m),
                    "Count" or "Start" => (0m, 100000m),
                    "Columns" => (1m, 1000m),
                    _ => (-3600m, 3600m)
                };
                var number = new NumericUpDown { Dock = DockStyle.Fill, DecimalPlaces = p.PropertyType == typeof(int) ? 0 : 3, Minimum = min, Maximum = max, Increment = max <= 20 ? .05m : 1 };
                number.Value = Math.Clamp(Convert.ToDecimal(value), number.Minimum, number.Maximum);
                number.ValueChanged += (_, _) => Set(p.PropertyType == typeof(int) ? (object)(int)number.Value : (float)number.Value);
                editor = number;
            }
            else if (p.Name is "Color" or "Color2")
            {
                var button = new Button { Text = value?.ToString(), Dock = DockStyle.Fill };
                button.Click += (_, _) => { using var dialog = new ColorDialog { FullOpen = true, Color = ColorTranslator.FromHtml(button.Text ?? "#ffffff") }; if (dialog.ShowDialog(this) == DialogResult.OK) { button.Text = $"#{dialog.Color.R:x2}{dialog.Color.G:x2}{dialog.Color.B:x2}"; Set(button.Text); } };
                editor = button;
            }
            else if (p.PropertyType == typeof(CaptureRegion))
            {
                var region = (CaptureRegion?)value ?? new();
                if (value is null)
                    p.SetValue(target, region);
                var nested = new RecordEditor { AutoSize = true, Dock = DockStyle.Top, SelectedObject = region };
                nested.PropertyValueChanged += (_, _) => PropertyValueChanged?.Invoke(this, EventArgs.Empty);
                editor = nested;
            }
            else if (p.PropertyType == typeof(string))
            {
                var text = new TextBox { Text = value?.ToString() ?? "", Dock = DockStyle.Fill };
                text.TextChanged += (_, _) => Set(text.Text);
                editor = text;
            }
            else
                continue;
            var row = table.RowCount++;
            table.RowStyles.Add(new(SizeType.AutoSize));
            table.Controls.Add(new Label { Text = title, AutoSize = true, Anchor=AnchorStyles.Left, Margin = new(2, 7, 8, 7) }, 0, row);
            editor.Margin = new(3, 4, 3, 4);
            if(editor is RecordEditor) {
                table.SetColumnSpan(table.GetControlFromPosition(0,row)!,2);
                row=table.RowCount++;table.RowStyles.Add(new(SizeType.AutoSize));
                table.Controls.Add(editor,0,row);table.SetColumnSpan(editor,2);
            } else table.Controls.Add(editor,1,row);
        }
        Controls.Add(table);
        ClassicStyle.Apply(this);
        ResumeLayout(true);
    }
}
