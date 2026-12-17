// Tray app that shapeshifts the Windows cursor.
//   Alt+C        morph into the next form (arrow -> creature -> claw -> crawler -> blade -> arrow)
//   Alt+Shift+C  melt straight back into the normal arrow
// Every key press is passed through untouched; nothing is logged or stored.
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

    const int WH_KEYBOARD_LL = 13, WM_SYSKEYDOWN = 0x104, VK_C = 0x43;
    const uint SPI_SETCURSORS = 0x57;
    static readonly uint[] CursorIds = { 32512 /*arrow*/, 32513 /*I-beam*/, 32649 /*hand*/ };
    const int MorphMs = 800; // 16 frames x 50 ms

    // Must match SymbioteGen.Cycle
    static readonly string[] Forms = { "creature", "claw", "crawler", "blade" };

    static readonly HookProc Proc = Hook;
    static IntPtr hook;
    static System.Windows.Forms.Timer timer;
    static string dir;
    static NotifyIcon tray;
    static int current = -1;   // -1 = normal arrow, otherwise an index into Forms
    static int target = -1;    // where the running morph ends
    static bool morphing;

    static bool Down(int vk) { return (GetAsyncKeyState(vk) & 0x8000) != 0; }
    static string Name(int i) { return i < 0 ? "arrow" : Forms[i]; }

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
                morphing = false;
                current = target;
                if (current < 0) Restore(); else SetAll("idle-" + Forms[current] + ".ani");
                UpdateTray();
            };

            tray = new NotifyIcon
            {
                Icon = SystemIcons.Application,
                Visible = true,
                ContextMenu = new ContextMenu(new[] {
                    new MenuItem("Next shape (Alt+C)", delegate { Next(); }),
                    new MenuItem("Back to arrow (Alt+Shift+C)", delegate { Home(); }),
                    new MenuItem("Exit", delegate { Application.Exit(); })
                })
            };
            UpdateTray();

            hook = SetWindowsHookEx(WH_KEYBOARD_LL, Proc, GetModuleHandle(null), 0);
            Application.Run();

            UnhookWindowsHookEx(hook);
            tray.Visible = false;
            Restore();
        }
    }

    static IntPtr Hook(int nCode, IntPtr wParam, IntPtr lParam)
    {
        // With Alt held, Windows sends WM_SYSKEYDOWN and sets LLKHF_ALTDOWN (0x20) in the flags
        if (nCode >= 0 && wParam == (IntPtr)WM_SYSKEYDOWN && Marshal.ReadInt32(lParam) == VK_C
            && (Marshal.ReadInt32(lParam, 8) & 0x20) != 0
            && !Down(0x11) && !Down(0x5B) && !Down(0x5C)) // not with Ctrl or Win
        {
            if (Down(0x10)) Home(); else Next();
        }
        return CallNextHookEx(hook, nCode, wParam, lParam);
    }

    static void SetAll(string file)
    {
        var path = Path.Combine(dir, file);
        if (!File.Exists(path)) return;
        foreach (var id in CursorIds) SetSystemCursor(LoadCursorFromFile(path), id);
    }

    static void MorphTo(int to)
    {
        if (morphing || to == current) return; // ignore presses (and key repeat) mid-morph
        morphing = true;
        target = to;
        SetAll("trans-" + Name(current) + "-" + Name(to) + ".ani");
        timer.Start();
    }

    static void Next() { MorphTo(current + 1 >= Forms.Length ? -1 : current + 1); }
    static void Home() { if (current >= 0) MorphTo(-1); }

    static void UpdateTray()
    {
        tray.Text = "Symbiote cursor: " + Name(current) + " (Alt+C next, Alt+Shift+C arrow)";
    }

    static void Restore()
    {
        SystemParametersInfo(SPI_SETCURSORS, 0, IntPtr.Zero, 0); // reload the user's cursor scheme
        current = -1;
    }
}
