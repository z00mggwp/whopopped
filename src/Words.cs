using System;
using System.Globalization;
using System.Linq;
using System.Text;

namespace WhoPopped
{
    public static class Words
    {
        public static bool Turkish = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr";

        public static string T(string en, string tr) { return Turkish ? tr : en; }

        public static string What(Event e)
        {
            return e.Kind == Kind.Flashed ? T("flashed", "yanıp söndü") : T("jumped in front", "öne atladı");
        }

        /// <summary>"jumped in front of game.exe and stayed 6.2 s"</summary>
        public static string Sentence(Event e)
        {
            var before = e.Before.Length == 0 ? T("your window", "pencerenin") : e.Before;
            if (e.Kind == Kind.Flashed) return string.Format(T("flashed for {1} while you were in {0}", "{0} içindeyken {1} yanıp söndü"), before, Lasted(e));
            if (e.Lasted == null) return string.Format(T("jumped in front of {0} and is still there", "{0} önüne atladı, hâlâ orada"), before);
            return string.Format(T("jumped in front of {0} and stayed {1}", "{0} önüne atladı ve {1} kaldı"), before, Lasted(e));
        }

        public static string Lasted(Event e)
        {
            if (e.Lasted == null) return T("still there", "hâlâ orada");
            var t = e.Lasted.Value;
            var numbers = CultureInfo.GetCultureInfo(Turkish ? "tr-TR" : "en-US");
            return t.TotalSeconds < 10 ? t.TotalSeconds.ToString("0.0", numbers) + " s" : t.TotalMinutes < 2 ? t.TotalSeconds.ToString("0") + " s" : t.TotalMinutes.ToString("0") + T(" min", " dk");
        }

        public static string Details(Event e)
        {
            var text = new StringBuilder();
            Action<string, string> line = (name, value) => { if (!string.IsNullOrEmpty(value)) text.AppendLine(name + ": " + value); };
            line(T("Program", "Program"), e.Owner.Path.Length > 0 ? e.Owner.Path : e.Owner.Name);
            line(T("Window", "Pencere"), e.Title);
            line(T("Command", "Komut"), e.Owner.Command);
            line(T("Started by", "Başlatan"), string.Join(" < ", e.Owner.Parents.Select(p => p.Name)));
            line(T("You were in", "Sen şuradaydın"), e.Before);
            text.AppendLine().Append(Judge.Advice(e));
            return text.ToString();
        }
    }
}
