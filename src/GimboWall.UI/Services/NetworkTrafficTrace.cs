using System.Buffers.Binary;
using System.Runtime.InteropServices;
using GimboWall.Common.Geo;

namespace GimboWall.UI.Services;

/// <summary>Network bytes per process from Windows' own trace (Microsoft-Windows-Kernel-Network, as in Resource Monitor).
/// The I/O counters of a process miss them: most programs receive through calls counted as "other", and reads are mostly disk.</summary>
internal sealed class NetworkTrafficTrace : IDisposable
{
    private const string SessionName = "GimboWall-Traffic";
    private static readonly Guid KernelNetwork = new("7DD42A49-5329-4832-8DFD-43D979153A88");
    private const ulong Ipv4AndIpv6 = 0x30;

    private readonly object _lock = new();
    private Dictionary<int, (long Down, long Up, long InternetUp)> _bytes = new(), _taken = new();
    private readonly Action<int> _onFirstBytes;
    private readonly EventRecordCallback _onEvent; // held here: Windows calls it as long as the trace runs
    private ulong _session;
    private volatile bool _running;

    internal NetworkTrafficTrace(Action<int> onFirstBytes) => (_onEvent, _onFirstBytes) = (OnEvent, onFirstBytes);

    /// <summary>False once the trace ended, also when someone else stopped it.</summary>
    public bool IsRunning => _running;

    /// <param name="onFirstBytes">Called with a process that moved nothing just before, while it most likely still runs.</param>
    /// <returns>Null without admin rights or when Windows refuses the trace.</returns>
    public static NetworkTrafficTrace? TryStart(Action<int> onFirstBytes)
    {
        var trace = new NetworkTrafficTrace(onFirstBytes);
        try
        {
            if (trace.Start()) return trace;
        }
        catch (Exception ex) { App.LogError(nameof(NetworkTrafficTrace), ex); }
        trace.Dispose();
        return null;
    }

    private bool Start()
    {
        var error = StartSession();
        if (error == ErrorAlreadyExists)
        {
            // Left over from a crash: a session outlives its process.
            Control(0, StopSession);
            error = StartSession();
        }
        if (error != 0) return false;
        var provider = KernelNetwork;
        if (EnableTraceEx2(_session, ref provider, 1, 4, Ipv4AndIpv6, 0, 0, IntPtr.Zero) != 0) return false;

        var name = Marshal.StringToHGlobalUni(SessionName);
        ulong consumer;
        try
        {
            var log = new EventTraceLogfile
            {
                LoggerName = name,
                ProcessTraceMode = 0x10000100, // real time, event records
                EventRecordCallback = Marshal.GetFunctionPointerForDelegate(_onEvent)
            };
            consumer = OpenTrace(ref log);
        }
        finally { Marshal.FreeHGlobal(name); }
        if (consumer == ulong.MaxValue) return false;

        _running = true;
        new Thread(() =>
        {
            // Returns when the session is stopped.
            ProcessTrace([consumer], 1, IntPtr.Zero, IntPtr.Zero);
            _running = false;
            CloseTrace(consumer);
            GC.KeepAlive(_onEvent);
        }) { IsBackground = true, Name = SessionName }.Start();
        return true;
    }

    /// <summary>Bytes per process since the last call.</summary>
    public Dictionary<int, (long Down, long Up, long InternetUp)> Take()
    {
        lock (_lock)
        {
            _taken = _bytes;
            _bytes = new();
            return _taken;
        }
    }

    private void OnEvent(IntPtr record)
    {
        try
        {
            var data = Marshal.ReadIntPtr(record, 96);
            var length = (ushort)Marshal.ReadInt16(record, 86);
            if (data == IntPtr.Zero || length < 12) return;
            Span<byte> start = stackalloc byte[40];
            var count = Math.Min((int)length, start.Length);
            for (var i = 0; i < count; i += 4)
                if (i + 4 <= count) BinaryPrimitives.WriteInt32LittleEndian(start[i..], Marshal.ReadInt32(data, i));
            if (!TryRead((ushort)Marshal.ReadInt16(record, 40), start[..(count & ~3)], out var pid, out var down, out var up, out var local)) return;
            Count(pid, down, up, local);
        }
        catch { } // an exception must not reach Windows' calling thread
    }

    internal void Count(int pid, long down, long up, bool local)
    {
        bool first;
        lock (_lock)
        {
            first = !_bytes.TryGetValue(pid, out var sum) && !_taken.ContainsKey(pid);
            _bytes[pid] = (sum.Down + down, sum.Up + up, sum.InternetUp + (local ? 0 : up));
        }
        if (first) _onFirstBytes(pid);
    }

