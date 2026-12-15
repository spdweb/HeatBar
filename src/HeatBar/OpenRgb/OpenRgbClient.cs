using System.Buffers.Binary;
using System.Net.Sockets;
using System.Text;

namespace HeatBar.OpenRgb;

/// <summary>
/// Minimal client for the OpenRGB SDK network protocol. Implements only what HeatBar needs:
/// device enumeration, direct (custom) mode, per-LED updates and profile loading.
/// Not thread-safe: use it from a single thread.
/// </summary>
public sealed class OpenRgbClient : IDisposable
{
    // Highest protocol version this client can parse. The server answers with its own version,
    // and both sides then use the lower of the two, so newer servers stay compatible.
    public const uint ClientProtocolVersion = 4;

    private static readonly byte[] Magic = "ORGB"u8.ToArray();

    private enum PacketId : uint
    {
        RequestControllerCount = 0,
        RequestControllerData = 1,
        RequestProtocolVersion = 40,
        SetClientName = 50,
        DeviceListUpdated = 100,
        RequestProfileList = 150,
        LoadProfile = 152,
        UpdateLeds = 1050,
        SetCustomMode = 1100,
    }

    private TcpClient? _tcp;
    private NetworkStream? _stream;

    public uint ProtocolVersion { get; private set; }
    public bool IsConnected => _tcp?.Connected == true && _stream != null;

    /// <summary>Set when the server reports that its device list changed. The caller clears it.</summary>
    public bool DeviceListChanged { get; set; }

    public int TimeoutMs { get; set; } = 2000;

    public void Connect(string host, int port, string clientName)
    {
        Dispose();
        var tcp = new TcpClient { NoDelay = true, ReceiveTimeout = TimeoutMs, SendTimeout = TimeoutMs };
        var connect = tcp.ConnectAsync(host, port);
        if (!connect.Wait(TimeoutMs) || !tcp.Connected)
        {
            tcp.Dispose();
            throw new IOException($"Timed out connecting to OpenRGB at {host}:{port}");
        }
        _tcp = tcp;
        _stream = tcp.GetStream();

        // Negotiate protocol version. Very old servers (protocol 0) never answer this request.
        Send(PacketId.RequestProtocolVersion, 0, U32(ClientProtocolVersion));
        try
        {
            var reply = Receive(PacketId.RequestProtocolVersion, 0);
            ProtocolVersion = Math.Min(ClientProtocolVersion, BinaryPrimitives.ReadUInt32LittleEndian(reply));
        }
        catch (IOException)
        {
            Dispose();
            throw new IOException("OpenRGB server did not answer the protocol version request (server too old?)");
        }

        Send(PacketId.SetClientName, 0, CString(clientName));
    }

    public int GetControllerCount()
    {
        Send(PacketId.RequestControllerCount, 0, []);
        return (int)BinaryPrimitives.ReadUInt32LittleEndian(Receive(PacketId.RequestControllerCount, 0));
    }

    public OpenRgbDevice GetController(int index)
    {
        var payload = ProtocolVersion > 0 ? U32(ProtocolVersion) : [];
        Send(PacketId.RequestControllerData, (uint)index, payload);
        var data = Receive(PacketId.RequestControllerData, (uint)index);
        return OpenRgbDevice.Parse(index, data, ProtocolVersion);
    }

    public List<OpenRgbDevice> GetAllControllers()
    {
        var count = GetControllerCount();
        var list = new List<OpenRgbDevice>(count);
        for (var i = 0; i < count; i++) list.Add(GetController(i));
        return list;
    }

    public List<string> GetProfiles()
    {
        Send(PacketId.RequestProfileList, 0, []);
        var data = Receive(PacketId.RequestProfileList, 0);
        var r = new PacketReader(data);
        r.U32(); // data size
        var count = r.U16();
        var list = new List<string>(count);
        for (var i = 0; i < count; i++) list.Add(r.String());
        return list;
    }

    public void LoadProfile(string name) => Send(PacketId.LoadProfile, 0, CString(name));

    /// <summary>Switches the device to its direct/custom mode so per-LED colors can be set.</summary>
    public void SetCustomMode(int deviceIndex) => Send(PacketId.SetCustomMode, (uint)deviceIndex, []);

    public void UpdateLeds(int deviceIndex, IReadOnlyList<RgbColor> colors)
    {
        var size = 4 + 2 + 4 * colors.Count;
        var buf = new byte[size];
        BinaryPrimitives.WriteUInt32LittleEndian(buf, (uint)size);
        BinaryPrimitives.WriteUInt16LittleEndian(buf.AsSpan(4), (ushort)colors.Count);
        for (var i = 0; i < colors.Count; i++)
        {
            var o = 6 + 4 * i;
            buf[o] = colors[i].R;
            buf[o + 1] = colors[i].G;
            buf[o + 2] = colors[i].B;
        }
        Send(PacketId.UpdateLeds, (uint)deviceIndex, buf);
    }

    /// <summary>
    /// Reads and discards any unsolicited packets the server has queued (for example device-list
    /// notifications), so the socket buffer never fills up. Never blocks.
    /// </summary>
    public void DrainNotifications()
    {
        if (_tcp == null || _stream == null) return;
        while (_tcp.Available >= 16)
        {
            var (id, _, payload) = ReadPacket();
            if (id == (uint)PacketId.DeviceListUpdated) DeviceListChanged = true;
            _ = payload;
        }
    }

    private void Send(PacketId id, uint deviceIndex, byte[] payload)
    {
        var stream = _stream ?? throw new IOException("Not connected to OpenRGB");
        var buf = new byte[16 + payload.Length];
        Magic.CopyTo(buf, 0);
        BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(4), deviceIndex);
        BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(8), (uint)id);
        BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(12), (uint)payload.Length);
        payload.CopyTo(buf, 16);
        stream.Write(buf);
    }

    private byte[] Receive(PacketId expected, uint deviceIndex)
    {
        var deadline = Environment.TickCount64 + TimeoutMs;
        while (Environment.TickCount64 < deadline)
        {
            var (id, dev, payload) = ReadPacket();
            if (id == (uint)PacketId.DeviceListUpdated) { DeviceListChanged = true; continue; }
            if (id == (uint)expected && dev == deviceIndex) return payload;
        }
        throw new IOException($"Timed out waiting for OpenRGB reply {expected}");
    }

    private (uint id, uint dev, byte[] payload) ReadPacket()
    {
        var stream = _stream ?? throw new IOException("Not connected to OpenRGB");
        var header = new byte[16];
        stream.ReadExactly(header);
        if (!header.AsSpan(0, 4).SequenceEqual(Magic)) throw new IOException("Bad packet from OpenRGB (magic mismatch)");
        var dev = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(4));
        var id = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(8));
        var size = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(12));
        if (size > 16 * 1024 * 1024) throw new IOException("Bad packet from OpenRGB (size)");
        var payload = new byte[size];
        stream.ReadExactly(payload);
        return (id, dev, payload);
    }

    private static byte[] U32(uint v)
    {
        var b = new byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(b, v);
        return b;
    }

    private static byte[] CString(string s)
    {
        var bytes = Encoding.ASCII.GetBytes(s);
        var b = new byte[bytes.Length + 1];
        bytes.CopyTo(b, 0);
        return b;
    }

    public void Dispose()
    {
        try { _stream?.Dispose(); } catch { /* ignore */ }
        try { _tcp?.Dispose(); } catch { /* ignore */ }
        _stream = null;
        _tcp = null;
    }
}
