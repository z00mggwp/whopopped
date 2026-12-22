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
