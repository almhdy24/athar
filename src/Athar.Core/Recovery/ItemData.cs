using Athar.Core.IO;
using Athar.Core.Model;
using Athar.Core.Ntfs;

namespace Athar.Core.Recovery;

public static class ItemData
{
    /// <summary>Reads up to <paramref name="maxBytes"/> of a file's content (for previews). Null if the item is larger.</summary>
    public static byte[]? ReadAll(IBlockSource source, RecoverableItem item, long maxBytes)
    {
        if (item.Size > maxBytes) return null;
        if (item.ResidentData != null) return item.ResidentData.AsSpan(0, (int)Math.Min(item.ResidentData.Length, item.Size)).ToArray();

        var map = new ExtentMap(item.Extents);
        byte[] buf = new byte[item.Size];
        int got = map.Read(source, 0, buf);
        if (got < buf.Length) buf.AsSpan(got).Clear();
        if (item.InitializedSize < buf.Length) buf.AsSpan((int)Math.Max(0, item.InitializedSize)).Clear();
        return buf;
    }
}
