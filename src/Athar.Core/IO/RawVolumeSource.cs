using System.Buffers;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;

namespace Athar.Core.IO;

/// <summary>
/// Windows raw volume (\\.\X:) or physical disk (\\.\PhysicalDriveN), opened with GENERIC_READ only.
/// Raw device reads must be sector aligned in offset and length; this class aligns internally so callers can read any range.
/// This is the only class in the product that talks to Win32. It never calls any write API.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class RawVolumeSource : BlockSourceBase
{
    private const uint GenericRead = 0x80000000;
    private const uint FileShareRead = 0x1;
    private const uint FileShareWrite = 0x2;
    private const uint OpenExisting = 3;
    private const uint IoctlDiskGetLengthInfo = 0x0007405C;

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern SafeFileHandle CreateFileW(string fileName, uint access, uint share, IntPtr security,
        uint disposition, uint flags, IntPtr template);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(SafeFileHandle device, uint code, IntPtr inBuffer, uint inSize,
        out long outBuffer, uint outSize, out uint bytesReturned, IntPtr overlapped);

    private readonly SafeFileHandle _handle;
    private readonly long _length;
    private readonly int _sector;
    private readonly string _path;

    /// <param name="devicePath">e.g. \\.\E: or \\.\PhysicalDrive1</param>
    /// <param name="fallbackLength">Used only if the length IOCTL fails (e.g. DriveInfo.TotalSize).</param>
    public RawVolumeSource(string devicePath, long fallbackLength = 0, BadRegionLog? log = null) : base(log)
    {
        _path = devicePath;
        _handle = CreateFileW(devicePath, GenericRead, FileShareRead | FileShareWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
        if (_handle.IsInvalid)
        {
            int err = Marshal.GetLastWin32Error();
            _handle.Dispose();
            throw new Win32Exception(err, $"Cannot open {devicePath}");
        }

        if (DeviceIoControl(_handle, IoctlDiskGetLengthInfo, IntPtr.Zero, 0, out long len, 8, out _, IntPtr.Zero) && len > 0)
            _length = len;
        else
            _length = fallbackLength;
        if (_length <= 0)
        {
            _handle.Dispose();
            throw new IOException($"Cannot determine the size of {devicePath}");
        }

        _sector = DetectSectorSize();
    }

    public override long Length => _length;
    public override string Description => _path;
    protected override int SectorSize => _sector;

    private int DetectSectorSize()
    {
        byte[] probe = new byte[4096];
        foreach (int s in new[] { 512, 4096 })
        {
            try
            {
                int n = RandomAccess.Read(_handle, probe.AsSpan(0, s), 0);
                if (n == s) return s;
            }
            catch (IOException) { /* wrong granularity for this device, try the next */ }
        }
        throw new IOException($"Cannot read from {_path}");
    }

    protected override int ReadRaw(long offset, Span<byte> buffer)
    {
        long align = _sector;
        long limit = _length & ~(align - 1);
        long aStart = offset & ~(align - 1);
        long aEnd = Math.Min((offset + buffer.Length + align - 1) & ~(align - 1), limit);
        if (aEnd <= aStart) return 0;

        int aLen = checked((int)(aEnd - aStart));
        byte[] tmp = ArrayPool<byte>.Shared.Rent(aLen);
        try
        {
            Span<byte> span = tmp.AsSpan(0, aLen);
            int got = 0;
            while (got < aLen)
            {
                int n = RandomAccess.Read(_handle, span[got..], aStart + got);
                if (n <= 0) break;
                got += n;
            }
            long available = aStart + got - offset;
            if (available <= 0) return 0;
            int copy = (int)Math.Min(available, buffer.Length);
            span.Slice((int)(offset - aStart), copy).CopyTo(buffer);
            return copy;
        }
        finally { ArrayPool<byte>.Shared.Return(tmp); }
    }

    public override void Dispose() => _handle.Dispose();
}
