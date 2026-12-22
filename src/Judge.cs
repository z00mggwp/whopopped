using System;
using System.Collections.Generic;
using System.Linq;

namespace WhoPopped
{
    /// <summary>What is known about a program at the moment its window shows up.</summary>
    public sealed class Owner
    {
        public int Pid;
        public string Name = "?";
        public string Path = "";
        public string Command = "";
        public DateTime Started;
        /// <summary>The program that started it, then the one that started that one, and so on.</summary>
        public readonly List<Owner> Parents = new List<Owner>();
    }

    public enum Kind { ByYou, SameProgram, LastOneClosed, Took, Flashed }

    public sealed class Event
    {
        public DateTime When;
        public Kind Kind;
        public Owner Owner;
        /// <summary>The program you were in.</summary>
        public string Before = "";
        public string Title = "";
        /// <summary>How long it was in front or visible. Null while it still is.</summary>
        public TimeSpan? Lasted;
        /// <summary>The planned task that starts this program, if one was found.</summary>
        public string Task;
    }

    /// <summary>Decides whether a window came by itself or because you asked for it. No calls to Windows here.</summary>
    public static class Judge
    {
        /// <summary>So long after a click or a shortcut a window still counts as wanted.</summary>
        public static readonly TimeSpan Reaction = TimeSpan.FromMilliseconds(900);
        /// <summary>A window that is gone again after less than this is a flash.</summary>
        public static readonly TimeSpan Flash = TimeSpan.FromSeconds(2);

        public static Kind Front(DateTime now, Owner owner, int pidBefore, bool beforeStillThere, IList<DateTime> actions)
        {
            if (owner.Pid == pidBefore || owner.Parents.Any(p => p.Pid == pidBefore && !Shell(p.Name))) return Kind.SameProgram;
            if (!beforeStillThere) return Kind.LastOneClosed;
            if (Wanted(now, owner, actions)) return Kind.ByYou;
            return Kind.Took;
        }

        public static bool Wanted(DateTime now, Owner owner, IList<DateTime> actions)
        {
            if (actions.Any(a => a <= now && now - a <= Reaction)) return true;
            // a big program needs some time after the double click, but its process starts at once
            return owner.Parents.Count > 0 && Shell(owner.Parents[0].Name) && now - owner.Started < TimeSpan.FromMinutes(1)
                && actions.Any(a => a <= owner.Started && owner.Started - a <= Reaction);
        }

        public static bool Shell(string name)
        {
            return name.Equals("explorer.exe", StringComparison.OrdinalIgnoreCase);
        }

        public static bool Terminal(string name)
        {
            return new[] { "WindowsTerminal.exe", "OpenConsole.exe", "conhost.exe" }.Contains(name, StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>
        /// One black window can be two windows for Windows: that of the terminal and that of conhost.
        /// The second comes when the console program has often ended already, and must not be listed again.
        /// </summary>
        public static bool Echo(DateTime now, Owner culprit, DateTime told, int toldPid)
        {
            return now - told <= TimeSpan.FromSeconds(3) && (culprit.Pid == toldPid || Terminal(culprit.Name));
        }

        /// <summary>Where the program came from, in one short name: the first parent that says something.</summary>
        public static string Source(Owner owner)
        {
            foreach (var parent in owner.Parents)
            {
                var name = parent.Name.ToLowerInvariant();
                if (name == "svchost.exe") return parent.Command.IndexOf("Schedule", StringComparison.OrdinalIgnoreCase) >= 0 ? Words.T("Task Scheduler", "Görev Zamanlayıcı") : Words.T("a Windows service", "bir Windows hizmeti");
                if (name == "services.exe") return Words.T("a Windows service", "bir Windows hizmeti");
                if (name == "cmd.exe" || name == "conhost.exe" || name == "powershell.exe") continue;
                return parent.Name;
            }
            return owner.Parents.Count > 0 ? owner.Parents[0].Name : Words.T("a program that has already ended", "çoktan kapanmış bir program");
        }

        public static string Advice(Event e)
        {
            if (e.Task != null) return string.Format(Words.T("The planned task \"{0}\" starts it. Open \"Task Scheduler\" from the Start menu to look at it or switch it off.", "Onu \"{0}\" adlı zamanlanmış görev başlatıyor. Bakmak ya da kapatmak için Başlat'tan \"Görev Zamanlayıcı\"yı aç."), e.Task);
            if (e.Owner.Parents.Any(p => p.Name.Equals("svchost.exe", StringComparison.OrdinalIgnoreCase) && p.Command.IndexOf("Schedule", StringComparison.OrdinalIgnoreCase) >= 0))
                return Words.T("A planned task starts it. Look for this program in \"Task Scheduler\".", "Onu zamanlanmış bir görev başlatıyor. Bu programı \"Görev Zamanlayıcı\"da ara.");
            var path = e.Owner.Path;
            if (path.IndexOf("\\Temp\\", StringComparison.OrdinalIgnoreCase) >= 0) return Words.T("It runs from a folder for temporary files. Installers do that, but so does malware. If you are not installing anything, let your antivirus program check it.", "Geçici dosyalar klasöründen çalışıyor. Kurulum programları böyle yapar, ama zararlı yazılımlar da. Bir şey kurmuyorsan antivirüsüne denetlet.");
            if (e.Kind == Kind.Took) return Words.T("Look in the settings of this program for notifications, pop-ups or updates. If you do not need it, take it out of the startup apps or remove it.", "Bu programın ayarlarında bildirim, açılır pencere ya da güncelleme seçeneklerine bak. Gerekmiyorsa başlangıç uygulamalarından çıkar ya da kaldır.");
            return Words.T("Look at the command and at the program that started it: they tell who needs this window.", "Komuta ve onu başlatan programa bak: bu pencereye kimin ihtiyaç duyduğunu onlar söyler.");
        }
    }
}
