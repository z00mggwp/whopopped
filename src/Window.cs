using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using Path = System.IO.Path;

namespace WhoPopped
{
    /// <summary>On top how the time went and when something popped up, below one entry for each program.</summary>
    public sealed class MainWindow : Window
    {
        private readonly List<Event> _events = new List<Event>();
        private readonly DateTime _since;
        private Func<DateTime> _clock = () => DateTime.UtcNow;
        private readonly ContentControl _title = new ContentControl { Focusable = false };
        private readonly TextBlock _note = Ui.Text("", 14, "Black");
        private readonly Canvas _time = new Canvas { Height = 66, ClipToBounds = true };
        private readonly StackPanel _list = new StackPanel { Margin = new Thickness(18, 14, 12, 24) };
        private readonly Dictionary<string, string> _names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private string _open;
        private readonly Watch _watch;
        private readonly Forms.NotifyIcon _tray;
        private bool _quit;

        public MainWindow(bool live, DateTime since)
        {
            _since = since;
            Title = "whopopped";
            Width = 860;
            Height = 640;
            MinWidth = 600;
            MinHeight = 440;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
            UseLayoutRounding = true;
            Resources = Ui.Style("#FF6B4A");
            var head = new StackPanel { Margin = new Thickness(30, 44, 30, 0) };
            head.Children.Add(_title);
            _note.Margin = new Thickness(0, 6, 0, 24);
            head.Children.Add(_note);
            head.Children.Add(_time);
            var top = new Border { Child = head };
            top.SetResourceReference(Border.BackgroundProperty, "Accent");
            DockPanel.SetDock(top, Dock.Top);
            var all = new DockPanel();
            all.Children.Add(top);
            all.Children.Add(new ScrollViewer { Content = _list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false });
            Content = Ui.Frame(this, all, "Black");
            _time.SizeChanged += (s, e) => { if (e.WidthChanged) DrawTime(); };
            if (!live) return;

            _watch = new Watch();
            _watch.Popped += Add;
            _watch.Changed += e => Draw();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
            timer.Tick += (s, e) => { if (IsVisible) DrawTime(); };
            timer.Start();
            var menu = new Forms.ContextMenuStrip();
            menu.Items.Add(Words.T("Open", "Aç"), null, (s, e) => Open());
            menu.Items.Add(Words.T("Quit", "Çık"), null, (s, e) => { _quit = true; Close(); });
            using (var icon = Assembly.GetExecutingAssembly().GetManifestResourceStream("icon.ico"))
                _tray = new Forms.NotifyIcon { Icon = new System.Drawing.Icon(icon, Forms.SystemInformation.SmallIconSize), Text = "whopopped", Visible = true, ContextMenuStrip = menu };
            _tray.MouseClick += (s, e) => { if (e.Button == Forms.MouseButtons.Left) Open(); };
            Closing += (s, e) =>
            {
                // the cross only hides it, it has to go on watching
                if (!_quit) { e.Cancel = true; Hide(); return; }
                _tray.Dispose();
                _watch.Dispose();
                Application.Current.Shutdown();
            };
            IsVisibleChanged += (s, e) => { if (IsVisible) Draw(); };
            Draw();
        }

        private void Open()
        {
            Show();
            WindowState = WindowState.Normal;
            Activate();
        }

