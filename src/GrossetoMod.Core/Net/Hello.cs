using System.Text;
using GrossetoMod.Core.Modules;

namespace GrossetoMod.Core.Net;

/// <summary>
/// First message between two players. Its layout must stay readable by every
/// protocol version, because it is how a mismatch is detected.
/// </summary>
/// <param name="Received">The sender has already received our Hello.</param>
public sealed record Hello(string ModVersion, ModuleId Modules, bool Received)
{
    private const int MaxVersionBytes = 32;

    public byte[] Encode()
    {
        var version = Encoding.UTF8.GetBytes(ModVersion);
        if (version.Length > MaxVersionBytes) throw new InvalidOperationException("Version string too long");
        var data = new byte[4 + version.Length + 2];
        data[0] = (byte)(Received ? 1 : 0);
        data[1] = (byte)((uint)Modules & 0xFF);
        data[2] = (byte)((uint)Modules >> 8 & 0xFF);
        data[3] = (byte)version.Length;
        version.CopyTo(data, 4);
        // Up to 0.42.0 there were sixteen modules: the others come after what those versions read.
        data[^2] = (byte)((uint)Modules >> 16 & 0xFF);
        data[^1] = (byte)((uint)Modules >> 24);
        return data;
    }

    public static bool TryDecode(byte[] data, out Hello? hello)
    {
        hello = null;
        if (data.Length < 4 || data[3] > MaxVersionBytes || data.Length < 4 + data[3]) return false;
        var after = 4 + data[3];
        var more = data.Length >= after + 2 ? (uint)(data[after] | data[after + 1] << 8) : 0u;
        hello = new Hello(
            Encoding.UTF8.GetString(data, 4, data[3]),
            (ModuleId)(data[1] | (uint)data[2] << 8 | more << 16),
            data[0] != 0);
        return true;
    }
}
