using System.Buffers.Binary;

namespace ServiceLib.Handler;

/// <summary>
/// Outgoing traffic is blocked by the Windows Filtering Platform while this object lives, except for the
/// given programs, this computer, the local network and the TUN adapter. The rules belong to a dynamic
/// session: Windows removes them when the process ends, however it ends, so the internet cannot stay broken.
/// Needs administrator rights.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsKillSwitch : IDisposable
{
    // The filter with the highest weight decides.
    private const byte WeightLoopback = 15;
    private const byte WeightProgram = 14;
    private const byte WeightTunnel = 13;
    private const byte WeightNoDns = 12;
    private const byte WeightLan = 10;
    private const byte WeightBlockAll = 0;

    private const uint ActionBlock = 0x1001;
    private const uint ActionPermit = 0x1002;
    private const uint TypeUInt8 = 1;
    private const uint TypeUInt16 = 2;
    private const uint TypeUInt32 = 3;
    private const uint TypeUInt64 = 4;
    private const uint TypeByteBlob = 12;
    private const uint TypeV4Mask = 0x100;
    private const uint TypeV6Mask = 0x101;
    private const uint MatchEqual = 0;
    private const uint MatchFlagsAllSet = 6;

    private static readonly Guid _layerV4 = new("c38d57d1-05a7-4c33-904f-7fbceee60e82");
    private static readonly Guid _layerV6 = new("4a72393b-319f-44bc-84c3-ba54dcb3b6b4");
    private static readonly Guid _fieldProgram = new("d78e1e87-8644-4ea5-9437-d809ecefc971");
    private static readonly Guid _fieldRemoteAddress = new("b235ae9a-1d64-49b8-a44c-5ff3d9095045");
    private static readonly Guid _fieldLocalInterface = new("4cd62a49-59c3-4969-b7f3-bda5d32890a4");
    private static readonly Guid _fieldRemotePort = new("c35a604d-d22b-4e1a-91b4-68f674ee674b");
    private static readonly Guid _fieldFlags = new("632ce23b-5167-435c-86d7-e903684aa80c");

    private static readonly string[] _localNetworks =
    [
        "10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16", "169.254.0.0/16", "224.0.0.0/4", "255.255.255.255/32",
        "fe80::/10", "fc00::/7", "ff00::/8"
    ];

    private readonly Guid _subLayer = Guid.NewGuid();
    private readonly List<ulong> _tunnelFilters = [];
    private readonly List<ulong> _dnsFilters = [];
    private readonly List<nint> _memory = [];
    private readonly List<nint> _blobs = [];
    private nint _engine;

    private WindowsKillSwitch()
    {
    }

    /// <exception cref="Win32Exception">Windows refused, for example without administrator rights.</exception>
    public static WindowsKillSwitch Open(IEnumerable<string> allowedPrograms)
    {
        var result = new WindowsKillSwitch();
        try
        {
            result.Start(allowedPrograms);
            return result;
        }
        catch
        {
            result.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Lets the traffic into these adapters and no longer into the ones given before.
    /// </summary>
    public void AllowAdapters(IEnumerable<string> names)
    {
        Change(() =>
        {
            Remove(_tunnelFilters);
            foreach (var name in names)
            {
                if (ConvertInterfaceAliasToLuid(name, out var luid) == 0)
                {
                    var pointer = Allocate(sizeof(ulong));
                    Marshal.WriteInt64(pointer, unchecked((long)luid));
                    _tunnelFilters.AddRange(AddBoth(ActionPermit, WeightTunnel,
                        new Condition(_fieldLocalInterface, MatchEqual, TypeUInt64, pointer)));
                }
            }
        });
    }

    /// <summary>
    /// Finding the address of the server needs the DNS service of Windows, which is closed otherwise.
    /// </summary>
    public void AllowDns(bool allow)
    {
        if (allow == _dnsFilters.Count > 0)
        {
            return;
        }
        Change(() =>
        {
            Remove(_dnsFilters);
            if (allow)
            {
                _dnsFilters.AddRange(AddBoth(ActionPermit, WeightTunnel, Port(53)));
            }
        });
    }

    public void Dispose()
    {
        if (_engine != 0)
        {
            // Ends the dynamic session and with it every filter
            _ = FwpmEngineClose0(_engine);
            _engine = 0;
        }
        FreeMemory();
    }

    private void Start(IEnumerable<string> allowedPrograms)
    {
        var session = new Session { Flags = 1 };
        Check(FwpmEngineOpen0(null, 10, 0, ref session, out _engine));
        Change(() =>
        {
            var name = new DisplayData { Name = CopyText("gorbeNG kill switch") };
            var subLayer = new SubLayer { Key = _subLayer, Display = name, Weight = ushort.MaxValue };
            Check(FwpmSubLayerAdd0(_engine, ref subLayer, 0));

            AddBoth(ActionBlock, WeightBlockAll);
            AddBoth(ActionPermit, WeightLoopback, new Condition(_fieldFlags, MatchFlagsAllSet, TypeUInt32, 1));
            foreach (var program in allowedPrograms.Where(File.Exists).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                Check(FwpmGetAppIdFromFileName0(program, out var id));
                _blobs.Add(id);
                AddBoth(ActionPermit, WeightProgram, new Condition(_fieldProgram, MatchEqual, TypeByteBlob, id));
            }
            // A router would answer DNS requests outside of the tunnel, so the local network is no exception.
            AddBoth(ActionBlock, WeightNoDns, Port(53));
            // Without DHCP the network itself would be lost after a while.
            Add(_layerV4, ActionPermit, WeightLan, Port(67));
            Add(_layerV6, ActionPermit, WeightLan, Port(547));
            foreach (var network in _localNetworks)
            {
                var address = network.Split('/');
                AddNetwork(IPAddress.Parse(address[0]), int.Parse(address[1]));
            }
        });
    }

    private void AddNetwork(IPAddress address, int prefix)
    {
        var bytes = address.GetAddressBytes();
        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            var range = new V4Range { Address = BinaryPrimitives.ReadUInt32BigEndian(bytes), Mask = uint.MaxValue << (32 - prefix) };
            Add(_layerV4, ActionPermit, WeightLan, new Condition(_fieldRemoteAddress, MatchEqual, TypeV4Mask, Copy(range)));
        }
        else
        {
            var range = new V6Range { Address = bytes, Prefix = (byte)prefix };
            Add(_layerV6, ActionPermit, WeightLan, new Condition(_fieldRemoteAddress, MatchEqual, TypeV6Mask, Copy(range)));
        }
    }

    private static Condition Port(ushort port)
    {
        return new Condition(_fieldRemotePort, MatchEqual, TypeUInt16, port);
    }

    private ulong[] AddBoth(uint action, byte weight, params Condition[] conditions)
    {
        return [Add(_layerV4, action, weight, conditions), Add(_layerV6, action, weight, conditions)];
    }

    private ulong Add(Guid layer, uint action, byte weight, params Condition[] conditions)
    {
        nint list = 0;
        if (conditions.Length > 0)
        {
            var size = Marshal.SizeOf<Condition>();
            list = Allocate(size * conditions.Length);
            for (var i = 0; i < conditions.Length; i++)
            {
                Marshal.StructureToPtr(conditions[i], list + (i * size), false);
            }
        }
        var filter = new Filter
        {
            Display = new DisplayData { Name = CopyText("gorbeNG kill switch") },
            Layer = layer,
            SubLayer = _subLayer,
            Weight = new Value { Type = TypeUInt8, Data = weight },
            ConditionCount = (uint)conditions.Length,
            Conditions = list,
            Action = action
        };
        Check(FwpmFilterAdd0(_engine, ref filter, 0, out var id));
        return id;
    }

    private void Remove(List<ulong> filters)
    {
        foreach (var id in filters)
        {
            _ = FwpmFilterDeleteById0(_engine, id);
        }
        filters.Clear();
    }

    /// <summary>
    /// All rules of one change become active at the same moment.
    /// </summary>
    private void Change(Action action)
    {
        Check(FwpmTransactionBegin0(_engine, 0));
        try
        {
            action();
            Check(FwpmTransactionCommit0(_engine));
        }
        catch
        {
            _ = FwpmTransactionAbort0(_engine);
            throw;
        }
        finally
        {
            FreeMemory();
        }
    }

    private static void Check(uint error)
    {
        if (error != 0)
        {
            throw new Win32Exception(unchecked((int)error));
        }
    }

    private nint Allocate(int size)
    {
        var pointer = Marshal.AllocHGlobal(size);
        _memory.Add(pointer);
        return pointer;
    }

    private nint Copy<T>(T value) where T : struct
    {
        var pointer = Allocate(Marshal.SizeOf<T>());
        Marshal.StructureToPtr(value, pointer, false);
        return pointer;
    }

    private nint CopyText(string text)
    {
        var pointer = Marshal.StringToHGlobalUni(text);
        _memory.Add(pointer);
        return pointer;
    }

    private void FreeMemory()
    {
        _memory.ForEach(Marshal.FreeHGlobal);
        _memory.Clear();
        foreach (var blob in _blobs)
        {
            var pointer = blob;
            FwpmFreeMemory0(ref pointer);
        }
        _blobs.Clear();
    }

    #region Native

    [StructLayout(LayoutKind.Sequential)]
    private struct DisplayData
    {
        public nint Name;
        public nint Description;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Session
    {
        public Guid Key;
        public DisplayData Display;
        public uint Flags;
        public uint WaitTimeout;
        public uint ProcessId;
        public nint Sid;
        public nint UserName;
        public int KernelMode;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SubLayer
    {
        public Guid Key;
        public DisplayData Display;
        public uint Flags;
        public nint Provider;
        public uint ProviderDataSize;
        public nint ProviderData;
        public ushort Weight;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Value
    {
        public uint Type;
        public nint Data;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Condition(Guid field, uint match, uint type, nint data)
    {
        public Guid Field = field;
        public uint Match = match;
        public Value Value = new() { Type = type, Data = data };
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct V4Range
    {
        public uint Address;
        public uint Mask;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct V6Range
    {
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)]
        public byte[] Address;
        public byte Prefix;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Filter
    {
        public Guid Key;
        public DisplayData Display;
        public uint Flags;
        public nint Provider;
        public uint ProviderDataSize;
        public nint ProviderData;
        public Guid Layer;
        public Guid SubLayer;
        public Value Weight;
        public uint ConditionCount;
        public nint Conditions;
        public uint Action;
        public Guid ActionFilterType;
        public ulong Context;
        public ulong ContextRest;
        public nint Reserved;
        public ulong Id;
        public Value EffectiveWeight;
    }

    [DllImport("fwpuclnt.dll", CharSet = CharSet.Unicode)]
    private static extern uint FwpmEngineOpen0(string? server, uint authentication, nint identity, ref Session session, out nint engine);

    [DllImport("fwpuclnt.dll")]
    private static extern uint FwpmEngineClose0(nint engine);

    [DllImport("fwpuclnt.dll")]
    private static extern uint FwpmTransactionBegin0(nint engine, uint flags);

    [DllImport("fwpuclnt.dll")]
    private static extern uint FwpmTransactionCommit0(nint engine);

    [DllImport("fwpuclnt.dll")]
    private static extern uint FwpmTransactionAbort0(nint engine);

    [DllImport("fwpuclnt.dll")]
    private static extern uint FwpmSubLayerAdd0(nint engine, ref SubLayer subLayer, nint security);

    [DllImport("fwpuclnt.dll")]
    private static extern uint FwpmFilterAdd0(nint engine, ref Filter filter, nint security, out ulong id);

    [DllImport("fwpuclnt.dll")]
    private static extern uint FwpmFilterDeleteById0(nint engine, ulong id);

    [DllImport("fwpuclnt.dll", CharSet = CharSet.Unicode)]
    private static extern uint FwpmGetAppIdFromFileName0(string fileName, out nint id);

    [DllImport("fwpuclnt.dll")]
    private static extern void FwpmFreeMemory0(ref nint pointer);

    [DllImport("iphlpapi.dll", CharSet = CharSet.Unicode)]
    private static extern uint ConvertInterfaceAliasToLuid(string alias, out ulong luid);

    #endregion Native
}
