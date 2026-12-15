using System.Buffers.Binary;
using System.Globalization;
using System.Text;

namespace HeatBar.OpenRgb;

public readonly record struct RgbColor(byte R, byte G, byte B)
{
    public static RgbColor Parse(string hex)
    {
        var s = hex.Trim().TrimStart('#');
        if (s.Length != 6 || !uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v))
            throw new FormatException($"'{hex}' is not a color. Use six hex digits, like FF0000.");
        return new RgbColor((byte)(v >> 16), (byte)(v >> 8), (byte)v);
    }

    public static RgbColor Lerp(RgbColor a, RgbColor b, double t)
    {
        t = Math.Clamp(t, 0, 1);
        return new RgbColor(
            (byte)Math.Round(a.R + (b.R - a.R) * t),
            (byte)Math.Round(a.G + (b.G - a.G) * t),
            (byte)Math.Round(a.B + (b.B - a.B) * t));
    }

    /// <summary>The same color at <paramref name="factor"/> (0..1) of its brightness.</summary>
    public RgbColor Scale(double factor)
    {
        factor = Math.Clamp(factor, 0, 1);
        return new RgbColor((byte)Math.Round(R * factor), (byte)Math.Round(G * factor), (byte)Math.Round(B * factor));
    }

    public override string ToString() => $"{R:X2}{G:X2}{B:X2}";
}

public sealed record OpenRgbZone(string Name, int Type, int StartLed, int LedCount);

public sealed record OpenRgbMode(string Name, int Value, uint Flags);

public sealed class OpenRgbDevice
{
    public int Index { get; init; }
    public int Type { get; init; }
    public string Name { get; init; } = "";
    public string Vendor { get; init; } = "";
    public string Description { get; init; } = "";
    public string Version { get; init; } = "";
    public string Serial { get; init; } = "";
    public string Location { get; init; } = "";
    public int ActiveMode { get; init; }
    public List<OpenRgbMode> Modes { get; init; } = [];
    public List<OpenRgbZone> Zones { get; init; } = [];
    public List<string> LedNames { get; init; } = [];
    public List<RgbColor> Colors { get; init; } = [];

    public int LedCount => LedNames.Count;

    public static OpenRgbDevice Parse(int index, byte[] data, uint protocol)
    {
        var r = new PacketReader(data);
        r.U32(); // data size
        var type = r.I32();
        var name = r.String();
        var vendor = protocol >= 1 ? r.String() : "";
        var description = r.String();
        var version = r.String();
        var serial = r.String();
        var location = r.String();

        var modeCount = r.U16();
        var activeMode = r.I32();
        var modes = new List<OpenRgbMode>(modeCount);
        for (var i = 0; i < modeCount; i++)
        {
            var mName = r.String();
            var mValue = r.I32();
            var mFlags = r.U32();
            r.U32(); r.U32();                       // speed min/max
            if (protocol >= 3) { r.U32(); r.U32(); } // brightness min/max
            r.U32(); r.U32();                       // colors min/max
            r.U32();                                // speed
            if (protocol >= 3) r.U32();             // brightness
            r.U32();                                // direction
            r.U32();                                // color mode
            var nColors = r.U16();
            r.Skip(4 * nColors);
            modes.Add(new OpenRgbMode(mName, mValue, mFlags));
        }

        var zoneCount = r.U16();
        var zones = new List<OpenRgbZone>(zoneCount);
        var start = 0;
        for (var i = 0; i < zoneCount; i++)
        {
            var zName = r.String();
            var zType = r.I32();
            r.U32(); r.U32();       // leds min/max
            var zCount = (int)r.U32();
            var matrixLen = r.U16();
            r.Skip(matrixLen);
            if (protocol >= 4)
            {
                var segCount = r.U16();
                for (var s = 0; s < segCount; s++) { r.String(); r.I32(); r.U32(); r.U32(); }
            }
            zones.Add(new OpenRgbZone(zName, zType, start, zCount));
            start += zCount;
        }

        var ledCount = r.U16();
        var leds = new List<string>(ledCount);
        for (var i = 0; i < ledCount; i++) { leds.Add(r.String()); r.U32(); }

        var colorCount = r.U16();
        var colors = new List<RgbColor>(colorCount);
        for (var i = 0; i < colorCount; i++)
        {
            var c = r.Bytes(4);
            colors.Add(new RgbColor(c[0], c[1], c[2]));
        }

        return new OpenRgbDevice
        {
            Index = index, Type = type, Name = name, Vendor = vendor, Description = description,
            Version = version, Serial = serial, Location = location, ActiveMode = activeMode,
            Modes = modes, Zones = zones, LedNames = leds, Colors = colors,
        };
    }

    public override string ToString() => $"#{Index} \"{Name}\" ({LedCount} LEDs, location \"{Location}\")";
}

internal ref struct PacketReader(ReadOnlySpan<byte> data)
{
    private readonly ReadOnlySpan<byte> _data = data;
    private int _pos;

    public ushort U16() { var v = BinaryPrimitives.ReadUInt16LittleEndian(_data[_pos..]); _pos += 2; return v; }
    public uint U32() { var v = BinaryPrimitives.ReadUInt32LittleEndian(_data[_pos..]); _pos += 4; return v; }
    public int I32() { var v = BinaryPrimitives.ReadInt32LittleEndian(_data[_pos..]); _pos += 4; return v; }
    public void Skip(int n) => _pos += n;
    public ReadOnlySpan<byte> Bytes(int n) { var s = _data.Slice(_pos, n); _pos += n; return s; }

    /// <summary>OpenRGB strings: u16 length (including the terminating NUL), then the bytes.</summary>
    public string String()
    {
        var len = U16();
        var bytes = Bytes(len);
        if (len > 0 && bytes[^1] == 0) bytes = bytes[..^1];
        return Encoding.UTF8.GetString(bytes);
    }
}