        public void Add(Event e)
        {
            _events.Insert(0, e);
            if (_events.Count > 500) _events.RemoveAt(500);
            Draw();
            if (_watch == null) return;
            // reading all tasks takes a second, the window must not wait
            Task.Factory.StartNew(() => Tasks.Find(e.Owner)).ContinueWith(t =>
            {
                if (t.Exception != null || t.Result == null) return;
                e.Task = t.Result;
                Draw();
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        // ---- drawing

        private static string Key(Event e) { return e.Owner.Path + "|" + e.Owner.Command; }

        private void Draw()
        {
            var groups = _events.GroupBy(Key).OrderByDescending(g => g.Max(e => e.When)).ToList();
            _title.Content = Ui.Headline(_events.Count == 0 ? Words.T("Nothing has popped up yet", "Henüz hiçbir şey fırlamadı")
                : _events.Count == 1 ? Words.T("1 window came uninvited", "1 pencere davetsiz geldi")
                : string.Format(Words.T("{0} windows came uninvited", "{0} pencere davetsiz geldi"), _events.Count), 34, "Black");
            _note.Text = string.Format(Words.T("Watching since {0}. ", "{0} saatinden beri izliyor. "), Time(_since)) + (_events.Count == 0
                ? Words.T("Work as usual, or play. After a window has bothered you, come back here.", "Her zamanki gibi çalış ya da oyna. Bir pencere seni rahatsız edince buraya dön.")
                : Words.T("Click a program to see where it comes from.", "Nereden geldiğini görmek için programa tıkla."));
            DrawTime();
            _list.Children.Clear();
            foreach (var group in groups) _list.Children.Add(Entry(group.ToList()));
            if (groups.Count > 0) return;
            var empty = new StackPanel { Margin = new Thickness(12, 22, 12, 0), MaxWidth = 520, HorizontalAlignment = HorizontalAlignment.Left };
            foreach (var line in new[]
            {
                Words.T("Close this window whenever you like. It keeps watching from its icon next to the clock.", "Bu pencereyi istediğin zaman kapat. Saatin yanındaki simgesinden izlemeyi sürdürür."),
                Words.T("What you open yourself is not listed. What you type is never looked at, and nothing is saved or sent.", "Kendi açtıkların listelenmez. Ne yazdığına hiç bakılmaz; hiçbir şey kaydedilmez ya da gönderilmez."),
            }) empty.Children.Add(Ui.Text(line, 15, "Muted", null, new Thickness(0, 0, 0, 12)));
            _list.Children.Add(empty);
        }

        private static string Time(DateTime utc) { return utc.ToLocalTime().ToString("HH:mm"); }

        private void DrawTime()
        {
            _time.Children.Clear();
            double width = _time.ActualWidth;
            if (width < 50) return;
            var now = _clock();
            var from = now - _since < TimeSpan.FromMinutes(10) ? now.AddMinutes(-10) : _since;
            Func<DateTime, double> x = t => (t - from).TotalSeconds / (now - from).TotalSeconds * width;
            Action<double, double, double, double, double> bar = (left, top, w, h, opacity) =>
            {
                var r = new Rectangle { Width = w, Height = h, Opacity = opacity, RadiusX = Math.Min(2, w / 2), RadiusY = Math.Min(2, w / 2) };
                r.SetResourceReference(Shape.FillProperty, "Black");
                Canvas.SetLeft(r, left);
                Canvas.SetTop(r, top);
                _time.Children.Add(r);
            };
            bar(Math.Max(0, x(_since)), 39, width - Math.Max(0, x(_since)), 2, 1);
            // as many times below as fit without touching
            var steps = new[] { 2, 5, 10, 15, 30, 60, 120, 180, 360, 720, 1440, 2880, 10080 };
            int step = steps.FirstOrDefault(m => m / (now - from).TotalMinutes * width > 76);
            if (step == 0) step = steps.Last();
            var local = from.ToLocalTime();
            var first = local.Date.AddMinutes(Math.Ceiling((local - local.Date).TotalMinutes / step) * step);
            for (var t = first; t <= now.ToLocalTime(); t = t.AddMinutes(step))
            {
                double at = x(t.ToUniversalTime());
                if (at < 0 || at > width - 34) continue;
                bar(at, 39, 1, 7, 1);
                var label = Ui.Text(t.ToString("HH:mm"), 12, "Black");
                Canvas.SetLeft(label, at);
                Canvas.SetTop(label, 48);
                _time.Children.Add(label);
            }
            foreach (var e in _events)
            {
                double left = x(e.When), stay = e.Lasted == null ? width - left : Math.Max(0, x(e.When + e.Lasted.Value) - left);
                bool flash = e.Kind == Kind.Flashed;
                bool chosen = _open == null || _open == Key(e);
                var mark = new Rectangle { Width = Math.Max(flash ? 3 : 7, Math.Min(stay, width)), Height = flash ? 16 : 30, RadiusX = 1.5, RadiusY = 1.5, Opacity = chosen ? 1 : 0.3, ToolTip = Time(e.When) + "  " + Called(e.Owner) + ", " + Words.What(e) + ", " + Words.Lasted(e) };
                mark.SetResourceReference(Shape.FillProperty, "Black");
                Canvas.SetLeft(mark, Math.Min(left, width - mark.Width));
                Canvas.SetTop(mark, 39 - mark.Height);
                _time.Children.Add(mark);
            }
        }

        /// <summary>The name its maker gave to a program, "Printer Helper" says more than "prnhlp32.exe".</summary>
        private string Called(Owner owner)
        {
            string name;
            if (_names.TryGetValue(owner.Path, out name)) return name;
            name = owner.Name;
            try
            {
                if (File.Exists(owner.Path))
                {
                    var given = FileVersionInfo.GetVersionInfo(owner.Path).FileDescription;
                    if (!string.IsNullOrWhiteSpace(given) && given.Length < 60) name = given.Trim();
                }
            }
            catch (IOException) { }
            _names[owner.Path] = name;
            return name;
        }

        private UIElement Entry(List<Event> events)
        {
            var last = events[0];
            var key = Key(last);
            bool open = _open == key;
            var all = new StackPanel();
            var row = new Grid();
            foreach (var width in new[] { new GridLength(52), new GridLength(1, GridUnitType.Star), GridLength.Auto, new GridLength(26) }) row.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
            var icon = Ui.ProgramIcon(last.Owner.Path);
            FrameworkElement picture;
            if (icon != null)
            {
                picture = new Image { Source = icon, Width = 32, Height = 32 };
                RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.HighQuality);
            }
            else picture = Ui.Icon("M4,5 L20,5 L20,19 L4,19 Z M4,9 L20,9", 32, "Muted", 1.3);
            picture.HorizontalAlignment = HorizontalAlignment.Left;
            row.Children.Add(picture);

            var middle = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            middle.Children.Add(Ui.Text(Called(last.Owner), 16, "Ink", FontWeights.SemiBold));
            middle.Children.Add(Ui.Text(Words.Sentence(last), 14, "Muted"));
            Grid.SetColumn(middle, 1);
            row.Children.Add(middle);

            var right = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 14, 0) };
            var time = Ui.Text(Time(last.When), 16, "Ink");
            time.HorizontalAlignment = HorizontalAlignment.Right;
            right.Children.Add(time);
            if (events.Count > 1)
            {
                var times = Ui.Text(string.Format(Words.T("{0} times", "{0} kez"), events.Count), 14, "Bad", FontWeights.SemiBold);
                times.HorizontalAlignment = HorizontalAlignment.Right;
                right.Children.Add(times);
            }
            Grid.SetColumn(right, 2);
            row.Children.Add(right);
            var arrow = Ui.Icon(Ui.Down, 20, "Muted");
            arrow.RenderTransformOrigin = new Point(0.5, 0.5);
            if (open) arrow.RenderTransform = new RotateTransform(180);
            Grid.SetColumn(arrow, 3);
            row.Children.Add(arrow);

            var button = new Button { Content = row, Padding = new Thickness(12, 12, 8, 12) };
            button.SetResourceReference(StyleProperty, "Row");
            System.Windows.Automation.AutomationProperties.SetName(button, Called(last.Owner) + ", " + Words.Sentence(last));
            button.Click += (s, e) =>
            {
                _open = open ? null : key;
                Draw();
            };
            all.Children.Add(button);
            if (open) all.Children.Add(Details(last));
            var line = new Border { Height = 1, Margin = new Thickness(12, 4, 12, 4) };
            line.SetResourceReference(Border.BackgroundProperty, "Line");
            all.Children.Add(line);
            return all;
        }

