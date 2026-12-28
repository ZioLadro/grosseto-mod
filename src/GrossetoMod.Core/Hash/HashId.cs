using System.Text;

namespace GrossetoMod.Core.Hash;

public static class HashId
{
    public const string Kind = "grossetomod:hash";
    private const int ReadableLength = 40;

    /// <summary>
    /// The permanent id of the hash made from one variety. Players name their own mixes: the name can hold any
    /// character, and in another save the same name can have other effects. The digest tells them apart.
    /// </summary>
    public static string For(string weedId, IEnumerable<string> effectIds)
    {
        var id = weedId.Trim().ToLowerInvariant();
        var readable = new string(id.Where(c => c is >= 'a' and <= 'z' or >= '0' and <= '9').Take(ReadableLength).ToArray());
        var effects = effectIds.Select(e => e.Trim().ToLowerInvariant()).OrderBy(e => e, StringComparer.Ordinal);
        return $"{Kind}/{(readable.Length == 0 ? "mix" : readable)}-{Digest(id + "|" + string.Join(",", effects)):x8}";
    }

    /// <summary>FNV-1a. GetHashCode changes at every start of the game.</summary>
    private static uint Digest(string text)
    {
        var digest = 2166136261u;
        foreach (var b in Encoding.UTF8.GetBytes(text)) digest = unchecked((digest ^ b) * 16777619u);
        return digest;
    }
}
