using System.Drawing;
using System.Windows.Forms;
using QRCoder;
using LumaFlow.Security;
namespace LumaFlow.Desktop;

public static class PhoneDialog
{
    public static void ShowPairing(IWin32Window owner, Settings settings, PairingService pairing)
    {
        if (!settings.LanEnabled)
        {
            MessageBox.Show(owner, "Enable LAN access in setup to connect a phone.", "Phone access");
            return;
        }
        var url = $"http://{DiscoveryService.Hostname}:{settings.Port}/#token={pairing.Ticket()}";
        using var data = QRCodeGenerator.GenerateQrCode(url, QRCodeGenerator.ECCLevel.M);
        using var code = new PngByteQRCode(data);
        using var stream = new MemoryStream(code.GetGraphic(6));
        using var image = Image.FromStream(stream);
        using var dialog = new Form() { Text = "Connect phone", ClientSize = new(470, 520), StartPosition = FormStartPosition.CenterParent, AutoScaleMode = AutoScaleMode.Dpi };
        var picture = new PictureBox() { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, Image = image };
        var link = new TextBox() { Dock = DockStyle.Bottom, ReadOnly = true, Text = url, Height = 45, Multiline = true };
        var note = new Label() { Dock = DockStyle.Top, AutoSize = true, Padding = new(10), Text = "Scan on the same Wi-Fi. This link works once and expires in ten minutes." };
        dialog.Controls.Add(picture);
        dialog.Controls.Add(link);
        dialog.Controls.Add(note);
        dialog.ShowDialog(owner);
    }
}
