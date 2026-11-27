using System.Windows.Forms;
namespace LumaFlow.Desktop;

public sealed class DesktopHost(HardwareService hardware, LightingService lighting, Settings settings, LumaFlow.Security.PairingService pairing, IHostApplicationLifetime lifetime) : IDisposable
{
    private Control? dispatcher;
    private MainWindow? window;
    private int pendingOpen;
    public void Start(bool hidden)
    {
        var thread = new Thread(() =>
        {
            SetThreadDpiAwarenessContext(new IntPtr(-4));
            Application.VisualStyleState = System.Windows.Forms.VisualStyles.VisualStyleState.NoneEnabled;
            Application.SetCompatibleTextRenderingDefault(false);
            using var dispatch = new Control();
            _ = dispatch.Handle;
            dispatcher = dispatch;
            using var context = new ApplicationContext();
            void Open()
            {
                if (window is null || window.IsDisposed)
                    window = new MainWindow(hardware, lighting, settings, pairing, lifetime);
                window.Show();
                window.WindowState = FormWindowState.Normal;
                window.Activate();
            }
            using var menu = new ContextMenuStrip();
            menu.Items.Add("Open LumaFlow", null, (_, _) => Open());
            menu.Items.Add("Restore firmware fans", null, (_, _) => hardware.ReleaseAll());
            menu.Items.Add("Exit", null, (_, _) => lifetime.StopApplication());
            using var tray = new NotifyIcon() { Icon = System.Drawing.SystemIcons.Application, Text = "LumaFlow", Visible = true, ContextMenuStrip = menu };
            tray.DoubleClick += (_, _) => Open();
            dispatch.Tag = (Action)Open;
            using var stop = lifetime.ApplicationStopping.Register(() => { try { dispatch.BeginInvoke(() => { window?.ExitDesktop(); context.ExitThread(); }); } catch (InvalidOperationException) { } });
            if (!hidden || Interlocked.Exchange(ref pendingOpen, 0) != 0)
                Open();
            Application.Run(context);
            window?.Dispose();
            dispatcher = null;
        });
        thread.Name = "LumaFlow desktop";
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }
    public bool Show()
    {
        var dispatch = dispatcher;
        if (dispatch is null)
        {
            Interlocked.Exchange(ref pendingOpen, 1);
            return true;
        }
        if (dispatch.IsDisposed)
            return false;
        dispatch.BeginInvoke((Action)dispatch.Tag!);
        return true;
    }
    public void Dispose()
    {
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
}
