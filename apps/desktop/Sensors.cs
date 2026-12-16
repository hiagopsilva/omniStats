using System.Management;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace OmniStats;
record Snapshot(int Version, string Time, string Date, double? Cpu, double? Gpu, double? GpuTemp, double? RamUsed, double? RamTotal, double? VramUsed, double? VramTotal);
sealed class Sensors(GpuAdapter? adapter) {
    const double GiB = 1073741824d;
    (ulong idle, ulong total)? previous;
    static double Round(double value) => Math.Round(value, 1);
    public Snapshot Read() {
        var now = DateTime.Now;
        double? cpu = null, ramUsed = null, ramTotal = null;
        if (GetSystemTimes(out var idle, out var kernel, out var user)) {
            ulong total = kernel.Value + user.Value;
            if (previous is { } p && total > p.total && idle.Value >= p.idle)
                cpu = Round(Math.Clamp(100d * (1d - (double)(idle.Value - p.idle) / (total - p.total)), 0, 100));
            previous = (idle.Value, total);
        }
        var mem = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        if (GlobalMemoryStatusEx(ref mem)) { ramUsed = Round((mem.TotalPhys - mem.AvailPhys) / GiB); ramTotal = Round(mem.TotalPhys / GiB); }
        double? gpu = null, vramUsed = null, vramTotal = null, gpuTemp = null;
        if (adapter is not null) {
            string luid = $"luid_0x{unchecked((uint)adapter.Luid.High):x8}_0x{adapter.Luid.Low:x8}";
            var engines = Query("Win32_PerfFormattedData_GPUPerformanceCounters_GPUEngine", "UtilizationPercentage");
            var groups = engines.Where(x => x.name.Contains(luid, StringComparison.OrdinalIgnoreCase))
                .Select(x => (match: Regex.Match(x.name, @"phys_\d+_eng_\d+", RegexOptions.IgnoreCase), x.value))
                .Where(x => x.match.Success).GroupBy(x => x.match.Value, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.Sum(x => x.value)).ToArray();
            if (groups.Length > 0) gpu = Round(Math.Clamp(groups.Max(), 0, 100));
            var memory = Query("Win32_PerfFormattedData_GPUPerformanceCounters_GPUAdapterMemory", "DedicatedUsage")
                .Where(x => x.name.Contains(luid, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (memory.Length > 0) vramUsed = Round(memory.Sum(x => x.value) / GiB);
            if (adapter.VramBytes > 0) vramTotal = Round(adapter.VramBytes / GiB);
            gpuTemp = GpuNative.Temperature(adapter.Luid);
        }
        return new(1, now.ToString("HH:mm"), now.ToString("dd/MM"), cpu, gpu, gpuTemp, ramUsed, ramTotal, vramUsed, vramTotal);
    }
    static List<(string name, double value)> Query(string cls, string property) {
        var data = new List<(string, double)>();
        try {
            using var search = new ManagementObjectSearcher($"SELECT Name, {property} FROM {cls}");
            search.Options.Timeout = TimeSpan.FromSeconds(2);
            using var result = search.Get();
            foreach (ManagementObject item in result) using (item) {
                if (item["Name"] is string name && item[property] is { } raw) data.Add((name, Convert.ToDouble(raw)));
            }
        } catch (Exception e) when (e is ManagementException or UnauthorizedAccessException or COMException) {
            // Unavailable counters are null, never fabricated values.
        }
        return data;
    }
    [StructLayout(LayoutKind.Sequential)] struct FileTime { public uint Low, High; public readonly ulong Value => ((ulong)High << 32) | Low; }
    [StructLayout(LayoutKind.Sequential)] struct MemoryStatus { public uint Length, Load; public ulong TotalPhys, AvailPhys, TotalPage, AvailPage, TotalVirtual, AvailVirtual, AvailExtended; }
    [DllImport("kernel32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] static extern bool GetSystemTimes(out FileTime idle, out FileTime kernel, out FileTime user);
    [DllImport("kernel32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
}
