using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace QianniuFoodHelper
{
    public static class Win32Helper
    {
        public const int WM_CLIPBOARDUPDATE = 0x031D;
        public const int WM_HOTKEY = 0x0312;

        public const uint MOD_ALT = 0x0001;
        public const uint MOD_CONTROL = 0x0002;
        public const uint MOD_SHIFT = 0x0004;
        public const uint MOD_NOREPEAT = 0x4000;

        private const int SW_RESTORE = 9;
        private const uint INPUT_KEYBOARD = 1;
        private const uint KEYEVENTF_KEYUP = 0x0002;

        private const ushort VK_CONTROL = 0x11;
        private const ushort VK_MENU = 0x12; // Alt
        private const ushort VK_SHIFT = 0x10;
        private const ushort VK_RETURN = 0x0D;
        private const ushort VK_V = 0x56;

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool DestroyIcon(IntPtr hIcon);

        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        public static extern bool IsWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool BringWindowToTop(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int count);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        [DllImport("user32.dll")]
        private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool AddClipboardFormatListener(IntPtr hwnd);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool RemoveClipboardFormatListener(IntPtr hwnd);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        [StructLayout(LayoutKind.Sequential)]
        private struct INPUT
        {
            public uint type;
            public INPUTUNION u;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct INPUTUNION
        {
            [FieldOffset(0)]
            public MOUSEINPUT mi;
            [FieldOffset(0)]
            public KEYBDINPUT ki;
            [FieldOffset(0)]
            public HARDWAREINPUT hi;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MOUSEINPUT
        {
            public int dx;
            public int dy;
            public uint mouseData;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct KEYBDINPUT
        {
            public ushort wVk;
            public ushort wScan;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct HARDWAREINPUT
        {
            public uint uMsg;
            public ushort wParamL;
            public ushort wParamH;
        }

        public static string GetWindowTitle(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero) return "";
            StringBuilder sb = new StringBuilder(512);
            GetWindowText(hWnd, sb, sb.Capacity);
            return sb.ToString().Trim();
        }

        public static string GetWindowClassName(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero) return "";
            StringBuilder sb = new StringBuilder(256);
            GetClassName(hWnd, sb, sb.Capacity);
            return sb.ToString().Trim();
        }

        public static bool IsExternalTargetWindow(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero || !IsWindow(hWnd) || !IsWindowVisible(hWnd))
            {
                return false;
            }

            uint pid;
            GetWindowThreadProcessId(hWnd, out pid);
            if (pid == (uint)Process.GetCurrentProcess().Id)
            {
                return false;
            }

            string cls = GetWindowClassName(hWnd);
            if (cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd" ||
                cls == "Progman" || cls == "WorkerW" || cls == "DV2ControlHost" ||
                cls == "Windows.UI.Core.CoreWindow")
            {
                return false;
            }

            string title = GetWindowTitle(hWnd);
            if (string.IsNullOrWhiteSpace(title))
            {
                return false;
            }

            return true;
        }

        public static bool TrySetClipboardText(string text)
        {
            for (int i = 0; i < 6; i++)
            {
                try
                {
                    Clipboard.SetText(text, TextDataFormat.UnicodeText);
                    return true;
                }
                catch
                {
                    Thread.Sleep(25);
                }
            }
            return false;
        }

        public static string TryGetClipboardText()
        {
            for (int i = 0; i < 4; i++)
            {
                try
                {
                    if (Clipboard.ContainsText(TextDataFormat.UnicodeText))
                    {
                        return Clipboard.GetText(TextDataFormat.UnicodeText);
                    }
                    if (Clipboard.ContainsText())
                    {
                        return Clipboard.GetText();
                    }
                    return "";
                }
                catch
                {
                    Thread.Sleep(25);
                }
            }
            return "";
        }

        public static bool FocusWindow(IntPtr targetHwnd)
        {
            if (targetHwnd == IntPtr.Zero || !IsWindow(targetHwnd))
            {
                return false;
            }

            if (IsIconic(targetHwnd))
            {
                ShowWindow(targetHwnd, SW_RESTORE);
            }

            IntPtr fgHwnd = GetForegroundWindow();
            if (fgHwnd == targetHwnd)
            {
                return true;
            }

            uint currentThreadId = GetCurrentThreadId();
            uint fgPid;
            uint fgThreadId = GetWindowThreadProcessId(fgHwnd, out fgPid);
            uint targetPid;
            uint targetThreadId = GetWindowThreadProcessId(targetHwnd, out targetPid);

            bool attachedFg = false;
            bool attachedTarget = false;

            try
            {
                if (fgThreadId != 0 && fgThreadId != currentThreadId)
                {
                    attachedFg = AttachThreadInput(currentThreadId, fgThreadId, true);
                }
                if (targetThreadId != 0 && targetThreadId != currentThreadId && targetThreadId != fgThreadId)
                {
                    attachedTarget = AttachThreadInput(currentThreadId, targetThreadId, true);
                }

                BringWindowToTop(targetHwnd);
                SetForegroundWindow(targetHwnd);
            }
            finally
            {
                if (attachedTarget) AttachThreadInput(currentThreadId, targetThreadId, false);
                if (attachedFg) AttachThreadInput(currentThreadId, fgThreadId, false);
            }

            return GetForegroundWindow() == targetHwnd;
        }

        private static INPUT CreateKeyInput(ushort vk, bool keyUp)
        {
            INPUT input = new INPUT();
            input.type = INPUT_KEYBOARD;
            input.u.ki.wVk = vk;
            input.u.ki.wScan = 0;
            input.u.ki.dwFlags = keyUp ? KEYEVENTF_KEYUP : 0;
            input.u.ki.time = 0;
            input.u.ki.dwExtraInfo = IntPtr.Zero;
            return input;
        }

        private static void ReleaseModifierKeysIfPressed()
        {
            // 若用户通过 Alt+1/2/3 热键触发，短暂等待或主动释放 Alt/Shift/Ctrl 避免按键粘滞
            for (int i = 0; i < 10; i++)
            {
                bool altDown = (GetAsyncKeyState(VK_MENU) & 0x8000) != 0;
                bool ctrlDown = (GetAsyncKeyState(VK_CONTROL) & 0x8000) != 0;
                bool shiftDown = (GetAsyncKeyState(VK_SHIFT) & 0x8000) != 0;
                if (!altDown && !ctrlDown && !shiftDown)
                {
                    break;
                }
                Thread.Sleep(25);
            }

            INPUT[] release = new INPUT[]
            {
                CreateKeyInput(VK_MENU, true),
                CreateKeyInput(VK_SHIFT, true),
                CreateKeyInput(VK_CONTROL, true)
            };
            SendInput((uint)release.Length, release, Marshal.SizeOf(typeof(INPUT)));
        }

        public static void SendCtrlV()
        {
            ReleaseModifierKeysIfPressed();
            Thread.Sleep(20);

            INPUT[] inputs = new INPUT[]
            {
                CreateKeyInput(VK_CONTROL, false),
                CreateKeyInput(VK_V, false),
                CreateKeyInput(VK_V, true),
                CreateKeyInput(VK_CONTROL, true)
            };
            SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(INPUT)));
        }

        public static void SendEnter(bool withCtrl)
        {
            Thread.Sleep(20);
            INPUT[] inputs;
            if (withCtrl)
            {
                inputs = new INPUT[]
                {
                    CreateKeyInput(VK_CONTROL, false),
                    CreateKeyInput(VK_RETURN, false),
                    CreateKeyInput(VK_RETURN, true),
                    CreateKeyInput(VK_CONTROL, true)
                };
            }
            else
            {
                inputs = new INPUT[]
                {
                    CreateKeyInput(VK_RETURN, false),
                    CreateKeyInput(VK_RETURN, true)
                };
            }
            SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(INPUT)));
        }
    }
}
