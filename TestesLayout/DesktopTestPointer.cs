using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static class DesktopTestPointer
{
    private const uint LeftDown = 0x0002;
    private const uint LeftUp = 0x0004;

    [DllImport("user32.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern IntPtr WindowFromPoint(Point point);

    [DllImport("user32.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsChild(IntPtr parent, IntPtr child);

    [DllImport("user32.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);

    internal static bool TryClick(Point point, IntPtr target, bool includeChildren = false)
    {
        bool HitMatches()
        {
            var hit = WindowFromPoint(point);
            return target != IntPtr.Zero && (hit == target || (includeChildren && IsChild(target, hit)));
        }

        if (!HitMatches()) return false;
        Cursor.Position = point;
        if (Cursor.Position != point || !HitMatches()) return false;
        mouse_event(LeftDown, 0, 0, 0, UIntPtr.Zero);
        mouse_event(LeftUp, 0, 0, 0, UIntPtr.Zero);
        return true;
    }
}
