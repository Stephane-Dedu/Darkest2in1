using System;
using System.Runtime.InteropServices;

namespace DarkestDungeon3.Core.Presentation;

/// <summary>
/// Memory that the clean-up of managed memory knows nothing of: for pictures on their way from the disk to the graphics card. One
/// takes up to 22 MB, and dozens are on their way while a place loads. As ordinary arrays they made the heap grow by hundreds of
/// megabytes, and a heap that grows is cleaned up, which holds the game up.
/// </summary>
public sealed class NativeBytes : IDisposable
{
    public IntPtr Address { get; private set; }
    public int Length { get; private set; }

    public NativeBytes(int length)
    {
        if (length <= 0) throw new ArgumentOutOfRangeException(nameof(length));
        Address = Marshal.AllocHGlobal(length);
        Length = length;
    }

    /// <summary>At least so many bytes: the ones there are, or others. What was in them is lost.</summary>
    public static NativeBytes AtLeast(NativeBytes had, int length)
    {
        if (had != null && had.Address != IntPtr.Zero && had.Length >= length) return had;
        had?.Dispose();
        return new NativeBytes(length);
    }

    public void Dispose()
    {
        Free();
        GC.SuppressFinalize(this);
    }

    ~NativeBytes() => Free();

    private void Free()
    {
        var address = Address;
        (Address, Length) = (IntPtr.Zero, 0);
        if (address != IntPtr.Zero) Marshal.FreeHGlobal(address);
    }
}
