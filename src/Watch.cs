using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows.Forms;

namespace WhoPopped
{
    /// <summary>Listens to Windows and reports windows nobody asked for. Needs a message loop.</summary>
    public sealed class Watch : IDisposable
    {
        private sealed class Shown { public DateTime When; public int Pid; public Owner Owner; public string Title; public string Before; }

        // Left, right, middle and side mouse buttons, Enter, Esc, Tab, Alt, Ctrl and the Windows keys.
        // Only these, and only whether they are down. What you type is never looked at.
        private static readonly int[] Keys = { 0x01, 0x02, 0x04, 0x05, 0x06, 0x0D, 0x1B, 0x09, 0x12, 0x11, 0x5B, 0x5C };

        public event Action<Event> Popped;
        public event Action<Event> Changed;

        private readonly List<IntPtr> _hooks = new List<IntPtr>();
        private readonly Native.WinEvent _call;
        private readonly Timer _timer = new Timer { Interval = 40 };
        private readonly List<DateTime> _actions = new List<DateTime>();
        private readonly Dictionary<IntPtr, Shown> _shown = new Dictionary<IntPtr, Shown>();
        private readonly int _self = Process.GetCurrentProcess().Id;
        private IntPtr _front;
        private Owner _frontOwner;
        private Event _open;
        private int _openPid;
        private DateTime _console; // when the last console program was told, and which
        private int _consolePid;

        public Watch()
        {
            _call = Happened; // kept in a field, or it would be cleaned up while Windows still uses it
            _front = Native.GetForegroundWindow();
            _frontOwner = OwnerOf(_front);
            Listen(0x0003, 0x0003); // foreground
            Listen(0x8001, 0x8003); // destroyed, shown, hidden
            _timer.Tick += (s, e) => Look();
            _timer.Start();
        }

        private void Listen(uint first, uint last)
        {
            var hook = Native.SetWinEventHook(first, last, IntPtr.Zero, _call, 0, 0, 0);
            if (hook == IntPtr.Zero) throw new InvalidOperationException("SetWinEventHook");
            _hooks.Add(hook);
        }

        private void Look()
        {
            bool down = false;
            foreach (var key in Keys) down |= Native.GetAsyncKeyState(key) != 0;
            if (!down) return;
            var now = DateTime.UtcNow;
            if (_actions.Count == 0 || now - _actions[_actions.Count - 1] > TimeSpan.FromMilliseconds(100)) _actions.Add(now);
            if (_actions.Count > 1200) _actions.RemoveRange(0, 400);
        }

        private static Owner OwnerOf(IntPtr window)
        {
            int pid;
            Native.GetWindowThreadProcessId(window, out pid);
            return Native.Owner(pid);
        }

        private void Happened(IntPtr hook, uint what, IntPtr window, int obj, int child, uint thread, uint time)
        {
            if (obj != 0 || child != 0 || window == IntPtr.Zero) return;
            var now = DateTime.UtcNow;
            if (what == 0x8002) Appeared(now, window);
            else if (what == 0x8001 || what == 0x8003) Vanished(now, window);
            else Front(now, window);
        }

        private static Owner Culprit(DateTime now, Owner owner)
        {
            return Judge.Terminal(owner.Name) ? Native.InTerminal(now) ?? owner : owner;
        }

        private void Appeared(DateTime now, IntPtr window)
        {
            if (_shown.ContainsKey(window) || !Native.IsRealWindow(window)) return;
            // asked right now, a flash is gone a moment later
            var owner = OwnerOf(window);
            if (owner.Pid == _self) return;
            if (_shown.Count > 2000) _shown.Clear();
            _shown[window] = new Shown { When = now, Pid = owner.Pid, Owner = Culprit(now, owner), Title = Native.Title(window), Before = _frontOwner.Pid == owner.Pid ? "" : _frontOwner.Name };
        }

        private void Vanished(DateTime now, IntPtr window)
        {
            Shown shown;
            if (!_shown.TryGetValue(window, out shown)) return;
            _shown.Remove(window);
            if (now - shown.When > Judge.Flash) return;
            Look();
            if (Judge.Wanted(shown.When, shown.Owner, _actions)) return;
            if (_open != null && _openPid == shown.Pid)
            {
                // it also took the front: one line is enough
                _open.Kind = Kind.Flashed;
                _open.Lasted = now - shown.When;
                Tell(Changed, _open);
                return;
            }
            if (shown.Before.Length == 0 || Judge.Echo(now, shown.Owner, _console, _consolePid)) return;
            Remember(now, shown.Pid, shown.Owner);
            Tell(Popped, new Event { When = shown.When, Kind = Kind.Flashed, Owner = shown.Owner, Title = shown.Title, Before = shown.Before, Lasted = now - shown.When });
        }

        private void Front(DateTime now, IntPtr window)
        {
            if (window == _front) return;
            Look();
            var owner = OwnerOf(window);
            bool there = _front != IntPtr.Zero && Native.IsWindowVisible(_front) && !Native.IsIconic(_front);
            Shown shown;
            var culprit = _shown.TryGetValue(window, out shown) ? shown.Owner : Culprit(now, owner);
            var kind = Judge.Front(now, owner, _frontOwner.Pid, there, _actions);
            if (kind == Kind.Took && Judge.Wanted(now, culprit, _actions)) kind = Kind.ByYou;
            if (_open != null && owner.Pid != _openPid)
            {
                if (_open.Lasted == null) _open.Lasted = now - _open.When;
                Tell(Changed, _open);
                _open = null;
            }
            var before = _frontOwner.Name;
            _front = window;
            _frontOwner = owner;
            if (kind != Kind.Took || owner.Pid == _self || Judge.Echo(now, culprit, _console, _consolePid)) return;
            Remember(now, owner.Pid, culprit);
            _open = new Event { When = now, Kind = kind, Owner = culprit, Title = Native.Title(window), Before = before };
            _openPid = owner.Pid;
            Tell(Popped, _open);
        }

        private void Remember(DateTime now, int host, Owner culprit)
        {
            if (culprit.Pid == host) return; // its own window, no terminal around it
            _console = now;
            _consolePid = culprit.Pid;
        }

        private static void Tell(Action<Event> who, Event e) { if (who != null) who(e); }

        public void Dispose()
        {
            _timer.Dispose();
            foreach (var hook in _hooks) Native.UnhookWinEvent(hook);
            _hooks.Clear();
        }
    }
}
