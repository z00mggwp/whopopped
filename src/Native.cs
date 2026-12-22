using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace WhoPopped
{
    /// <summary>Asks Windows about windows and processes. Changes nothing.</summary>
    internal static class Native
    {
        public delegate void WinEvent(IntPtr hook, uint what, IntPtr window, int obj, int child, uint thread, uint time);

        [DllImport("user32.dll")] public static extern IntPtr SetWinEventHook(uint first, uint last, IntPtr module, WinEvent call, uint pid, uint thread, uint flags);
        [DllImport("user32.dll")] public static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr window, out int pid);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr window, uint which);
        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr window, int index);
        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr window, StringBuilder text, int size);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr window, int what, out int value, int size);
        [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder name, ref int size);
        [DllImport("kernel32.dll")] private static extern bool GetProcessTimes(IntPtr process, out long created, out long ended, out long kernel, out long user);
        [DllImport("ntdll.dll")] private static extern int NtQueryInformationProcess(IntPtr process, int what, IntPtr data, int size, out int needed);

        [DllImport("psapi.dll")] private static extern bool EnumProcesses([Out] int[] pids, int size, out int needed);

        public static string Title(IntPtr window)
        {
            var text = new StringBuilder(300);
            GetWindowText(window, text, text.Capacity);
            return text.ToString();
        }

        /// <summary>A real window with a title bar, not a menu, a tooltip or an invisible helper.</summary>
        public static bool IsRealWindow(IntPtr window)
        {
            if (!IsWindowVisible(window) || GetAncestor(window, 2) != window) return false;
            if ((GetWindowLong(window, -16) & 0x00C00000) != 0x00C00000) return false;
            int cloaked;
            return DwmGetWindowAttribute(window, 14, out cloaked, 4) != 0 || cloaked == 0;
        }

        public static Owner Owner(int pid)
        {
            Owner first = null;
            var youngest = DateTime.MaxValue;
            for (int depth = 0; depth < 8 && pid > 4; depth++)
            {
                int parent;
                var one = One(pid, out parent);
                // Windows gives the numbers of ended programs to new ones, a parent is never younger
                if (one == null || one.Started > youngest) break;
                youngest = one.Started;
                if (first == null) first = one; else first.Parents.Add(one);
                pid = parent;
            }
            return first ?? new Owner { Pid = pid };
        }

        /// <summary>
        /// Windows 11 shows black windows inside Windows Terminal, so the window belongs to the terminal.
        /// The program people want to know is the console program that has just been started.
        /// </summary>
        public static Owner InTerminal(DateTime now)
        {
            var pids = new int[8192];
            int bytes, unused;
            if (!EnumProcesses(pids, pids.Length * 4, out bytes)) return null;
            var young = new List<Owner>();
            for (int i = 0; i < bytes / 4; i++)
            {
                var one = One(pids[i], out unused);
                if (one != null && now - one.Started < TimeSpan.FromSeconds(4) && !Judge.Terminal(one.Name) && IsConsole(one.Path)) young.Add(Owner(one.Pid));
            }
            // cmd starts ping: cmd is the answer
            return young.Where(o => !o.Parents.Any(p => young.Any(y => y.Pid == p.Pid))).OrderByDescending(o => o.Started).FirstOrDefault();
        }

        private static bool IsConsole(string path)
        {
            try
            {
                using (var reader = new BinaryReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)))
                {
                    reader.BaseStream.Position = 60;
                    reader.BaseStream.Position = reader.ReadInt32() + 24 + 68;
                    return reader.ReadUInt16() == 3;
                }
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            catch (ArgumentException) { return false; }
        }

        private static Owner One(int pid, out int parent)
        {
            parent = 0;
            var process = OpenProcess(0x1000, false, pid);
            if (process == IntPtr.Zero) return null;
            try
            {
                var owner = new Owner { Pid = pid };
                var name = new StringBuilder(1024);
                int size = name.Capacity;
                if (QueryFullProcessImageName(process, 0, name, ref size))
                {
                    owner.Path = name.ToString();
                    owner.Name = Path.GetFileName(owner.Path);
                }
                long created, x;
                if (GetProcessTimes(process, out created, out x, out x, out x)) owner.Started = DateTime.FromFileTimeUtc(created);
                int needed;
                var data = Marshal.AllocHGlobal(65536 + 64);
                try
                {
                    if (NtQueryInformationProcess(process, 0, data, IntPtr.Size * 6, out needed) == 0) parent = Marshal.ReadIntPtr(data, IntPtr.Size * 5).ToInt32();
                    if (NtQueryInformationProcess(process, 60, data, 65536 + 64, out needed) == 0)
                    {
                        int length = (ushort)Marshal.ReadInt16(data) / 2;
                        var text = Marshal.ReadIntPtr(data, IntPtr.Size);
                        if (length > 0 && text != IntPtr.Zero) owner.Command = Marshal.PtrToStringUni(text, length).TrimEnd('\0');
                    }
                }
                finally { Marshal.FreeHGlobal(data); }
                return owner;
            }
            finally { CloseHandle(process); }
        }
    }
}
