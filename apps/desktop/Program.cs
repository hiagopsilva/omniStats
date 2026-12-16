using System.IO.Ports;
using System.Globalization;
using System.Text.Json;
using OmniStats;

if (!OperatingSystem.IsWindows()) { Console.Error.WriteLine("Windows required."); return; }
if (args.Contains("--ports")) { Console.WriteLine(string.Join(Environment.NewLine, SerialPort.GetPortNames())); return; }
if (args.Contains("--gpus")) { foreach (var gpu in GpuNative.List()) Console.WriteLine($"{gpu.Index}: {gpu.Name} ({gpu.VramBytes / 1073741824d:F1} GiB)"); return; }
string? Option(string name) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
var portName = Option("--port");
// Setup uses this helper to show the firmware's software-update screen.
if (args.Contains("--notify-update")) {
    if (portName is null) return;
    try {
        using var updatePort = new SerialPort(portName, 115200) { NewLine = "\n", WriteTimeout = 1000, DtrEnable = false, RtsEnable = false };
        updatePort.Open();
        await Task.Delay(1500);
        updatePort.WriteLine("{\"version\":1,\"status\":\"updating\"}");
        await Task.Delay(250);
    } catch (Exception ex) { Console.Error.WriteLine(ex.Message); Environment.ExitCode = 1; }
    return;
}
var gpuIndex = Option("--gpu");
var adapters = GpuNative.List();
var adapter = gpuIndex is null ? adapters.OrderByDescending(a => a.VramBytes).FirstOrDefault() : adapters.FirstOrDefault(a => a.Index.ToString() == gpuIndex);
if (gpuIndex is not null && adapter is null) { Console.Error.WriteLine("Invalid GPU index. Use --gpus."); return; }
Console.Error.WriteLine($"GPU: {adapter?.Name ?? "unavailable"}; serial: {portName ?? "console only"}");
using var cancel = new CancellationTokenSource();
bool trayMode = args.Contains("--tray");
if (!trayMode) Console.CancelKeyPress += (_, e) => { e.Cancel = true; cancel.Cancel(); };
using var instance = trayMode ? new Mutex(false, @"Local\OmniStats.Desktop") : null;
if (instance is not null) {
    bool acquired;
    try { acquired = instance.WaitOne(0); } catch (AbandonedMutexException) { acquired = true; }
    if (!acquired) return;
}
using var tray = trayMode ? new TrayHost(cancel, portName) : null;
var sensors = new Sensors(adapter);
double Coordinate(string name, double fallback, double limit) {
    var raw = Option(name);
    if (raw is null) return fallback;
    if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) || !double.IsFinite(value) || Math.Abs(value) > limit)
        throw new ArgumentException($"Invalid coordinate: {name}");
    return value;
}
using var weather = new Weather(Coordinate("--lat", -23.55, 90), Coordinate("--lon", -46.63, 180));
var weatherTask = weather.RunAsync(cancel.Token);
var jsonOptions = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
SerialPort? serial = null;
try {
    while (!cancel.IsCancellationRequested) {
        var snapshot = sensors.Read();
        var forecast = weather.Current;
        string json = JsonSerializer.Serialize(new {
            snapshot.Version, snapshot.Time, snapshot.Date, snapshot.Cpu, snapshot.Gpu,
            snapshot.GpuTemp, snapshot.RamUsed, snapshot.RamTotal, snapshot.VramUsed, snapshot.VramTotal,
            WeatherTemp = forecast?.Temp, WeatherMax = forecast?.Max, WeatherMin = forecast?.Min,
            WeatherCode = forecast?.Code, Weekday = new[] {"DOM", "SEG", "TER", "QUA", "QUI", "SEX", "SAB"}[(int)DateTime.Now.DayOfWeek]
        }, jsonOptions);
        Console.WriteLine(json);
        if (portName is not null) {
            try {
                if (serial is null || !serial.IsOpen) {
                    serial?.Dispose();
                    serial = new SerialPort(portName, 115200) { NewLine = "\n", WriteTimeout = 500, DtrEnable = false, RtsEnable = false };
                    serial.Open();
                    await Task.Delay(1500, cancel.Token);
                }
                serial.WriteLine(json);
                tray?.SetConnected(true);
            } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or TimeoutException or ArgumentException) {
                Console.Error.WriteLine($"Serial: {ex.Message}; retrying"); serial?.Dispose(); serial = null; tray?.SetConnected(false);
            }
        }
        await Task.Delay(1000, cancel.Token);
    }
 } catch (OperationCanceledException) {} finally {
    cancel.Cancel();
    await weatherTask;
    if (tray?.PendingInstaller is not null && serial?.IsOpen == true) {
        try { serial.WriteLine("{\"version\":1,\"status\":\"updating\"}"); } catch (Exception) { }
    }
    serial?.Dispose();
}
if (tray?.PendingInstaller is string installer) {
    tray.Dispose();
    instance?.Dispose();
    try { ReleaseUpdater.Launch(installer); }
    catch (Exception ex) { System.Windows.Forms.MessageBox.Show("Instalador salvo em " + installer + "\n" + ex.Message, "OmniStats"); }
}
