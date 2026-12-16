using System.Drawing;
using System.Windows.Forms;

namespace OmniStats;

internal sealed class TrayHost : IDisposable {
    private readonly Thread thread;
    private readonly CancellationTokenSource cancellation;
    private volatile bool connected;
    public string? PendingInstaller { get; private set; }
    public TrayHost(CancellationTokenSource cancellation, string? port) {
        this.cancellation = cancellation;
        thread = new Thread(() => {
            using var menu = new ContextMenuStrip();
            var state = new ToolStripMenuItem("Aguardando ESP32") { Enabled = false };
            menu.Items.Add(state);
            var version = new ToolStripMenuItem($"Versão {ReleaseUpdater.CurrentVersion}") { Enabled = false };
            menu.Items.Add(version);
            menu.Items.Add(new ToolStripSeparator());
            var update = new ToolStripMenuItem("Verificar atualizações");
            menu.Items.Add(update);
            menu.Items.Add("Abrir pagina do projeto", null, (_, _) => {
                try {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://github.com/hiagopsilva/omniStats") { UseShellExecute = true });
                } catch (Exception ex) {
                    MessageBox.Show("Nao foi possivel abrir o navegador: " + ex.Message, "OmniStats", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            });
            var exit = new ToolStripMenuItem("Encerrar OmniStats");
            menu.Items.Add(exit);
            exit.Click += (_, _) => cancellation.Cancel();
            update.Click += async (_, _) => {
                update.Enabled = false;
                exit.Enabled = false;
                try {
                    var installer = await ReleaseUpdater.CheckAndDownloadAsync(label => update.Text = label, cancellation.Token);
                    if (installer is not null) { PendingInstaller = installer; cancellation.Cancel(); }
                } catch (OperationCanceledException) { }
                  catch (Exception ex) {
                    MessageBox.Show("Nao foi possivel atualizar: " + ex.Message, "OmniStats", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                } finally {
                    update.Text = "Verificar atualizações"; update.Enabled = true; exit.Enabled = true;
                }
            };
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
