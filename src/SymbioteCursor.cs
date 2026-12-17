// Tray app: when C is pressed (without Ctrl/Alt/Win), the system cursor plays
// symbiote-morph.ani once, then the normal cursor scheme is restored.
// The key press is passed through untouched.
using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

public static class SymbioteCursor
{
    delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int idHook, HookProc fn, IntPtr hMod, uint threadId);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hhk);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr LoadCursorFromFile(string file);
    [DllImport("user32.dll")] static extern bool SetSystemCursor(IntPtr hcur, uint id);
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action, uint param, IntPtr pv, uint winIni);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);

    const int WH_KEYBOARD_LL = 13, WM_KEYDOWN = 0x100, VK_C = 0x43;
    const uint SPI_SETCURSORS = 0x57;
    static readonly uint[] CursorIds = { 32512 /*arrow*/, 32513 /*I-beam*/, 32649 /*hand*/ };
    const int MorphMs = 800; // 16 frames x 50 ms

    static readonly HookProc Proc = Hook;
    static IntPtr hook;
    static System.Windows.Forms.Timer timer;
    static string dir;
    enum Mode { Normal, MorphingIn, Creature, MorphingOut }
    static Mode mode = Mode.Normal;

    static bool Down(int vk) { return (GetAsyncKeyState(vk) & 0x8000) != 0; }

    [STAThread]
    public static void Run(string folder)
    {
        bool first;
        using (var mutex = new Mutex(true, "SymbioteCursorShapeshift", out first))
        {
            if (!first) return;
            dir = folder;

            timer = new System.Windows.Forms.Timer { Interval = MorphMs };
            timer.Tick += delegate {
                timer.Stop();
                if (mode == Mode.MorphingIn) { SetAll("symbiote-idle.ani"); mode = Mode.Creature; }
                else if (mode == Mode.MorphingOut) Restore();
            };

            var tray = new NotifyIcon
            {
                Icon = SystemIcons.Application,
                Text = "Symbiote cursor - press Alt+C to transform / change back",
                Visible = true,
                ContextMenu = new ContextMenu(new[] {
                    new MenuItem("Transform / change back", delegate { Toggle(); }),
                    new MenuItem("Exit", delegate { Application.Exit(); })
                })
            };

            hook = SetWindowsHookEx(WH_KEYBOARD_LL, Proc, GetModuleHandle(null), 0);
            Application.Run();

            UnhookWindowsHookEx(hook);
            tray.Visible = false;
            Restore();
        }
    }

    static IntPtr Hook(int nCode, IntPtr wParam, IntPtr lParam)
    {
        // Alt+C: with Alt held, Windows sends WM_SYSKEYDOWN and sets LLKHF_ALTDOWN (0x20) in the flags
        if (nCode >= 0 && wParam == (IntPtr)0x104 && Marshal.ReadInt32(lParam) == VK_C
            && (Marshal.ReadInt32(lParam, 8) & 0x20) != 0
            && !Down(0x11) && !Down(0x5B) && !Down(0x5C)) // not Ctrl+Alt+C or Win+Alt+C
            Toggle();
        return CallNextHookEx(hook, nCode, wParam, lParam);
    }

    static void SetAll(string file)
    {
        var path = Path.Combine(dir, file);
        if (!File.Exists(path)) return;
        foreach (var id in CursorIds) SetSystemCursor(LoadCursorFromFile(path), id);
    }

    // C once: morph into the creature and stay. C again: melt back into the arrow.
    static void Toggle()
    {
        if (mode == Mode.Normal) { mode = Mode.MorphingIn; SetAll("symbiote-in.ani"); timer.Start(); }
        else if (mode == Mode.Creature) { mode = Mode.MorphingOut; SetAll("symbiote-out.ani"); timer.Start(); }
        // ignore presses (and key repeat) while a morph is playing
    }

    static void Restore()
    {
        SystemParametersInfo(SPI_SETCURSORS, 0, IntPtr.Zero, 0); // reload the user's cursor scheme
        mode = Mode.Normal;
    }
}