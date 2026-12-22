using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using WhoPopped;

public static class Tests
{
    private static int _count, _failed;

    private static void Same(object wanted, object got, string what)
    {
        _count++;
        if (Equals(wanted, got)) return;
        _failed++;
        Console.WriteLine("FAILED " + what + "\n  wanted " + wanted + "\n  got    " + got);
    }

    private static readonly DateTime Now = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
    private static DateTime Ago(double seconds) { return Now.AddSeconds(-seconds); }

    private static Owner Program(string name, int pid, double startedAgo, params Owner[] parents)
    {
        var owner = new Owner { Name = name, Pid = pid, Started = Ago(startedAgo), Path = @"C:\x\" + name, Command = name };
        owner.Parents.AddRange(parents);
        return owner;
    }

    private static void Judging()
    {
        var none = new DateTime[0];
        var explorer = Program("explorer.exe", 10, 9999);
        var old = Program("chat.exe", 20, 5000, explorer);
        Same(Kind.Took, Judge.Front(Now, old, 1, true, none), "nobody did anything");
        Same(Kind.Took, Judge.Front(Now, old, 1, true, new[] { Ago(5) }), "the last click was long ago");
        Same(Kind.ByYou, Judge.Front(Now, old, 1, true, new[] { Ago(0.2) }), "right after a click");
        Same(Kind.LastOneClosed, Judge.Front(Now, old, 1, false, none), "the window before was closed");
        Same(Kind.SameProgram, Judge.Front(Now, old, 20, true, none), "its own window");
        Same(Kind.SameProgram, Judge.Front(Now, Program("helper.exe", 30, 1, old), 20, true, none), "a window of a helper");
        Same(Kind.Took, Judge.Front(Now, old, 10, true, none), "over the desktop");
        Same(Kind.ByYou, Judge.Front(Now, Program("big.exe", 40, 8, explorer), 1, true, new[] { Ago(8.3) }), "a slow program after a double click");
        Same(Kind.Took, Judge.Front(Now, Program("big.exe", 40, 8, explorer), 1, true, new[] { Ago(12) }), "a slow program without a double click");
        Same(Kind.Took, Judge.Front(Now, Program("big.exe", 40, 8, Program("updater.exe", 41, 90)), 1, true, new[] { Ago(8.3) }), "started by another program");

        Words.Turkish = false;
        var scheduler = new Owner { Name = "svchost.exe", Command = "svchost.exe -k netsvcs -p -s Schedule" };
        Same("Task Scheduler", Judge.Source(Program("cmd.exe", 1, 1, scheduler)), "source: task");
        Same("updater.exe", Judge.Source(Program("a.exe", 1, 1, Program("cmd.exe", 2, 1), Program("updater.exe", 3, 1))), "source: behind a cmd");
        Same("a program that has already ended", Judge.Source(Program("a.exe", 1, 1)), "source: gone");

        var task = new Owner { Name = "cmd.exe", Path = @"C:\Windows\System32\cmd.exe", Command = @"cmd /c C:\Tools\backup.bat" };
        Same(true, Tasks.Fits(@"""%windir%\System32\cmd.exe""", @"/c C:\Tools\backup.bat", task), "task with arguments");
        Same(true, Tasks.Fits("cmd", @"/c C:\Tools\backup.bat", task), "task without a folder");
        Same(false, Tasks.Fits("cmd.exe", "/c other.bat", task), "task with other arguments");
        Same(false, Tasks.Fits(@"C:\other\cmd.exe", "", task), "another program with the same name");
        var cmd = new Owner { Pid = 7, Name = "cmd.exe" };
        var host = new Owner { Pid = 8, Name = "conhost.exe" };
        var t = new DateTime(2026, 1, 1, 12, 0, 0);
        Same(true, Judge.Echo(t.AddSeconds(1), host, t, 7), "the second window of the same console");
        Same(true, Judge.Echo(t.AddSeconds(1), cmd, t, 7), "the same console program again");
        Same(false, Judge.Echo(t.AddSeconds(9), host, t, 7), "a console long after that");
        Same(false, Judge.Echo(t.AddSeconds(1), new Owner { Pid = 9, Name = "game.exe" }, t, 7), "another program right after a console");
        Same(false, Judge.Echo(t, host, default(DateTime), 0), "no console before");
        foreach (var turkish in new[] { true, false })
        {
            Words.Turkish = turkish;
            foreach (var kind in new[] { Kind.Took, Kind.Flashed })
                Same(true, Words.Details(new Event { Kind = kind, Owner = task, Before = "game.exe" }).Contains("backup.bat"), "details");
        }
    }

    // ---- with real windows

    private static readonly string Self = Assembly.GetExecutingAssembly().Location;

    private static int Helper(string title, int wait, int stay)
    {
        Thread.Sleep(wait);
        var form = new Form { Text = title, Size = new Size(300, 200), StartPosition = FormStartPosition.CenterScreen, TopMost = true };
        var timer = new System.Windows.Forms.Timer { Interval = stay };
        timer.Tick += (s, e) => form.Close();
        form.Shown += (s, e) => { form.Activate(); timer.Start(); };
        Application.Run(form);
        return 0;
    }

    private static void Pump(int milliseconds)
    {
        var watch = Stopwatch.StartNew();
        while (watch.ElapsedMilliseconds < milliseconds) { Application.DoEvents(); Thread.Sleep(5); }
    }

    private static Process Help(string title, int stay)
    {
        return Process.Start(new ProcessStartInfo(Self, "--helper " + title + " 0 " + stay) { UseShellExecute = false, CreateNoWindow = true });
    }

    private static void Live()
    {
        var events = new List<Event>();
        using (Help("victim", 14000))
        {
            Thread.Sleep(2500);
            using (var watch = new Watch())
            {
                watch.Popped += events.Add;
                Pump(1000);
                Same(0, events.Count, "quiet at first " + string.Join(", ", events.Select(e => e.Owner.Name)));
                Help("thief", 4000).Dispose();
                Pump(6000);
                Process.Start(new ProcessStartInfo("cmd.exe", "/c title flash & ping -n 1 127.0.0.1 >nul") { UseShellExecute = true }).Dispose();
                Pump(3500);
            }
        }
        foreach (var e in events) Console.WriteLine("  " + e.Kind + " " + e.Owner.Name + " | " + e.Title + " | " + Words.Lasted(e) + " | " + e.Owner.Command + " | by " + string.Join(" < ", e.Owner.Parents.Select(p => p.Name)) + " | before " + e.Before);
        var thief = events.FirstOrDefault(e => e.Title == "thief");
        Same(true, thief != null && thief.Kind == Kind.Took, "the thief was seen");
        if (thief != null)
        {
            Same(true, thief.Lasted.HasValue && thief.Lasted.Value.TotalSeconds > 2.5 && thief.Lasted.Value.TotalSeconds < 6, "how long it stayed");
            Same(true, thief.Owner.Command.Contains("--helper thief"), "its command");
            Same(Path.GetFileName(Self), thief.Owner.Parents[0].Name, "who started it");
            Same(Path.GetFileName(Self), thief.Before, "where you were");
        }
        Same(true, events.Any(e => e.Kind == Kind.Flashed && e.Owner.Command.Contains("title flash")), "the flash was seen");
        Same(2, events.Count, "and nothing else");
    }

    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Length == 4 && args[0] == "--helper") return Helper(args[1], int.Parse(args[2]), int.Parse(args[3]));
        Judging();
        if (args.Contains("--live")) Live();
        Console.WriteLine(_count + " checks, " + _failed + " failed");
        return _failed == 0 ? 0 : 1;
    }
}
