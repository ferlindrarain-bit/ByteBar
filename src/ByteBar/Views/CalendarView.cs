using System;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;

namespace ByteBar.Views;

/// <summary>Jam besar dan kalender bulanan.</summary>
public sealed class CalendarView : StackPanel
{
    private readonly TextBlock _time = new() { FontSize = 40, FontWeight = FontWeight.Light, Foreground = Tone.B(Tone.Text) };
    private readonly TextBlock _date = Ui.Text("", 14, FontWeight.Medium, Tone.Ash);
    private readonly TextBlock _month = Ui.Text("", 15, FontWeight.SemiBold);
    private readonly UniformGrid _grid = new() { Columns = 7 };
    private readonly TextBlock _note = Ui.Text("", 12, null, Tone.Muted);
    private readonly TextBlock _hijri = Ui.Text("", 12.5, null, Tone.Muted);
    private DateTime _shown;
    /// <summary>Tanggal yang diklik (kosong: hari ini).</summary>
    private DateTime? _picked;
    private DateTime _wheelAt;
    /// <summary>Klik kanan tanggal: pasang pengingat untuk hari itu.</summary>
    public event Action<DateTime>? RemindOn;
    private readonly Avalonia.Threading.DispatcherTimer _tick;

    public CalendarView()
    {
        Width = 340;
        Margin = new Thickness(18, 16, 18, 14);
        Spacing = 4;
        Children.Add(_time);
        Children.Add(_date);
        Children.Add(_hijri);
        Children.Add(_clocks);
        Children.Add(_weather);
        Children.Add(new Border { Height = 10 });
        Children.Add(Ui.Line());
        Children.Add(new Border { Height = 8 });

        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto,Auto") };
        head.Children.Add(_month);
        // Klik nama bulan untuk kembali ke hari ini.
        _month.Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand);
        ToolTip.SetTip(_month, L.T("Kembali ke hari ini", "Back to today"));
        _month.PointerReleased += (_, e) => { if (e.InitialPressMouseButton == Avalonia.Input.MouseButton.Left) GoMonth(Now, true); };
        // Panah kiri dan kanan, Page Up dan Page Down mengganti bulan; Home kembali ke hari ini.
        Focusable = true;
        AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Source is TextBox) return;
            switch (e.Key)
            {
                case Avalonia.Input.Key.Left: case Avalonia.Input.Key.PageUp: GoMonth(_shown.AddMonths(-1)); e.Handled = true; break;
                case Avalonia.Input.Key.Right: case Avalonia.Input.Key.PageDown: GoMonth(_shown.AddMonths(1)); e.Handled = true; break;
                case Avalonia.Input.Key.Up: GoMonth(_shown.AddYears(-1)); e.Handled = true; break;
                case Avalonia.Input.Key.Down: GoMonth(_shown.AddYears(1)); e.Handled = true; break;
                case Avalonia.Input.Key.Home: GoMonth(Now, true); e.Handled = true; break;
            }
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        var today = Ui.FlatText("calendar", L.T("Hari ini", "Today"), () =>
        {
            var n = Now;
            int dir = (n.Year * 12 + n.Month).CompareTo(_shown.Year * 12 + _shown.Month);
            _shown = n; Build();
            if (dir != 0) { Motion.SlideIn(_grid, dir); Motion.SlideIn(_month, dir, 10); }
        });
        var prev = Ui.Flat("chevron-left", L.T("Bulan sebelumnya", "Previous month"), () => { _shown = _shown.AddMonths(-1); Build(); Motion.SlideIn(_grid, -1); Motion.SlideIn(_month, -1, 10); }, 16);
        var next = Ui.Flat("chevron-right", L.T("Bulan berikutnya", "Next month"), () => { _shown = _shown.AddMonths(1); Build(); Motion.SlideIn(_grid, 1); Motion.SlideIn(_month, 1, 10); }, 16);
        Grid.SetColumn(today, 1); Grid.SetColumn(prev, 2); Grid.SetColumn(next, 3);
        head.Children.Add(today); head.Children.Add(prev); head.Children.Add(next);
        Children.Add(head);
        Children.Add(new Border { Height = 4 });
        Children.Add(_grid);
        // Roda mouse di atas kalender mengganti bulan, dengan jeda kecil supaya satu putaran tidak melompat jauh.
        _grid.Background = Brushes.Transparent;
        _grid.PointerWheelChanged += (_, e) =>
        {
            if (DateTime.UtcNow - _wheelAt < TimeSpan.FromMilliseconds(180) || e.Delta.Y == 0) { e.Handled = true; return; }
            _wheelAt = DateTime.UtcNow;
            int dir = e.Delta.Y < 0 ? 1 : -1;
            // Shift + roda: lompat setahun.
            _shown = (e.KeyModifiers & Avalonia.Input.KeyModifiers.Shift) != 0 ? _shown.AddYears(dir) : _shown.AddMonths(dir); Build();
            Motion.SlideIn(_grid, dir); Motion.SlideIn(_month, dir, 10);
            e.Handled = true;
        };
        Children.Add(new Border { Height = 6 });
        Children.Add(_note);
        Children.Add(_rem);
        Children.Add(_notes);
        Children.Add(new Border { Height = 10 });
        Children.Add(Ui.Line());
        Children.Add(new Border { Height = 10 });
        Children.Add(_focus);

        _tick = new Avalonia.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _tick.Tick += (_, _) => { UpdateTime(); UpdateFocus(); if (DateTime.Now.Second == 0) { if (_rem.IsVisible) BuildReminders(); if (_clocks.IsVisible) BuildClocks(); } };
        AttachedToVisualTree += (_, _) => { _tick.Start(); UpdateTime(); BuildFocus(); BuildWeather(); BuildReminders(); BuildNotes(); BuildClocks(); Services.WorldClockPins.Changed += BuildClocks; Services.FocusTimer.Changed += BuildFocus; Services.Weather.Changed += OnWeather; Services.Reminders.Changed += BuildReminders; Services.Reminders.Changed += Build; Services.Notes.Changed += BuildNotes; };
        DetachedFromVisualTree += (_, _) => { _tick.Stop(); Services.FocusTimer.Changed -= BuildFocus; Services.Weather.Changed -= OnWeather; Services.Reminders.Changed -= BuildReminders; Services.Reminders.Changed -= Build; Services.Notes.Changed -= BuildNotes; Services.WorldClockPins.Changed -= BuildClocks; };
        Reset();
    }

    // ---------- Cuaca ----------
    private readonly Grid _weather = new() { ColumnDefinitions = new ColumnDefinitions("Auto,Auto,*,Auto"), Margin = new Thickness(0, 14, 0, 0) };

    private void OnWeather() => Avalonia.Threading.Dispatcher.UIThread.Post(BuildWeather);

    private void BuildWeather()
    {
        _weather.Children.Clear();
        var w = Services.Weather.Current;
        _weather.IsVisible = w != null && Settings.Current.WeatherOn;
        if (w == null) return;

        var icon = new WeatherIcon(34) { VerticalAlignment = VerticalAlignment.Center };
        icon.Set(w.Code, w.IsDay);
        _weather.Children.Add(icon);

        var temp = new TextBlock { Text = Services.Weather.Deg(w.Temp), FontSize = 28, FontWeight = FontWeight.Light, Foreground = Tone.B(Tone.Text), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 10, 0) };
        Grid.SetColumn(temp, 1);
        _weather.Children.Add(temp);

        var txt = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
        txt.Children.Add(Ui.Text(Services.Weather.Label(w.Code), 13, FontWeight.SemiBold));
        var sub = w.Place;
        if (w.Days.Count > 0) sub += L.T($", {Services.Weather.Deg(w.Days[0].Max)} / {Services.Weather.Deg(w.Days[0].Min)}", $", {Services.Weather.Deg(w.Days[0].Max)} / {Services.Weather.Deg(w.Days[0].Min)}");
        var subT = Ui.Text(sub, 12, null, Tone.Muted);
        subT.TextTrimming = TextTrimming.CharacterEllipsis;
        txt.Children.Add(subT);
        Grid.SetColumn(txt, 2);
        _weather.Children.Add(txt);

        var days = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        foreach (var d in w.Days.Skip(1).Take(3))
        {
            var col = new StackPanel { Width = 40, Spacing = 2 };
            col.Children.Add(new TextBlock { Text = d.Date.ToString("ddd", L.Culture), FontSize = 11, Foreground = Tone.B(Tone.Muted), HorizontalAlignment = HorizontalAlignment.Center });
            var di = new WeatherIcon(20) { HorizontalAlignment = HorizontalAlignment.Center };
            di.Set(d.Code, true);
            col.Children.Add(di);
            col.Children.Add(new TextBlock { Text = Services.Weather.Deg(d.Max), FontSize = 11.5, FontWeight = FontWeight.SemiBold, Foreground = Tone.B(Tone.Text), HorizontalAlignment = HorizontalAlignment.Center });
            ToolTip.SetTip(col, $"{d.Date.ToString("dddd, d MMMM", L.Culture)}: {Services.Weather.Label(d.Code)}, {Services.Weather.Deg(d.Max)} / {Services.Weather.Deg(d.Min)}");
            days.Children.Add(col);
        }
        Grid.SetColumn(days, 3);
        _weather.Children.Add(days);
    }

    // ---------- Pengingat ----------
    private readonly StackPanel _rem = new() { Spacing = 2 };

    private void BuildReminders()
    {
        _rem.Children.Clear();
        var all = Services.Reminders.All;
        _rem.IsVisible = all.Count > 0;
        if (all.Count == 0) return;
        _rem.Children.Add(new Border { Height = 10 });
        _rem.Children.Add(Ui.Line());
        _rem.Children.Add(new Border { Height = 8 });
        var now = DateTime.Now;
        foreach (var r in all.Take(3))
        {
            var rr = r;
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), Margin = new Thickness(0, 2, 0, 2) };
            g.Children.Add(new GlyphIcon("bell", 16, Tone.Accent) { VerticalAlignment = VerticalAlignment.Center });
            var t = new StackPanel { Margin = new Thickness(10, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            var name = Ui.Text(r.Text.Length > 0 ? r.Text : L.T("Pengingat", "Reminder"), 13, FontWeight.SemiBold);
            name.TextTrimming = TextTrimming.CharacterEllipsis;
            t.Children.Add(name);
            var when = r.When.ToLocalTime();
            var rp = Services.Reminders.RepeatText(r);
            t.Children.Add(Ui.Text($"{Services.Reminders.WhenText(when, now)}, {Services.Reminders.InText(when - now)}" + (rp.Length > 0 ? $", {rp}" : ""), 11.5, null, Tone.Muted));
            Grid.SetColumn(t, 1);
            g.Children.Add(t);
            var x = Ui.Flat("close", L.T("Batalkan pengingat", "Cancel reminder"), () => Services.Reminders.Remove(rr), 14);
            x.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(x, 2);
            g.Children.Add(x);
            _rem.Children.Add(g);
        }
        if (all.Count > 3)
            _rem.Children.Add(Ui.Text(L.T($"dan {all.Count - 3} pengingat lagi", $"and {all.Count - 3} more"), 11.5, null, Tone.Muted));
    }

    // ---------- Jam kota lain ----------
    private readonly StackPanel _clocks = new() { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 12, 0, 0) };

    private void BuildClocks()
    {
        _clocks.Children.Clear();
        var list = Settings.Current.WorldClocks;
        var utc = DateTime.UtcNow;
        foreach (var label in list)
        {
            if (!Services.WorldClock.At(label, utc, out var time, out var day, out var gap)) continue;
            int off = Services.WorldClock.OffsetMinutes(label, utc);
            int a = Math.Abs(off);
            var offText = off == 0 ? L.T("sama", "same") : (off > 0 ? "+" : "−") + (a % 60 == 0 ? L.T($"{a / 60} jam", $"{a / 60} h") : L.T($"{a / 60}.{a % 60:00} jam", $"{a / 60}:{a % 60:00} h"));
            var sp = new StackPanel { Spacing = 1 };
            sp.Children.Add(Ui.Text(label, 11, FontWeight.Medium, Tone.Muted));
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            row.Children.Add(Ui.Text(time, 15, FontWeight.SemiBold));
            var o = Ui.Text(offText, 10.5, null, Tone.Muted);
            o.VerticalAlignment = VerticalAlignment.Bottom;
            o.Margin = new Thickness(0, 0, 0, 2);
            row.Children.Add(o);
            sp.Children.Add(row);
            var b = new Border { Padding = new Thickness(10, 6), CornerRadius = new CornerRadius(10), Background = new SolidColorBrush(Tone.Hair(0.06)), Child = sp };
            ToolTip.SetTip(b, L.T($"{label}: {day}, {gap}. Ketik \"jam {label.ToLowerInvariant()}\" di Start lalu Enter untuk melepasnya.", $"{label}: {day}, {gap}. Type \"time in {label.ToLowerInvariant()}\" in Start and press Enter to remove it."));
            var lbl = label;
            var menu = new ContextMenu();
            var rm = new MenuItem { Header = L.T("Lepas dari kalender", "Remove from calendar") };
            rm.Click += (_, _) => Services.WorldClockPins.Toggle(lbl);
            menu.ItemsSource = new[] { rm };
            b.ContextMenu = menu;
            _clocks.Children.Add(b);
        }
        _clocks.IsVisible = _clocks.Children.Count > 0;
    }

    // ---------- Catatan ----------
    private readonly StackPanel _notes = new() { Spacing = 2 };

    private void FocusNoteBox()
    {
        foreach (var c in _notes.Children)
            if (c is Border b && b.Child is TextBox tb) { tb.Focus(); return; }
    }

    private void BuildNotes()
    {
        _notes.Children.Clear();
        var all = Services.Notes.All;
        _notes.IsVisible = true;
        _notes.Children.Add(new Border { Height = 10 });
        _notes.Children.Add(Ui.Line());
        _notes.Children.Add(new Border { Height = 8 });
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(0, 0, 0, 2) };
        head.Children.Add(Ui.Text(L.T("Catatan", "Notes"), 13, FontWeight.SemiBold));
        var hint = Ui.Text(all.Count > 0 ? L.T("Klik bulatan kalau sudah beres", "Tick the circle when it's done") : "", 11, null, Tone.Muted);
        hint.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(hint, 1);
        head.Children.Add(hint);
        _notes.Children.Add(head);
        foreach (var n in all.Take(3))
        {
            var nn = n;
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), Margin = new Thickness(0, 3, 0, 3) };
            var dot = new Border
            {
                Width = 16, Height = 16, CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1.5),
                BorderBrush = new SolidColorBrush(Tone.Ash), Background = Brushes.Transparent, VerticalAlignment = VerticalAlignment.Center,
                Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
            };
            ToolTip.SetTip(dot, L.T("Tandai beres dan hapus", "Mark done and remove"));
            dot.PointerEntered += (_, _) => dot.Background = new SolidColorBrush(Tone.WithAlpha(Tone.Accent, 0.35));
            dot.PointerExited += (_, _) => dot.Background = Brushes.Transparent;
            var t = Ui.Text(n.Text, 13, null, Tone.Text);
            bool ticked = false;
            dot.PointerReleased += (_, e) =>
            {
                if (e.InitialPressMouseButton != Avalonia.Input.MouseButton.Left || ticked) return;
                ticked = true;
                // Bulatan terisi dan dicentang, tulisan dicoret, lalu barisnya pelan-pelan menghilang.
                dot.Background = new SolidColorBrush(Tone.Accent);
                dot.BorderBrush = new SolidColorBrush(Tone.Accent);
                dot.Child = new GlyphIcon("check", 11, Tone.OnAccent) { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                t.TextDecorations = TextDecorations.Strikethrough;
                t.Foreground = new SolidColorBrush(Tone.Muted);
                Motion.FadeAway(g, () => Services.Notes.Remove(nn));
            };
            dot.PointerExited += (_, _) => { if (ticked) dot.Background = new SolidColorBrush(Tone.Accent); };
            g.Children.Add(dot);
            t.TextTrimming = TextTrimming.CharacterEllipsis;
            t.Margin = new Thickness(10, 0, 0, 0);
            t.VerticalAlignment = VerticalAlignment.Center;
            ToolTip.SetTip(t, n.Text);
            Grid.SetColumn(t, 1);
            g.Children.Add(t);
            _notes.Children.Add(g);
        }
        // Tulis catatan langsung di kalender.
        var box = new TextBox { Watermark = L.T("Tulis catatan baru, lalu Enter", "Write a new note, then Enter"), FontSize = 13, Classes = { "search" }, MaxLength = 200 };
        var frame = new Border
        {
            Background = new SolidColorBrush(Tone.Hair(0.05)), CornerRadius = new CornerRadius(9), Padding = new Thickness(10, 0), Height = 34, Child = box,
            Margin = new Thickness(0, 6, 0, 0), BorderThickness = new Thickness(1), BorderBrush = Brushes.Transparent,
        };
        box.VerticalAlignment = VerticalAlignment.Center;
        box.GotFocus += (_, _) => frame.BorderBrush = new SolidColorBrush(Tone.WithAlpha(Tone.Accent, 0.8));
        box.LostFocus += (_, _) => frame.BorderBrush = Brushes.Transparent;
        box.KeyDown += (_, e) =>
        {
            if (e.Key != Avalonia.Input.Key.Enter) return;
            var text = (box.Text ?? "").Trim();
            e.Handled = true;
            if (text.Length == 0) return;
            box.Text = "";
            Services.Notes.Add(text);
            Avalonia.Threading.Dispatcher.UIThread.Post(() => { if (_notes.Children.LastOrDefault() is Border b && b.Child is TextBox tb) tb.Focus(); else FocusNoteBox(); });
        };
        _notes.Children.Add(frame);
        if (all.Count > 3)
            _notes.Children.Add(Ui.Text(L.T($"dan {all.Count - 3} catatan lagi. Ketik \"catatan\" di Start untuk melihat semua.", $"and {all.Count - 3} more. Type \"notes\" in Start to see them all."), 11.5, null, Tone.Muted));
    }

    // ---------- Fokus ----------
    private readonly StackPanel _focus = new() { Spacing = 8 };
    private TextBlock? _focusLeft;
    private Border? _focusFill;

    /// <summary>Tombol pil kecil untuk pilihan fokus.</summary>
    private static Border Chip(string text, Action run, bool strong = false)
    {
        var b = new Border
        {
            Classes = { "row" },
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(12, 6),
            Background = new SolidColorBrush(strong ? Tone.Bone : Tone.Hair(0.07)),
            Child = Ui.Text(text, 12.5, FontWeight.SemiBold, strong ? Colors.Black : Tone.Text),
            Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
        };
        b.PointerReleased += (_, e) => { if (e.InitialPressMouseButton == Avalonia.Input.MouseButton.Left) run(); };
        return b;
    }

    public void BuildFocus()
    {
        _focus.Children.Clear();
        _focusLeft = null;
        _focusFill = null;
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var title = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        var chips = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        if (Services.FocusTimer.Running)
        {
            _focusLeft = Ui.Text("", 15, FontWeight.SemiBold, Tone.Accent);
            title.Children.Add(_focusLeft);
            title.Children.Add(Ui.Text(L.T("Fokus berjalan. Aplikasi yang minta perhatian ditandai nanti.", "Focus is on. Apps asking for attention will wait."), 11.5, null, Tone.Muted));
            chips.Children.Add(Chip(L.T("+5 menit", "+5 min"), () => Services.FocusTimer.Extend(5)));
            chips.Children.Add(Chip(L.T("Berhenti", "Stop"), Services.FocusTimer.Stop));
        }
        else
        {
            title.Children.Add(Ui.Text(L.T("Fokus", "Focus"), 15, FontWeight.SemiBold));
            title.Children.Add(Ui.Text(L.T("Bar menghitung mundur dan menahan gangguan.", "The bar counts down and holds back distractions."), 11.5, null, Tone.Muted));
            foreach (var m in Services.FocusTimer.Choices)
            {
                int mm = m;
                chips.Children.Add(Chip(m.ToString(), () => Services.FocusTimer.Start(mm), m == 25));
            }
            var unit = Ui.Text(L.T("menit", "min"), 11.5, null, Tone.Muted);
            unit.VerticalAlignment = VerticalAlignment.Center;
            unit.Margin = new Thickness(2, 0, 0, 0);
            chips.Children.Add(unit);
        }
        ((TextBlock)title.Children[^1]).TextWrapping = TextWrapping.Wrap;
        ((TextBlock)title.Children[^1]).MaxWidth = Services.FocusTimer.Running ? 150 : 150;
        ((TextBlock)title.Children[^1]).HorizontalAlignment = HorizontalAlignment.Left;
        head.Children.Add(title);
        Grid.SetColumn(chips, 1);
        head.Children.Add(chips);
        _focus.Children.Add(head);
        if (Services.FocusTimer.Running)
        {
            _focusFill = new Border { Height = 4, CornerRadius = new CornerRadius(2), Background = Tone.B(Tone.Accent), HorizontalAlignment = HorizontalAlignment.Left };
            _focus.Children.Add(new Border
            {
                Height = 4, CornerRadius = new CornerRadius(2), Background = new SolidColorBrush(Tone.Hair(0.08)),
                Child = _focusFill, Margin = new Thickness(0, 2, 0, 0),
            });
        }
        UpdateFocus();
    }

    private void UpdateFocus()
    {
        if (_focusLeft == null) return;
        if (!Services.FocusTimer.Running) { BuildFocus(); return; }
        _focusLeft.Text = Services.FocusTimer.LeftText + L.T(" lagi", " left");
        if (_focusFill != null) _focusFill.Width = Math.Max(4, (Width - 36) * Services.FocusTimer.Progress);
    }

    private static DateTime Now => ClockButton.Now();
    private static CultureInfo C => ClockButton.Culture;

    public void Reset()
    {
        _picked = null;
        Avalonia.Threading.Dispatcher.UIThread.Post(() => Focus(), Avalonia.Threading.DispatcherPriority.Input);
        _shown = Now;
        UpdateTime();
        Build();
    }

    private void UpdateTime()
    {
        var n = Now;
        _time.Text = Settings.Current.Clock12 ? n.ToString("h:mm:ss tt", CultureInfo.InvariantCulture) : n.ToString("HH:mm:ss", C);
        var hj = Settings.Current.ShowHijri ? Services.Commands.Hijri(n.Date) : null;
        _hijri.IsVisible = hj != null;
        _hijri.Text = hj ?? "";
        var d = n.ToString("dddd, d MMMM yyyy", C);
        _date.Text = char.ToUpper(d[0]) + d[1..];
    }

    private void Build()
    {
        var n = Now.Date;
        var m = _shown.ToString("MMMM yyyy", C);
        _month.Text = char.ToUpper(m[0]) + m[1..];
        _grid.Children.Clear();
        bool weeks = Settings.Current.ShowWeekNumbers;
        _grid.Columns = weeks ? 8 : 7;
        var names = C.DateTimeFormat.AbbreviatedDayNames; // Minggu dulu
        bool mon = Settings.Current.WeekStartsMonday;
        if (weeks) _grid.Children.Add(new TextBlock { Text = L.T("Mg", "Wk"), FontSize = 10.5, FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, Foreground = Tone.B(Tone.WithAlpha(Tone.Muted, 0.7)), Margin = new Thickness(0, 5, 0, 6) });
        for (int i = 0; i < 7; i++)
        {
            int di = mon ? (i + 1) % 7 : i;
            var t = names[di];
            if (t.Length > 3) t = t[..3];
            _grid.Children.Add(new TextBlock
            {
                Text = t, FontSize = 11.5, FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center,
                Foreground = Tone.B(di == 0 ? Tone.Danger : Tone.Muted), Margin = new Thickness(0, 4, 0, 6),
            });
        }
        // Hari yang punya pengingat diberi titik kecil di bawah angkanya.
        var remDays = Services.Reminders.All.Select(r => r.When.ToLocalTime().Date).ToHashSet();
        bool holidays = Settings.Current.ShowHolidays;
        var first = new DateTime(_shown.Year, _shown.Month, 1);
        var start = first.AddDays(-(mon ? ((int)first.DayOfWeek + 6) % 7 : (int)first.DayOfWeek));
        double cellW = weeks ? 34 : 36;
        for (int i = 0; i < 42; i++)
        {
            var d = start.AddDays(i);
            if (weeks && i % 7 == 0)
                _grid.Children.Add(new TextBlock { Text = ISOWeek.GetWeekOfYear(mon ? d : d.AddDays(1)).ToString(), FontSize = 10.5, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Foreground = Tone.B(Tone.WithAlpha(Tone.Muted, 0.6)) });
            bool inMonth = d.Month == _shown.Month;
            bool isToday = d == n;
            bool picked = _picked == d && !isToday;
            var hol = holidays ? Services.Holidays.On(d) : null;
            var col = isToday ? Tone.OnAccent : !inMonth ? Color.Parse("#4A4A46") : d.DayOfWeek == DayOfWeek.Sunday || hol != null ? Tone.Danger : Tone.Text;
            var tb = new TextBlock
            {
                Text = d.Day.ToString(), FontSize = 13, FontWeight = isToday || hol != null && inMonth ? FontWeight.Bold : FontWeight.Normal,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Foreground = Tone.B(col),
            };
            var inner = new Panel { Children = { tb } };
            if (remDays.Contains(d))
                inner.Children.Add(new Border
                {
                    Width = 4, Height = 4, CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(0, 0, 0, 4), Background = Tone.B(isToday ? Tone.OnAccent : inMonth ? Tone.Accent : Tone.WithAlpha(Tone.Accent, 0.4)),
                });
            var cell = new Border
            {
                Width = cellW, Height = 36, CornerRadius = new CornerRadius(18), Child = inner, Margin = new Thickness(0, 1),
                Background = isToday ? Tone.B(Tone.Accent) : Brushes.Transparent,
                BorderBrush = Tone.B(Tone.WithAlpha(Tone.Accent, 0.9)), BorderThickness = new Thickness(picked ? 1.5 : 0),
            };
            if (!isToday) cell.Classes.Add("row");
            var tip = Services.DatePhrase.Long(d) + (hol != null ? "\n" + hol : "");
            ToolTip.SetTip(cell, tip);
            var dd = d;
            cell.PointerReleased += (_, e) =>
            {
                if (e.InitialPressMouseButton == Avalonia.Input.MouseButton.Left) Pick(dd);
            };
            // Klik dua kali: pasang pengingat di tanggal itu.
            cell.DoubleTapped += (_, _) => RemindOn?.Invoke(dd);
            var menu = new ContextMenu();
            var mi = new MenuItem { Header = L.T("Pasang pengingat di tanggal ini", "Set a reminder on this day") };
            mi.Click += (_, _) => RemindOn?.Invoke(dd);
            menu.ItemsSource = new[] { mi };
            cell.ContextMenu = menu;
            _grid.Children.Add(cell);
        }
        _note.Text = NoteFor(_picked, n);
    }

    private void GoMonth(DateTime target, bool clearPick = false)
    {
        int dir = (target.Year * 12 + target.Month).CompareTo(_shown.Year * 12 + _shown.Month);
        if (clearPick) _picked = null;
        _shown = target;
        Build();
        if (dir != 0) { Motion.SlideIn(_grid, dir); Motion.SlideIn(_month, dir, 10); }
    }

    private void Pick(DateTime d)
    {
        // Klik tanggal dari bulan sebelah juga memindahkan kalendernya.
        int dir = (d.Year * 12 + d.Month).CompareTo(_shown.Year * 12 + _shown.Month);
        _picked = _picked == d ? null : d;
        if (dir != 0) _shown = new DateTime(d.Year, d.Month, 1);
        Build();
        if (dir != 0) { Motion.SlideIn(_grid, dir); Motion.SlideIn(_month, dir, 10); }
    }

    /// <summary>Baris di bawah kalender: keterangan tanggal yang diklik, atau minggu ini dan libur terdekat.</summary>
    private static string NoteFor(DateTime? picked, DateTime n)
    {
        if (picked is { } p && p != n)
        {
            var bits = Services.DatePhrase.Long(p) + ", " + Services.DatePhrase.Relative(p, n);
            var hol = Settings.Current.ShowHolidays ? Services.Holidays.On(p) : null;
            if (hol != null) bits += ". " + hol;
            if (Settings.Current.ShowHijri && Services.Commands.Hijri(p) is { } hp) bits += ". " + hp;
            if (Settings.Current.ShowJavanese) bits += ". " + Services.Commands.Weton(p) + L.T(", ", ", ") + Services.Commands.MoonPhase(p);
            int rc = Services.Reminders.All.Count(r => r.When.ToLocalTime().Date == p);
            if (rc > 0) bits += L.T($". {rc} pengingat", $". {rc} reminder{(rc > 1 ? "s" : "")}");
            return bits + ".";
        }
        int week = ISOWeek.GetWeekOfYear(n);
        var ny = new DateTime(n.Year + 1, 1, 1);
        if (Settings.Current.ShowJavanese)
        {
            var wt = $"{Services.Commands.Weton(n)}, {Services.Commands.MoonPhase(n)}";
            return L.T($"Minggu ke-{week}. {wt}.", $"Week {week}. {wt}.");
        }
        var hToday = Settings.Current.ShowHolidays ? Services.Holidays.On(n) : null;
        if (hToday != null) return L.T($"Hari ini {hToday}. Minggu ke-{week}.", $"Today is {hToday}. Week {week}.");
        if (Settings.Current.ShowHolidays)
        {
            var (hd, hn) = Services.Holidays.Upcoming(n.AddDays(1), 1).FirstOrDefault();
            if (hn != null && (hd - n).TotalDays <= 45)
                return L.T($"Minggu ke-{week}. {hn} {Services.DatePhrase.Relative(hd, n)}.", $"Week {week}. {hn} {Services.DatePhrase.Relative(hd, n)}.");
        }
        return L.T($"Minggu ke-{week}. {(ny - n).Days} hari lagi menuju {ny.Year}.", $"Week {week}. {(ny - n).Days} days until {ny.Year}.");
    }
}