    /// <summary>Reads one event: process, size, then the remote address. Traffic within the PC does not count.</summary>
    /// <param name="local">The other end is in the home network, not on the internet.</param>
    internal static bool TryRead(int id, ReadOnlySpan<byte> data, out int pid, out long down, out long up, out bool local)
    {
        (pid, down, up, local) = (0, 0, 0, false);
        // TCP and UDP, sent and received; each for IPv4 and IPv6.
        var (received, v6) = id switch
        {
            10 or 42 => (false, false),
            11 or 43 => (true, false),
            26 or 58 => (false, true),
            27 or 59 => (true, true),
            _ => (false, (bool?)null)
        };
        if (v6 is null || data.Length < (v6.Value ? 24 : 12)) return false;
        var width = v6.Value ? 16 : 4;
        var remote = data.Slice(8, width);
        var address = new System.Net.IPAddress(remote);
        if (System.Net.IPAddress.IsLoopback(address)) return false;
        // The PC's own network address on both ends, e.g. a media server on the same PC.
        if (data.Length >= 8 + width * 2 && remote.SequenceEqual(data.Slice(8 + width, width))) return false;
        // An IPv6 device at home has a public address: it shares this PC's network part (the first 64 bits).
        local = GeoCountry.IsLocal(address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address)
            || v6.Value && data.Length >= 8 + width * 2 && remote[..8].SequenceEqual(data.Slice(8 + width, 8));
        pid = BinaryPrimitives.ReadInt32LittleEndian(data);
        long size = BinaryPrimitives.ReadUInt32LittleEndian(data[4..]);
        if (received) down = size; else up = size;
        return pid > 0;
    }

    private uint StartSession() => WithProperties(p => StartTrace(out _session, SessionName, p));

    private static uint Control(ulong session, uint code) => WithProperties(p => ControlTrace(session, SessionName, p, code));

    private static uint WithProperties(Func<IntPtr, uint> call)
    {
        const int size = 120, nameBytes = 512;
        var p = Marshal.AllocHGlobal(size + nameBytes);
        try
        {
            Marshal.Copy(new byte[size + nameBytes], 0, p, size + nameBytes);
            Marshal.WriteInt32(p, 0, size + nameBytes);
            Marshal.WriteInt32(p, 40, 1);          // time stamps from the performance counter
            Marshal.WriteInt32(p, 44, 0x00020000); // WNODE_FLAG_TRACED_GUID
            Marshal.WriteInt32(p, 48, 64);         // KB per buffer
            Marshal.WriteInt32(p, 52, 4);
            Marshal.WriteInt32(p, 56, 64);
            Marshal.WriteInt32(p, 64, 0x110);      // real time, no file, flush timer in milliseconds
            Marshal.WriteInt32(p, 68, 200);        // with a whole second, steady downloads read as 0 and then double
            Marshal.WriteInt32(p, 116, size);      // where the name goes
            return call(p);
        }
        finally { Marshal.FreeHGlobal(p); }
    }

    public void Dispose()
    {
        if (_session == 0) return;
        Control(_session, StopSession);
        _session = 0;
    }

    private const uint ErrorAlreadyExists = 183;
    private const uint StopSession = 1;

    private delegate void EventRecordCallback(IntPtr record);

    [StructLayout(LayoutKind.Explicit, Size = 448)]
    private struct EventTraceLogfile
    {
        [FieldOffset(8)] public IntPtr LoggerName;
        [FieldOffset(28)] public uint ProcessTraceMode;
        [FieldOffset(424)] public IntPtr EventRecordCallback;
    }

    [DllImport("advapi32.dll", EntryPoint = "StartTraceW", CharSet = CharSet.Unicode)]
    private static extern uint StartTrace(out ulong session, string name, IntPtr properties);

    [DllImport("advapi32.dll", EntryPoint = "ControlTraceW", CharSet = CharSet.Unicode)]
    private static extern uint ControlTrace(ulong session, string name, IntPtr properties, uint code);

    [DllImport("advapi32.dll")]
    private static extern uint EnableTraceEx2(ulong session, ref Guid provider, uint code, byte level, ulong any, ulong all, uint timeout, IntPtr parameters);

    [DllImport("advapi32.dll", EntryPoint = "OpenTraceW", CharSet = CharSet.Unicode)]
    private static extern ulong OpenTrace(ref EventTraceLogfile logfile);

    [DllImport("advapi32.dll")]
    private static extern uint ProcessTrace(ulong[] handles, uint count, IntPtr start, IntPtr end);

    [DllImport("advapi32.dll")]
    private static extern uint CloseTrace(ulong handle);
}
