namespace CapsLockViewer;

internal enum LockKey { Caps = 0, Num = 1, Scroll = 2 }

internal static class LockKeys
{
    public static readonly LockKey[] All = { LockKey.Caps, LockKey.Num, LockKey.Scroll };

    private static int Vk(LockKey k) => k switch { LockKey.Caps => 0x14, LockKey.Num => 0x90, _ => 0x91 };

    public static bool IsOn(LockKey k) => (Native.GetKeyState(Vk(k)) & 1) != 0;

    public static string Name(LockKey k) => k switch { LockKey.Caps => "Caps Lock", LockKey.Num => "Num Lock", _ => "Scroll Lock" };

    public static string Glyph(LockKey k) => k switch { LockKey.Caps => "A", LockKey.Num => "1", _ => "S" };

    /// <summary>Presses and releases the key, as if the user did.</summary>
    public static void Toggle(LockKey k)
    {
        byte vk = (byte)Vk(k);
        (byte scan, uint ext) = k switch
        {
            LockKey.Caps => ((byte)0x3A, 0u),
            LockKey.Num => ((byte)0x45, Native.KEYEVENTF_EXTENDEDKEY),
            _ => ((byte)0x46, 0u),
        };
        Native.keybd_event(vk, scan, ext, UIntPtr.Zero);
        Native.keybd_event(vk, scan, ext | Native.KEYEVENTF_KEYUP, UIntPtr.Zero);
    }
}