        private UIElement Details(Event e)
        {
            var all = new StackPanel { Margin = new Thickness(64, 2, 34, 16) };
            all.Children.Add(Ui.Text(Judge.Advice(e), 15, "Ink", null, new Thickness(0, 0, 0, 14)));
            Action<string, string, bool> fact = (name, value, code) =>
            {
                if (string.IsNullOrEmpty(value)) return;
                var row = new Grid { Margin = new Thickness(0, 0, 0, 7) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(104) });
                row.ColumnDefinitions.Add(new ColumnDefinition());
                row.Children.Add(Ui.Text(name, 14, "Muted"));
                var text = code ? Ui.Code(value, 13) : Ui.Text(value, 14, "Ink");
                Grid.SetColumn(text, 1);
                row.Children.Add(text);
                all.Children.Add(row);
            };
            fact(Words.T("Started by", "Başlatan"), Judge.Source(e.Owner), false);
            fact(Words.T("Command", "Komut"), e.Owner.Command, true);
            fact(Words.T("File", "Dosya"), e.Owner.Path, true);
            fact(Words.T("Window", "Pencere"), e.Title, false);
            var buttons = new WrapPanel { Margin = new Thickness(0, 9, 0, 0) };
            if (e.Task != null) buttons.Children.Add(Space(Ui.Button(Words.T("Open Task Scheduler", "Görev Zamanlayıcı'yı aç"), Ui.Out, "Main", () => Process.Start("taskschd.msc"))));
            buttons.Children.Add(Space(Ui.Button(Words.T("Show the file", "Dosyayı göster"), Ui.Folder, "Quiet", () => { if (File.Exists(e.Owner.Path)) Process.Start("explorer.exe", "/select,\"" + e.Owner.Path + "\""); })));
            buttons.Children.Add(Space(Ui.Button(Words.T("Copy details", "Ayrıntıları kopyala"), Ui.Copy, "Quiet", () => Clipboard.SetText(Words.Details(e)))));
            all.Children.Add(buttons);
            if (SystemParameters.ClientAreaAnimation && _watch != null) all.BeginAnimation(OpacityProperty, new DoubleAnimation(0.2, 1, TimeSpan.FromMilliseconds(180)));
            return all;
        }

