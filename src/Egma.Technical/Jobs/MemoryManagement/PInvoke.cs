using System.Runtime.InteropServices;

namespace Egma.Technical.Jobs.MemoryManagement;

/// <summary>
/// Interopabilité P/Invoke pour Windows.
/// </summary>
internal static partial class PInvoke
{
    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool SetProcessWorkingSetSize(
        IntPtr handle,
        IntPtr min,
        IntPtr max);
}
