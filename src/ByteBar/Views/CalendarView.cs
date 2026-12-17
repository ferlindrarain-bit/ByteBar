using System;
using System.Globalization;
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
    private DateTime _shown;
    private readonly Avalonia.Threading.DispatcherTimer _tick;

    public CalendarView()
    {
        Width = 340;
        Margin = new Thickness(18, 16, 18, 14);
        Spacing = 4;
        Children.Add(_time);
        Children.Add(_date);
        Children.Add(new Border { Height = 10 });
        Children.Add(Ui.Line());
        Children.Add(new Border { Height = 8 });

        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto,Auto") };
        head.Children.Add(_month);
        var today = Ui.FlatText("calendar", L.T("Hari ini", "Today"), () => { _shown = Now; Build(); });
        var prev = Ui.Flat("chevron-left", L.T("Bulan sebelumnya", "Previous month"), () => { _shown = _shown.AddMonths(-1); Build(); }, 16);
        var next = Ui.Flat("chevron-right", L.T("Bulan berikutnya", "Next month"), () => { _shown = _shown.AddMonths(1); Build(); }, 16);
        Grid.SetColumn(today, 1); Grid.SetColumn(prev, 2); Grid.SetColumn(next, 3);
        head.Children.Add(today); head.Children.Add(prev); head.Children.Add(next);
        Children.Add(head);
        Children.Add(new Border { Height = 4 });
        Children.Add(_grid);
        Children.Add(new Border { Height = 6 });
        Children.Add(_note);
        Children.Add(new Border { Height = 10 });
        Children.Add(Ui.Line());
        Children.Add(new Border { Height = 10 });
        Children.Add(_focus);

        _tick = new Avalonia.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _tick.Tick += (_, _) => { UpdateTime(); UpdateFocus(); };
        AttachedToVisualTree += (_, _) => { _tick.Start(); UpdateTime(); BuildFocus(); Services.FocusTimer.Changed += BuildFocus; };
        DetachedFromVisualTree += (_, _) => { _tick.Stop(); Services.FocusTimer.Changed -= BuildFocus; };
        Reset();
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
        _shown = Now;
        UpdateTime();
        Build();
    }

    private void UpdateTime()
    {
        var n = Now;
        _time.Text = n.ToString("HH:mm:ss", C);
        var d = n.ToString("dddd, d MMMM yyyy", C);
        _date.Text = char.ToUpper(d[0]) + d[1..];
    }

    private void Build()
    {
        var n = Now.Date;
        var m = _shown.ToString("MMMM yyyy", C);
        _month.Text = char.ToUpper(m[0]) + m[1..];
        _grid.Children.Clear();
        var names = C.DateTimeFormat.AbbreviatedDayNames; // Minggu dulu
        for (int i = 0; i < 7; i++)
        {
            var t = names[i];
            if (t.Length > 3) t = t[..3];
            _grid.Children.Add(new TextBlock
            {
                Text = t, FontSize = 11.5, FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center,
                Foreground = Tone.B(i == 0 ? Tone.Danger : Tone.Muted), Margin = new Thickness(0, 4, 0, 6),
            });
        }
        var first = new DateTime(_shown.Year, _shown.Month, 1);
        var start = first.AddDays(-(int)first.DayOfWeek);
        for (int i = 0; i < 42; i++)
        {
            var d = start.AddDays(i);
            bool inMonth = d.Month == _shown.Month;
            bool isToday = d == n;
            var col = isToday ? Tone.OnAccent : !inMonth ? Color.Parse("#4A4A46") : d.DayOfWeek == DayOfWeek.Sunday ? Tone.Danger : Tone.Text;
            var tb = new TextBlock
            {
                Text = d.Day.ToString(), FontSize = 13, FontWeight = isToday ? FontWeight.Bold : FontWeight.Normal,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Foreground = Tone.B(col),
            };
            var cell = new Border
            {
                Width = 36, Height = 36, CornerRadius = new CornerRadius(18), Child = tb, Margin = new Thickness(0, 1),
                Background = isToday ? Tone.B(Tone.Accent) : Brushes.Transparent,
            };
            if (!isToday) cell.Classes.Add("row");
            cell.CornerRadius = new CornerRadius(18);
            _grid.Children.Add(cell);
        }
        int week = ISOWeek.GetWeekOfYear(n);
        var ny = new DateTime(n.Year + 1, 1, 1);
        _note.Text = L.T($"Minggu ke-{week}. {(ny - n).Days} hari lagi menuju {ny.Year}.", $"Week {week}. {(ny - n).Days} days until {ny.Year}.");
    }
}