        private static Button Space(Button button) { button.Margin = new Thickness(0, 0, 8, 8); return button; }

        /// <summary>Draws the window with made-up events into a file.</summary>
        public static void Picture(string to, bool empty)
        {
            var day = DateTime.Today.ToUniversalTime();
            var window = new MainWindow(false, day.AddHours(19.1)) { _clock = () => day.AddHours(22.4) };
            var scheduler = new Owner { Name = "svchost.exe", Command = "svchost.exe -k netsvcs -p -s Schedule" };
            var updater = new Owner { Name = "updater.exe" };
            var explorer = new Owner { Name = "explorer.exe" };
            Func<string, string, string, Owner, Owner> make = (name, path, command, by) => { var o = new Owner { Name = name, Path = path + name, Command = command }; o.Parents.Add(by); return o; };
            var launcher = make("ExampleLauncher.exe", @"C:\Program Files\Example\", "ExampleLauncher.exe --background", updater);
            var printer = make("PrinterHelper.exe", @"C:\Program Files (x86)\Printer\", "PrinterHelper.exe", explorer);
            var backup = make("cmd.exe", @"C:\Windows\System32\", @"cmd.exe /c C:\Tools\backup.bat", scheduler);
            window._names[launcher.Path] = "Example Launcher";
            window._names[printer.Path] = "Printer Helper";
            Action<double, Kind, Owner, string, string, double> add = (hour, kind, owner, before, title, seconds) => window._events.Insert(0, new Event { When = day.AddHours(hour), Kind = kind, Owner = owner, Before = before, Title = title, Lasted = TimeSpan.FromSeconds(seconds), Task = owner == backup ? @"\Backup" : null });
            if (!empty)
            {
                add(19.5, Kind.Flashed, backup, "game.exe", "", 0.3);
                add(20.02, Kind.Took, launcher, "game.exe", "Winter sale", 41);
                add(20.5, Kind.Flashed, backup, "game.exe", "", 0.3);
                add(21.3, Kind.Took, printer, "game.exe", "Ink is low", 95);
                add(21.5, Kind.Flashed, backup, "game.exe", "", 0.3);
                window._open = Key(window._events[0]);
            }
            window._time.Width = window.Width - 60;
            window.Draw();
            Ui.Save(window, to);
        }
    }

    public static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            if (args.Length == 5 && args[0] == "--picture")
            {
                // or nothing is drawn while no screen is connected
                AppContext.SetSwitch("Switch.System.Windows.Media.ShouldRenderEvenWhenNoDisplayDevicesAreAvailable", true);
                RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
                Words.Turkish = args[2] == "tr";
                Ui.Dark = args[3] == "dark";
                MainWindow.Picture(args[1], args[4] == "empty");
                return 0;
            }
            bool first;
            using (var mutex = new Mutex(true, "whopopped-" + Environment.UserName, out first))
            {
                if (!first)
                {
                    MessageBox.Show(Words.T("whopopped is already running. Look for its icon next to the clock.", "whopopped zaten çalışıyor. Saatin yanındaki simgesine bak."), "whopopped");
                    return 1;
                }
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                new MainWindow(true, DateTime.UtcNow).Show();
                app.Run();
                GC.KeepAlive(mutex);
            }
            return 0;
        }
    }
}
