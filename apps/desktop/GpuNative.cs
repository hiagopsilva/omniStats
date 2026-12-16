using System.Runtime.InteropServices;
namespace OmniStats;
[StructLayout(LayoutKind.Sequential)] internal struct Luid { public uint Low; public int High; }
internal sealed record GpuAdapter(uint Index, string Name, ulong VramBytes, Luid Luid);
internal static unsafe class GpuNative {
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct AdapterDesc {
        public fixed char Description[128];
        public uint VendorId, DeviceId, SubSysId, Revision;
        public nuint DedicatedVideoMemory, DedicatedSystemMemory, SharedSystemMemory;
        public Luid Luid; public uint Flags;
    }
    [DllImport("dxgi.dll")] static extern int CreateDXGIFactory1(in Guid iid, out nint factory);
    static nint* Vtable(nint obj) => *(nint**)obj;
    static void Release(nint obj) { if (obj != 0) ((delegate* unmanaged[Stdcall]<nint, uint>)Vtable(obj)[2])(obj); }
    public static List<GpuAdapter> List() {
        var result = new List<GpuAdapter>();
        var iid = new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
        if (CreateDXGIFactory1(in iid, out nint factory) < 0 || factory == 0) return result;
        try {
            for (uint i = 0; i < 64; i++) {
                nint adapter = 0;
                int hr = ((delegate* unmanaged[Stdcall]<nint, uint, nint*, int>)Vtable(factory)[12])(factory, i, &adapter);
                if (hr < 0 || adapter == 0) break;
                try {
                    AdapterDesc d = default;
                    if (((delegate* unmanaged[Stdcall]<nint, AdapterDesc*, int>)Vtable(adapter)[10])(adapter, &d) >= 0 && (d.Flags & 2) == 0)
                        result.Add(new(i, new string(d.Description).TrimEnd('\0'), (ulong)d.DedicatedVideoMemory, d.Luid));
                } finally { Release(adapter); }
            }
        } finally { Release(factory); }
        return result;
    }
    [StructLayout(LayoutKind.Sequential)] struct OpenAdapter { public Luid Luid; public uint Handle; }
    [StructLayout(LayoutKind.Sequential)] struct CloseAdapter { public uint Handle; }
    [StructLayout(LayoutKind.Sequential)] struct QueryAdapter { public uint Handle, Type; public nint Data; public uint Size; }
    [StructLayout(LayoutKind.Sequential)] struct PerfData {
        public uint PhysicalAdapterIndex;
        public ulong MemoryFrequency, MaxMemoryFrequency, MaxMemoryFrequencyOC, MemoryBandwidth, PcieBandwidth;
        public uint FanRPM, Power, Temperature; public byte PowerStateOverride;
    }
    [DllImport("gdi32.dll")] static extern int D3DKMTOpenAdapterFromLuid(ref OpenAdapter data);
    [DllImport("gdi32.dll")] static extern int D3DKMTCloseAdapter(ref CloseAdapter data);
    [DllImport("gdi32.dll")] static extern int D3DKMTQueryAdapterInfo(ref QueryAdapter data);
    public static double? Temperature(Luid luid) {
        var open = new OpenAdapter { Luid = luid };
        if (D3DKMTOpenAdapterFromLuid(ref open) != 0) return null;
        try {
            PerfData perf = default;
            var query = new QueryAdapter { Handle = open.Handle, Type = 62, Data = (nint)(&perf), Size = (uint)sizeof(PerfData) };
            if (D3DKMTQueryAdapterInfo(ref query) != 0 || perf.Temperature == 0 || perf.Temperature > 1500) return null;
            return perf.Temperature / 10d;
        } finally { var close = new CloseAdapter { Handle = open.Handle }; D3DKMTCloseAdapter(ref close); }
    }
}
