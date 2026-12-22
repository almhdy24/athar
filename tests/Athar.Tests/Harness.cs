using Athar.Core.IO;

namespace Athar.Tests;

/// <summary>Tiny dependency-free test harness (xUnit is not available offline).</summary>
internal static class T
{
    private static readonly List<(string Name, Action Body)> Cases = new();
    public static void Add(string name, Action body) => Cases.Add((name, body));

    public static int Run(string? filter)
    {
        int pass = 0, fail = 0;
        foreach (var (name, body) in Cases)
        {
            if (filter != null && !name.Contains(filter, StringComparison.OrdinalIgnoreCase)) continue;
            try { body(); pass++; Console.WriteLine("  ok   " + name); }
            catch (Exception ex)
            {
                fail++;
                Console.WriteLine("  FAIL " + name + "\n       " + ex.GetType().Name + ": " + ex.Message.Replace("\n", "\n       "));
                if (ex is not AssertException) Console.WriteLine("       " + (ex.StackTrace ?? "").Split('\n').FirstOrDefault()?.Trim());
            }
        }
        Console.WriteLine($"\n{pass} passed, {fail} failed");
        return fail == 0 ? 0 : 1;
    }

    public static void True([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool cond, string? msg = "expected true") { if (!cond) throw new AssertException(msg ?? "expected true"); }
    public static void False(bool cond, string msg = "expected false") { if (cond) throw new AssertException(msg); }
    public static void Eq<TV>(TV expected, TV actual, string? what = null)
    {
        if (!EqualityComparer<TV>.Default.Equals(expected, actual))
            throw new AssertException($"{what ?? "value"}: expected <{expected}> but was <{actual}>");
    }
    public static void Throws<TE>(Action a) where TE : Exception
    {
        try { a(); }
        catch (TE) { return; }
        throw new AssertException($"expected {typeof(TE).Name}");
    }
}

internal sealed class AssertException : Exception { public AssertException(string m) : base(m) { } }

/// <summary>In-memory block source; optional set of "bad" sector ranges that throw IOException like a failing disk.</summary>
internal sealed class MemorySource : BlockSourceBase
{
    private readonly byte[] _data;
    private readonly List<(long Start, long End)> _bad = new();
    public int RawReads;
    public List<long> ReadOffsets { get; } = new();

    public MemorySource(byte[] data, BadRegionLog? log = null) : base(log) => _data = data;
    public override long Length => _data.Length;
    public override string Description => "memory";
    public MemorySource Bad(long start, long end) { _bad.Add((start, end)); return this; }

    protected override int ReadRaw(long offset, Span<byte> buffer)
    {
        RawReads++;
        ReadOffsets.Add(offset);
        long end = offset + buffer.Length;
        foreach (var (s, e) in _bad)
            if (offset < e && end > s) throw new IOException("simulated bad sector");
        if (offset >= _data.Length) return 0;
        int n = (int)Math.Min(buffer.Length, _data.Length - offset);
        _data.AsSpan((int)offset, n).CopyTo(buffer);
        return n;
    }
}
