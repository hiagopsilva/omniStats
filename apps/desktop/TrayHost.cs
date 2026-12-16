using System.Drawing;
using System.Windows.Forms;

namespace OmniStats;

internal sealed class TrayHost : IDisposable {
    private readonly Thread thread;
    private readonly CancellationTokenSource cancellation;
    private volatile bool connected;
    public TrayHost(CancellationTokenSource cancellation, string? port) {
        this.cancellation = cancellation;
        thread = new Thread(() => {
            using var menu = new ContextMenuStrip();
            var state = new ToolStripMenuItem("Aguardando ESP32") { Enabled = false };
            menu.Items.Add(state);
            menu.Items.Add("Encerrar OmniStats", null, (_, _) => cancellation.Cancel());
            using var iconStream = typeof(TrayHost).Assembly.GetManifestResourceStream("OmniStats.AppIcon");
            using var appIcon = iconStream is null ? (Icon)SystemIcons.Application.Clone() : new Icon(iconStream, SystemInformation.SmallIconSize);
            using var icon = new NotifyIcon {
                Icon = appIcon, Text = "OmniStats", ContextMenuStrip = menu, Visible = true
            };
            using var timer = new System.Windows.Forms.Timer { Interval = 500 };
            timer.Tick += (_, _) => {
                state.Text = connected ? $"ESP32 conectado ({port})" : $"Aguardando ESP32 ({port ?? "--"})";
                if (cancellation.IsCancellationRequested) Application.ExitThread();
            };
            timer.Start();
            Application.Run();
            icon.Visible = false;
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }
    public void SetConnected(bool value) => connected = value;
    public void Dispose() { cancellation.Cancel(); thread.Join(2000); }
}
