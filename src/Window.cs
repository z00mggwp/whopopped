using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace WhoPopped
{
    public sealed class Window : Form
    {
        private readonly ListView _list = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false, BorderStyle = BorderStyle.None };
        private readonly TextBox _details = new TextBox { Dock = DockStyle.Bottom, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BorderStyle = BorderStyle.None, BackColor = Color.FromArgb(247, 247, 245), Height = 190 };
        private readonly Label _status = new Label { Dock = DockStyle.Top, AutoSize = false, Height = 40, Padding = new Padding(12, 0, 12, 0), TextAlign = ContentAlignment.MiddleLeft, BackColor = Color.White };
        private readonly NotifyIcon _tray;
        private readonly Watch _watch;
        private bool _quit;

        public Window(bool live)
        {
            Text = "whopopped";
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Segoe UI", 10);
            ClientSize = new Size(860, 520);
            StartPosition = FormStartPosition.CenterScreen;
            foreach (var column in new[] { Words.T("Time", "Saat"), Words.T("Program", "Program"), Words.T("What happened", "Ne oldu"), Words.T("How long", "Ne kadar"), Words.T("Started by", "Başlatan") }) _list.Columns.Add(column);
            var widths = new[] { 90, 230, 160, 110, 230 };
            for (int i = 0; i < widths.Length; i++) _list.Columns[i].Width = widths[i];
            Controls.Add(_list);
            Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = Color.LightGray });
            Controls.Add(_details);
            Controls.Add(_status);
            _list.SelectedIndexChanged += (s, e) => Selected();
            var menu = new ContextMenuStrip();
            menu.Items.Add(Words.T("Copy details", "Ayrıntıları kopyala"), null, (s, e) => { if (_details.TextLength > 0) Clipboard.SetText(_details.Text); });
            menu.Items.Add(Words.T("Show the file", "Dosyayı göster"), null, (s, e) => ShowFile());
            menu.Items.Add(Words.T("Clear the list", "Listeyi temizle"), null, (s, e) => { _list.Items.Clear(); _details.Clear(); Count(); });
            _list.ContextMenuStrip = menu;
            Count();
            if (!live) return;
            var trayMenu = new ContextMenuStrip();
            trayMenu.Items.Add(Words.T("Open", "Aç"), null, (s, e) => Open());
            trayMenu.Items.Add(Words.T("Quit", "Çık"), null, (s, e) => { _quit = true; Close(); });
            _tray = new NotifyIcon { Icon = SystemIcons.Information, Text = "whopopped", Visible = true, ContextMenuStrip = trayMenu };
            _tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) Open(); };
            _watch = new Watch();
            _watch.Popped += Add;
            _watch.Changed += e => { foreach (ListViewItem item in _list.Items) if (item.Tag == e) { Fill(item); if (item.Selected) Selected(); break; } };
        }

        public void Add(Event e)
        {
            var item = new ListViewItem(new string[5]) { Tag = e };
            Fill(item);
            _list.Items.Insert(0, item);
            while (_list.Items.Count > 500) _list.Items.RemoveAt(500);
            Count();
            if (_watch == null) return;
            // reading all tasks takes a second, the window must not wait
            var context = TaskScheduler.FromCurrentSynchronizationContext();
            Task.Factory.StartNew(() => Tasks.Find(e.Owner)).ContinueWith(t =>
            {
                if (t.Exception != null || t.Result == null) return;
                e.Task = t.Result;
                if (!IsDisposed && item.Selected) Selected();
            }, context);
        }

        private static void Fill(ListViewItem item)
        {
            var e = (Event)item.Tag;
            var texts = new[] { e.When.ToLocalTime().ToString("HH:mm:ss"), e.Owner.Name, Words.What(e), Words.Lasted(e), Judge.Source(e.Owner) };
            for (int i = 0; i < texts.Length; i++) item.SubItems[i].Text = texts[i];
        }

        private void Count()
        {
            _status.Text = _list.Items.Count == 0 ? Words.T("Watching. Work as usual, and come back here after a window has bothered you.", "İzliyor. Her zamanki gibi çalış, bir pencere seni rahatsız edince buraya dön.")
                : Words.T("Windows that came without you asking for them:", "Sen istemeden gelen pencereler:");
        }

        private void Selected()
        {
            _details.Text = _list.SelectedItems.Count == 0 ? "" : Words.Details((Event)_list.SelectedItems[0].Tag);
        }

        private void ShowFile()
        {
            if (_list.SelectedItems.Count == 0) return;
            var path = ((Event)_list.SelectedItems[0].Tag).Owner.Path;
            if (File.Exists(path)) Process.Start("explorer.exe", "/select,\"" + path + "\"");
        }

        private void Open()
        {
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // the cross only hides it, it has to go on watching
            if (_tray != null && !_quit && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); return; }
            if (_tray != null) { _tray.Dispose(); _watch.Dispose(); }
            base.OnFormClosing(e);
        }

        public static void Picture(string to)
        {
            using (var window = new Window(false) { StartPosition = FormStartPosition.Manual, Location = new Point(-4000, -4000), ShowInTaskbar = false })
            {
                window.Show();
                var day = DateTime.Today.ToUniversalTime();
                var scheduler = new Owner { Name = "svchost.exe", Command = "svchost.exe -k netsvcs -p -s Schedule" };
                var explorer = new Owner { Name = "explorer.exe" };
                Func<string, string, string, Owner, Owner> make = (name, path, command, by) => { var o = new Owner { Name = name, Path = path + name, Command = command }; o.Parents.Add(by); return o; };
                window.Add(new Event { When = day.AddHours(20.21), Kind = Kind.Took, Owner = make("ExampleLauncher.exe", @"C:\Program Files\Example\", "ExampleLauncher.exe --background", explorer), Before = "game.exe", Title = "Winter sale", Lasted = TimeSpan.FromSeconds(41) });
                window.Add(new Event { When = day.AddHours(21.3), Kind = Kind.Took, Owner = make("PrinterHelper.exe", @"C:\Program Files (x86)\Printer\", "PrinterHelper.exe", explorer), Before = "WINWORD.EXE", Title = "Ink is low", Lasted = TimeSpan.FromSeconds(6.2) });
                window.Add(new Event { When = day.AddHours(22.003), Kind = Kind.Flashed, Owner = make("cmd.exe", @"C:\Windows\System32\", @"cmd.exe /c C:\Tools\backup.bat", scheduler), Before = "game.exe", Title = @"C:\Windows\System32\cmd.exe", Lasted = TimeSpan.FromSeconds(0.3), Task = @"\Backup" });
                window._list.Items[0].Selected = true;
                Application.DoEvents();
                using (var image = new Bitmap(window.Width, window.Height))
                {
                    window.DrawToBitmap(image, new Rectangle(0, 0, window.Width, window.Height));
                    image.Save(to);
                }
            }
        }

        [STAThread]
        public static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (args.Length == 3 && args[0] == "--picture") { Words.Turkish = args[2] == "tr"; Picture(args[1]); return 0; }
            bool first;
            using (new Mutex(true, "whopopped-" + Environment.UserName, out first))
            {
                if (!first) { MessageBox.Show(Words.T("whopopped is already running. Look for its icon next to the clock.", "whopopped zaten çalışıyor. Saatin yanındaki simgesine bak.")); return 1; }
                Application.Run(new Window(true));
            }
            return 0;
        }
    }
}
