using System.Drawing;
using System.Windows.Forms;
using LumaFlow;
using LumaFlow.Desktop;
using LumaFlow.Security;
using Microsoft.Extensions.Hosting;

static class NativeLayoutTests
{
    public static void Run()
    {
        Exception? failure = null;
        var thread = new Thread(() => { try { Verify(); } catch (Exception e) { failure = e; } });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start(); thread.Join();
        if (failure is not null) throw failure;
    }
    private static void Verify()
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        var settings = new Settings { Lighting=new Lighting(Brightness:13,Speed:77) };
        using var hardware = new HardwareService(settings);
        using var lighting = new LightingService(settings, hardware);
        using var window = new MainWindow(hardware, lighting, settings, new PairingService(settings), new Lifetime());
        window.Show();
        Console.WriteLine($"Native DPI={window.DeviceDpi}, scale={window.AutoScaleDimensions}, initial client={window.ClientSize}");
        var tabs = window.Controls.OfType<TabControl>().Single();
        tabs.SelectedTab=tabs.TabPages.Cast<TabPage>().Single(p=>p.Text=="Lighting");Application.DoEvents();
        var studio=Descendants(window).OfType<StudioPanel>().Single();
        var preset=Descendants(studio).OfType<ComboBox>().Single(c=>c.Items.Cast<object>().Any(i=>i.ToString()=="Path chase"));
        preset.SelectedItem="Path chase";Application.DoEvents();
        var editing=Descendants(studio).OfType<RecordEditor>().First().SelectedObject as LumaFlow.Effects.SceneConfig;
        if(editing?.Name!="Path chase"||editing.Layers[0].Effect!="chase")throw new Exception("Preset selection failed to load the scene used by Apply");
        var levels=Descendants(studio).OfType<NumericUpDown>().ToArray();
        if(levels[0].Value!=13||levels[1].Value!=77)throw new Exception("Native levels do not match the live lighting settings");
        Console.WriteLine("PASS: native preset selection loads Apply draft; brightness and speed match live settings");
        foreach (var size in new[] { new Size(740,500), new Size(900,600), new Size(1180,800), new Size(1600,1000), new Size(740,500) })
        {
            window.ClientSize=window.LogicalToDeviceUnits(size);
            foreach(TabPage page in tabs.TabPages)
            {
                tabs.SelectedTab=page;
                Application.DoEvents();
                foreach(var grid in Descendants(page).OfType<TableLayoutPanel>())
                {
                    grid.PerformLayout();
                    var children=grid.Controls.Cast<Control>().Where(c=>c.Visible).ToArray();
                    foreach(var c in children)
                    {
                        if(c.Left<0 || c.Top<0 || c.Right>grid.ClientSize.Width+1 || c.Bottom>grid.ClientSize.Height+1)
                            throw new Exception($"{page.Text} {size}: {c.GetType().Name} '{c.Text}' escapes {grid.ClientSize}: {c.Bounds}");
                    }
                    for(int i=0;i<children.Length;i++)for(int j=i+1;j<children.Length;j++)
                        if(children[i].Bounds.IntersectsWith(children[j].Bounds))throw new Exception($"{page.Text}: overlapping {children[i].Text} / {children[j].Text}");
                }
                foreach(var label in Descendants(page).OfType<Label>().Where(l=>l.Visible&&l.AutoSize))
                {
                    var preferred=label.GetPreferredSize(new Size(label.Width,0));
                    if(label.Height<preferred.Height)throw new Exception($"Clipped label: {label.Text}");
                }
                if(page.Text=="Lighting") {
                    var record=Descendants(page).OfType<RecordEditor>().First();
                    record.SelectedObject=new LumaFlow.Effects.EffectLayer("fixture","spectrum");Application.DoEvents();
                    foreach(var label in Descendants(record).OfType<Label>())
                        if(label.Width<label.PreferredSize.Width||label.Height<label.PreferredSize.Height)throw new Exception($"Clipped runtime editor text: {label.Text}");
                    record.SelectedObject=settings.Scene;Application.DoEvents();
                }
                Console.WriteLine($"PASS: {page.Text} at {size.Width}×{size.Height}: contained controls, no table overlaps, readable labels");
            }
        }
        window.ExitDesktop();
        Console.WriteLine("Native layout matrix passed. Hardware services were never started.");
    }
    private static IEnumerable<Control> Descendants(Control root)
    {
        foreach(Control c in root.Controls){yield return c;foreach(var child in Descendants(c))yield return child;}
    }
    private sealed class Lifetime:IHostApplicationLifetime
    {
        public CancellationToken ApplicationStarted=>CancellationToken.None;
        public CancellationToken ApplicationStopping=>CancellationToken.None;
        public CancellationToken ApplicationStopped=>CancellationToken.None;
        public void StopApplication() { }
    }
}
