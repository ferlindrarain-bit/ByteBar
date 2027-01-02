using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;

namespace ByteBar.Views;

/// <summary>Tombol satu aplikasi: ikon, garis penanda di bawahnya, dan gerak saat muncul atau hilang.</summary>
public sealed class TaskButton : BarButton
{
    public AppGroup Group { get; set; }
    public Bitmap? Icon { get; set; }
    public double IconPx { get; set; } = 28;

    /// <summary>0 = baru muncul / sedang hilang, 1 = tampil penuh.</summary>
    public readonly Spring Appear = new(0) { Epsilon = 0.002 };
    private readonly Spring _ind = new(0) { Epsilon = 0.05 };
    private readonly Spring _indA = new(0) { Epsilon = 0.005 };
    private readonly Spring _bounce = new(0) { Epsilon = 0.002 };
    public bool Leaving { get; private set; }
    public event Action<TaskButton>? Gone;

    private int _windows;
    private bool _active;
    public bool IsActive => _active;
    private DateTime _launchUntil;

    /// <summary>Aplikasi ini sedang memutar musik atau video (tampil sebagai tiga batang kecil yang bergerak).</summary>
    public bool Playing { get; set; }

    private readonly Spring _drop = new(0) { Epsilon = 0.003 };
    private readonly Spring _mag = new(1) { Epsilon = 0.002 };
    /// <summary>Pembesaran seperti dock: 1 = ukuran biasa. Ikon tumbuh menjauhi tepi layar.</summary>
    public void SetMagnify(double m)
    {
        if (Math.Abs(_mag.Target - m) < 0.004) return;
        // Naik cepat dan luwes, turun sedikit lebih pelan supaya tidak berkedip saat kursor lewat.
        _mag.Set(m, T(m > _mag.Value ? 0.16 : 0.24), 0.86);
        if (!AnimControl.AnimationsEnabled) _mag.Snap(m);
        Kick();
    }
    public double Magnification => _mag.Value;
    private bool _dropOn;
    /// <summary>Ada file yang sedang diseret di atas ikon ini.</summary>
    public bool DropTarget
    {
        get => _dropOn;
        set { if (_dropOn == value) return; _dropOn = value; _drop.Set(value ? 1 : 0, T(0.28), 0.7); Kick(); }
    }

    private bool _attention;
    /// <summary>Jendela aplikasi ini minta perhatian (berkedip di taskbar Windows).</summary>
    public bool Attention
    {
        get => _attention;
        set { if (_attention == value) return; _attention = value; if (value) _attSince = DateTime.UtcNow; Kick(); InvalidateVisual(); }
    }
    private DateTime _attSince;
    public static readonly Color AttentionColor = Color.Parse("#F5C84B");

    public TaskButton(AppGroup g)
    {
        Group = g;
        CanDrag = g.IsPinned;
        Appear.Set(1, T(0.42), 0.72);
        Kick();
    }

    public void SetState(int windows, bool active)
    {
        if (windows > 0) _launchUntil = DateTime.MinValue;
        _windows = windows;
        _active = active;
        double w = active ? 16 : windows > 0 ? 6 : 0;
        _ind.Set(w, T(0.4), 0.7);
        _indA.Set(windows > 0 ? 1 : 0, T(0.25), 1);
        Kick();
    }

    /// <summary>Lompatan kecil saat aplikasi dijalankan, lalu titik berdenyut sampai jendelanya muncul.</summary>
    public void Launched()
    {
        _bounce.Velocity = -70;
        _bounce.Set(0, T(0.42), 0.32);
        _launchUntil = DateTime.UtcNow.AddSeconds(8);
        Kick();
    }

    /// <summary>Lompatan kecil saja, tanpa titik berdenyut (aplikasinya sudah terbuka).</summary>
    public void Bump()
    {
        _bounce.Velocity = -55;
        _bounce.Set(0, T(0.42), 0.32);
        Kick();
    }

    public void Leave()
    {
        if (Leaving) return;
        Leaving = true;
        IsHitTestVisible = false;
        Appear.Set(0, T(0.3), 1);
        Kick();
    }

    protected override bool Step(double dt)
    {
        bool m = base.Step(dt);
        m |= Appear.Step(dt);
        m |= _ind.Step(dt);
        m |= _indA.Step(dt);
        m |= _bounce.Step(dt);
        m |= _drop.Step(dt);
        m |= _mag.Step(dt);
        if (_launchUntil > DateTime.UtcNow) m = true;
        // Denyut perhatian berjalan beberapa detik, setelah itu kapsulnya diam menyala.
        if (_attention && (DateTime.UtcNow - _attSince).TotalSeconds < 6) m = true;
        if (Leaving && Appear.AtRest) { Gone?.Invoke(this); return false; }
        return m;
    }

    /// <summary>Lebar satu slot ikon. Lebar lebih dari ini dipakai untuk nama aplikasi.</summary>
    public double SlotW { get; set; } = 40;
    private static readonly Typeface LabelFace = new("Inter", FontStyle.Normal, FontWeight.Medium);
    private FormattedText? _label;
    private string? _labelFor;

    private FormattedText Label()
    {
        var name = Group.Name ?? "";
        if (_label != null && _labelFor == name) return _label;
        _labelFor = name;
        string text = name;
        FormattedText Make(string t) => new(t, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, LabelFace, 12.5, new SolidColorBrush(Tone.Bone)) { MaxLineCount = 1 };
        var f = Make(text);
        // Nama panjang dipotong dengan elipsis supaya bar tidak melebar tanpa batas.
        while (f.Width > 132 && text.Length > 4) { text = text[..^2].TrimEnd(); f = Make(text + "…"); }
        _label = f;
        return f;
    }

    /// <summary>Tambahan lebar yang dibutuhkan untuk menampilkan nama aplikasi.</summary>
    public double LabelW => Math.Ceiling(Label().Width) + 12;

    protected override void DrawBackground(DrawingContext ctx, Rect r)
    {
        // Sorotan saat hover hanya untuk slot ikon, supaya tidak bertumpuk dengan pelat aplikasi aktif.
        double dp = Math.Clamp(_drop.Value, 0, 1.1);
        if (dp > 0.01)
        {
            // Tempat jatuh file: kotak terang dengan garis aksen, terbaca jelas di atas pelat aktif.
            var rr = new Rect(0, 0, BarView.Vertical ? r.Width : SlotW, r.Height).Deflate(new Thickness(BarView.Vertical ? 4 : 1, BarView.Vertical ? 1 : 4));
            ctx.DrawRectangle(new SolidColorBrush(Tone.WithAlpha(Tone.Accent, 0.16 * dp)),
                new Pen(new SolidColorBrush(Tone.WithAlpha(Tone.Accent, 0.9 * dp)), 1.5), rr, Corner, Corner);
            return;
        }
        if (_active) return;
        DrawHover(ctx, BarView.Vertical ? r.Deflate(new Thickness(6, 1)) : new Rect(0, 0, SlotW, r.Height).Deflate(new Thickness(1, 6)));
    }

    protected override void RenderContent(DrawingContext ctx, Rect r)
    {
        double ap = Math.Clamp(Appear.Value, 0, 1.2);
        if (ap <= 0.01) return;
        double hov = Math.Clamp(HoverS.Value, 0, 1.2);
        double s = (0.6 + 0.4 * ap) * (1 - 0.06 * Math.Max(0, PressS.Value));
        double lift = -1.5 * hov + _bounce.Value * 0.05 - 2 * Math.Clamp(_drop.Value, 0, 1);
        double ip = IconPx;
        // Saat membesar, tepi ikon yang dekat tepi layar tetap di tempat dan ikon tumbuh ke arah sebaliknya.
        double mag = Math.Max(1, _mag.Value);
        s *= mag;
        double grow = (mag - 1) * ip / 2;
        double sw = BarView.Vertical ? r.Width : SlotW;
        double side = 0;
        if (BarView.Vertical) side = Settings.Current.Edge == "Kiri" ? grow : -grow;
        else lift += Settings.Current.FlipSide ? grow : -grow;
        var center = new Point(sw / 2 + side, r.Height / 2 - 1 + lift);
        using (ctx.PushOpacity(Math.Clamp(ap, 0, 1)))
        {
            using (ctx.PushTransform(Matrix.CreateTranslation(-center.X, -center.Y) * Matrix.CreateScale(s, s) * Matrix.CreateTranslation(center.X, center.Y)))
            {
                var ir = new Rect(center.X - ip / 2, center.Y - ip / 2, ip, ip);
                if (Icon != null)
                {
                    using (ctx.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = BitmapInterpolationMode.HighQuality }))
                        ctx.DrawImage(Icon, ir);
                }
            }
            // Nama aplikasi aktif, muncul seiring pelat melebar.
            double extra = r.Width - SlotW;
            if (extra > 4 && !BarView.Vertical)
            {
                var t = Label();
                double show = Math.Clamp((extra - 6) / Math.Max(1, t.Width), 0, 1);
                using (ctx.PushClip(new Rect(SlotW - 3, 0, Math.Max(0, extra), r.Height)))
                using (ctx.PushOpacity(show * show))
                    ctx.DrawText(t, new Point(SlotW - 3, (r.Height - t.Height) / 2 - 0.5));
            }
            double y = r.Height - 5.5;
            // Berdenyut selama aplikasi sedang dibuka.
            if (_launchUntil > DateTime.UtcNow)
            {
                double pulse = 0.3 + 0.7 * (0.5 + 0.5 * Math.Sin(DateTime.UtcNow.TimeOfDay.TotalSeconds * 7));
                ctx.DrawEllipse(new SolidColorBrush(Tone.Bone, pulse), null, new Point(sw / 2, y), 1.8, 1.8);
            }
            double al = Math.Clamp(_indA.Value, 0, 1);
            if (_attention)
            {
                // Kapsul kuning lebar di bawah ikon. Berdenyut sebentar, lalu tetap menyala sampai dibuka.
                double age = (DateTime.UtcNow - _attSince).TotalSeconds;
                double pulse = age < 6 ? 0.55 + 0.45 * (0.5 + 0.5 * Math.Cos(age * Math.PI * 2 / 1.1)) : 1;
                var brush = new SolidColorBrush(AttentionColor, pulse);
                ctx.DrawRectangle(brush, null, new RoundedRect(new Rect(sw / 2 - 9, r.Height - 7, 18, 3), 1.5));
            }
            else if (Playing)
            {
                // Tiga batang equalizer kecil, tingginya naik turun dengan irama berbeda.
                double t = DateTime.UtcNow.TimeOfDay.TotalSeconds;
                var eq = new SolidColorBrush(Tone.WithAlpha(Tone.Bone, 0.85));
                double baseY = r.Height - 3.5;
                for (int i = 0; i < 3; i++)
                {
                    double ph = t * (5.1 + i * 1.7) + i * 1.9;
                    double h = 2 + 4.5 * (0.5 + 0.5 * Math.Sin(ph)) * (0.6 + 0.4 * Math.Abs(Math.Sin(ph * 0.37)));
                    double x = sw / 2 - 4 + i * 3.2;
                    ctx.DrawRectangle(eq, null, new RoundedRect(new Rect(x - 0.8, baseY - h, 1.6, h), 0.8));
                }
            }
            else if (!_active && _windows > 0 && al > 0.01)
            {
                var b = new SolidColorBrush(Tone.WithAlpha(Tone.Bone, 0.6), al);
                if (_windows > 1)
                {
                    ctx.DrawEllipse(b, null, new Point(sw / 2 - 3, y), 1.6, 1.6);
                    ctx.DrawEllipse(b, null, new Point(sw / 2 + 3, y), 1.6, 1.6);
                }
                else ctx.DrawEllipse(b, null, new Point(sw / 2, y), 1.6, 1.6);
            }
        }
    }
}

/// <summary>
/// Tombol Start: lambang Byte, yaitu layar putih tulang dengan pulau hitam di tengahnya.
/// Saat Start terbuka, pulaunya melebar seperti pulau di Byte yang sedang menampilkan sesuatu.
/// </summary>
public sealed class StartButton : BarButton
{
    public double IconPx { get; set; } = 26;
    private readonly Spring _open = new(0) { Epsilon = 0.002 };
    public bool Open { get; private set; }

    public StartButton()
    {
        Tip = "Start  (" + Services.Hotkey.Current + ")";
        Settings.Changed += () => Tip = "Start  (" + Services.Hotkey.Current + ")";
        Corner = 12;
    }

    public void SetOpen(bool open)
    {
        Open = open;
        _open.Set(open ? 1 : 0, T(0.42), 0.62);
        Kick();
    }

    protected override bool Step(double dt) => base.Step(dt) | _open.Step(dt);

    protected override void DrawBackground(DrawingContext ctx, Rect r) { }

    protected override void RenderContent(DrawingContext ctx, Rect r)
    {
        double hov = Math.Clamp(HoverS.Value, 0, 1.2), op = Math.Clamp(_open.Value, -0.2, 1.3);
        double d = Math.Round(IconPx * 0.8) * (1 - 0.06 * Math.Max(0, PressS.Value));
        var c = new Point(r.Width / 2 + 2, r.Height / 2);
        // Layar: kotak bersudut lembut, bukan bulatan, supaya terbaca sebagai perangkat.
        var screen = new Rect(c.X - d / 2, c.Y - d / 2, d, d);
        var fill = Tone.Mix(Tone.Bone, Colors.White, 0.5 * hov);
        ctx.DrawRectangle(new SolidColorBrush(fill), null, new RoundedRect(screen, d * 0.3));
        // Pulau hitam.
        double iw = d * (0.5 + 0.28 * op), ih = d * (0.22 + 0.06 * op);
        var island = new Rect(c.X - iw / 2, screen.Y + d * 0.2, iw, ih);
        ctx.DrawRectangle(new SolidColorBrush(Tone.Ink), null, new RoundedRect(island, ih / 2));
        // Lampu kamera di ujung kanan pulau, warna aksen hanya saat Start terbuka.
        double dot = ih * 0.38;
        var lamp = Tone.Mix(Color.Parse("#3A3A3C"), Tone.Accent, Math.Clamp(op, 0, 1));
        ctx.DrawEllipse(new SolidColorBrush(lamp), null, new Point(island.Right - ih / 2, island.Center.Y), dot / 2, dot / 2);
    }
}

/// <summary>Satu pil berisi status jaringan, volume dan baterai. Roda mouse mengubah volume.</summary>
public sealed class StatusPill : BarButton
{
    private SysStatus _s;
    private readonly Spring _vol = new(0.5) { Epsilon = 0.001 };
    private static readonly Typeface Face = new("Inter", FontStyle.Normal, FontWeight.Medium);

    public StatusPill() { Tip = L.T("Pusat cepat", "Quick settings"); }

    public void SetStatus(SysStatus s)
    {
        _s = s;
        _vol.Set(s.Muted ? 0 : s.Volume, T(0.2), 1);
        Kick();
        InvalidateMeasure();
    }

    protected override bool Step(double dt) => base.Step(dt) | _vol.Step(dt);

    private FormattedText? Pct() => _s.HasBattery
        ? new FormattedText(_s.Battery + "%", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, 11.5, new SolidColorBrush(Tone.Bone))
        : null;

    protected override Size MeasureOverride(Size availableSize)
    {
        if (BarView.Vertical)
        {
            // Bar tegak: ikon disusun ke bawah, persen baterai di bawah ikonnya.
            double h = 10 + 18 + 8 + 18 + 10;
            if (_s.HasBattery) h += 6 + 20 + 14;
            return new Size(h, availableSize.Height);
        }
        double w = 12 + 18 + 8 + 18 + 12;
        if (_s.HasBattery) w += 8 + 22 + 4 + (Pct()?.Width ?? 24);
        return new Size(w, availableSize.Height);
    }

    private void RenderVertical(DrawingContext ctx, Rect r)
    {
        var c = Tone.Bone;
        double x = (r.Width - 18) / 2, y = 10;
        var net = _s.Net switch { NetKind.Ethernet => "ethernet", NetKind.Wifi => "wifi", _ => "globe" };
        Glyphs.Draw(ctx, net, new Rect(x, y, 18, 18), _s.Net == NetKind.None || !_s.Internet ? Tone.WithAlpha(c, 0.45) : c);
        y += 18 + 8;
        Glyphs.Volume(ctx, new Rect(x, y, 18, 18), c, _vol.Value, _s.Muted);
        y += 18;
        if (!_s.HasBattery) return;
        y += 6;
        Glyphs.Battery(ctx, new Rect((r.Width - 20) / 2, y, 20, 20), c, _s.Battery, _s.Charging);
        var t = new FormattedText(_s.Battery + "%", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, 10, new SolidColorBrush(Tone.Bone));
        ctx.DrawText(t, new Point((r.Width - t.Width) / 2, y + 19));
    }

    protected override void RenderContent(DrawingContext ctx, Rect r)
    {
        if (BarView.Vertical) { RenderVertical(ctx, r); return; }
        var c = Tone.Bone;
        double y = (r.Height - 18) / 2 - 1;
        double x = 12;
        var net = _s.Net switch { NetKind.Ethernet => "ethernet", NetKind.Wifi => "wifi", _ => "globe" };
        var netColor = _s.Net == NetKind.None || !_s.Internet ? Tone.WithAlpha(c, 0.45) : c;
        Glyphs.Draw(ctx, net, new Rect(x, y, 18, 18), netColor);
        if (_s.Net == NetKind.None)
            ctx.DrawLine(new Pen(new SolidColorBrush(c), 1.6, lineCap: PenLineCap.Round), new Point(x + 2, y + 2), new Point(x + 16, y + 16));
        x += 18 + 8;
        Glyphs.Volume(ctx, new Rect(x, y, 18, 18), c, _vol.Value, _s.Muted);
        x += 18;
        if (_s.HasBattery)
        {
            x += 8;
            Glyphs.Battery(ctx, new Rect(x, y - 2, 22, 22), c, _s.Battery, _s.Charging);
            x += 22 + 4;
            var t = Pct();
            if (t != null) ctx.DrawText(t, new Point(x, (r.Height - t.Height) / 2 - 1));
        }
    }
}

/// <summary>Jam dan tanggal. Klik untuk membuka kalender.</summary>
public sealed class ClockButton : BarButton
{
    private readonly DispatcherTimer _timer;
    private static CultureInfo Id => L.Culture;
    private static readonly Typeface Bold = new("Inter", FontStyle.Normal, FontWeight.SemiBold);
    private static readonly Typeface Reg = new("Inter", FontStyle.Normal, FontWeight.Normal);
    public static Func<DateTime> Now { get; set; } = () => DateTime.Now;

    public static CultureInfo Culture => L.Culture;

    public ClockButton()
    {
        _timer = new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Background, (_, _) => { InvalidateVisual(); InvalidateMeasure(); if (Now().Second == 0) UpdateTip(); });
        AttachedToVisualTree += (_, _) => { _timer.Start(); UpdateTip(); Services.Reminders.Changed += UpdateTip; Services.WorldClockPins.Changed += UpdateTip; Services.Notes.Changed += UpdateTip; };
        DetachedFromVisualTree += (_, _) => { Services.Reminders.Changed -= UpdateTip; Services.WorldClockPins.Changed -= UpdateTip; Services.Notes.Changed -= UpdateTip; };
        DetachedFromVisualTree += (_, _) => _timer.Stop();
    }

    /// <summary>Teks saat kursor diam di atas jam: tanggal lengkap, jam kota yang disematkan, dan pengingat berikutnya.</summary>
    private void UpdateTip()
    {
        var now = Now();
        var lines = new List<string> { Services.DatePhrase.Long(now.Date) };
        var hol = Settings.Current.ShowHolidays ? Services.Holidays.On(now.Date) : null;
        if (hol != null) lines.Add(hol);
        if (Settings.Current.ShowHijri && Services.Commands.Hijri(now.Date) is { } hj) lines.Add(hj);
        if (Settings.Current.ShowJavanese) lines.Add(Services.Commands.Weton(now.Date) + ", " + Services.Commands.MoonPhase(now));
        foreach (var c in Settings.Current.WorldClocks)
            if (Services.WorldClock.At(c, DateTime.UtcNow, out var t, out var day, out _))
                lines.Add($"{c} {t}" + (day.Length > 0 && !string.Equals(day, now.ToString("dddd", L.Culture), StringComparison.OrdinalIgnoreCase) ? $", {day}" : ""));
        var next = Services.Reminders.All.FirstOrDefault();
        if (next != null)
            lines.Add(L.T("Pengingat ", "Reminder ") + Services.Reminders.WhenText(next.When.ToLocalTime(), now) + (next.Text.Length > 0 ? ": " + next.Text : ""));
        int notes = Settings.Current.Notes.Count;
        if (notes > 0) lines.Add(L.T($"{notes} catatan menunggu", $"{notes} note{(notes > 1 ? "s" : "")} waiting"));
        Tip = string.Join("\n", lines);
        // Titik kecil di pojok jam saat ada pengingat dalam satu jam ke depan.
        bool soon = next != null && next.When.ToLocalTime() - now < TimeSpan.FromHours(1);
        if (soon != _soon) { _soon = soon; InvalidateVisual(); }
    }

    private bool _soon;

    private (FormattedText time, FormattedText? date) Texts()
    {
        var now = Now();
        // Selama fokus, jam berganti jadi sisa waktu, dan baris bawahnya menunjukkan jam sebenarnya.
        if (Services.FocusTimer.Running)
        {
            var ft = new FormattedText(Services.FocusTimer.LeftText, Id, FlowDirection.LeftToRight, Bold, 13, new SolidColorBrush(Tone.Accent));
            var fd = new FormattedText(L.T("Fokus  ", "Focus  ") + now.ToString("HH:mm", Id), Id, FlowDirection.LeftToRight, Reg, 11, new SolidColorBrush(Tone.Ash));
            return (ft, fd);
        }
        var time = Settings.Current.Clock12
            ? now.ToString(Settings.Current.ShowSeconds ? "h:mm:ss tt" : "h:mm tt", CultureInfo.InvariantCulture)
            : now.ToString(Settings.Current.ShowSeconds ? "HH:mm:ss" : "HH:mm", Id);
        var t = new FormattedText(time, Id, FlowDirection.LeftToRight, Bold, 13, new SolidColorBrush(Tone.Bone));
        FormattedText? d = null;
        if (Settings.Current.ShowDate)
            d = new FormattedText(now.ToString(Settings.Current.DateFormat switch { "Angka" => "dd/MM/yyyy", "Lengkap" => "d MMM yyyy", _ => "ddd d MMM" }, Id), Id, FlowDirection.LeftToRight, Reg, 11, new SolidColorBrush(Tone.Ash));
        return (t, d);
    }

    /// <summary>Bar tegak: jam dan tanggal pendek yang muat di tebal bar.</summary>
    private (FormattedText t, FormattedText d) VerticalTexts()
    {
        var now = DateTime.Now;
        string time = Services.FocusTimer.Running ? Services.FocusTimer.LeftText
            : Settings.Current.Clock12 ? now.ToString("h:mm", CultureInfo.InvariantCulture) : now.ToString("HH.mm", Id);
        var t = new FormattedText(time, Id, FlowDirection.LeftToRight, Bold, 12, new SolidColorBrush(Services.FocusTimer.Running ? Tone.Accent : Tone.Bone));
        var d = new FormattedText(now.ToString("d MMM", Id), Id, FlowDirection.LeftToRight, Reg, 9.5, new SolidColorBrush(Tone.Ash));
        return (t, d);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (BarView.Vertical)
        {
            var (vt, vd) = VerticalTexts();
            return new Size(Math.Ceiling(vt.Height + vd.Height) + 12, availableSize.Height);
        }
        var (t, d) = Texts();
        return new Size(Math.Ceiling(Math.Max(t.Width, d?.Width ?? 0)) + 22, availableSize.Height);
    }

    protected override void RenderContent(DrawingContext ctx, Rect r)
    {
        if (BarView.Vertical)
        {
            var (vt, vd) = VerticalTexts();
            if (_soon) ctx.DrawEllipse(new SolidColorBrush(Tone.Accent), null, new Point(r.Width - 6, 6), 2.5, 2.5);
            double top = (r.Height - vt.Height - vd.Height + 2) / 2;
            ctx.DrawText(vt, new Point((r.Width - vt.Width) / 2, top));
            ctx.DrawText(vd, new Point((r.Width - vd.Width) / 2, top + vt.Height - 2));
            return;
        }
        var (t, d) = Texts();
        if (_soon) ctx.DrawEllipse(new SolidColorBrush(Tone.Accent), null, new Point(r.Width - 6, 9), 2.5, 2.5);
        if (d == null)
        {
            ctx.DrawText(t, new Point((r.Width - t.Width) / 2, (r.Height - t.Height) / 2 - 1));
            return;
        }
        double h = t.Height + d.Height - 2;
        double y = (r.Height - h) / 2 - 1;
        ctx.DrawText(t, new Point((r.Width - t.Width) / 2, y));
        ctx.DrawText(d, new Point((r.Width - d.Width) / 2, y + t.Height - 2));
    }
}

/// <summary>Garis tipis di ujung kanan (gaya Penuh): klik untuk menampilkan desktop.</summary>
public sealed class DesktopSliver : BarButton
{
    public DesktopSliver() { Tip = L.T("Tampilkan desktop", "Show desktop"); Corner = 0; }

    protected override void RenderContent(DrawingContext ctx, Rect r)
    {
        ctx.DrawRectangle(new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)), null, new Rect(0, r.Height * 0.25, 1, r.Height * 0.5));
    }
}

/// <summary>Cuaca saat ini: ikon dan suhu. Klik untuk membuka kalender dan perkiraan beberapa hari.</summary>
public sealed class WeatherButton : BarButton
{
    private static readonly Typeface Face = new("Inter", FontStyle.Normal, FontWeight.Medium);

    public WeatherButton()
    {
        Tip = L.T("Cuaca", "Weather");
        AttachedToVisualTree += (_, _) => { Services.Weather.Changed += OnWeather; Update(); };
        DetachedFromVisualTree += (_, _) => Services.Weather.Changed -= OnWeather;
        Update();
    }

    public bool HasData => Services.Weather.Current != null;

    private void OnWeather() => Dispatcher.UIThread.Post(Update);

    private void Update()
    {
        var w = Services.Weather.Current;
        if (w != null) Tip = Services.Weather.Summary(w);
        InvalidateMeasure();
        InvalidateVisual();
        Changed?.Invoke();
    }

    /// <summary>Data cuaca muncul atau hilang, jadi bar perlu menata ulang.</summary>
    public event Action? Changed;

    private FormattedText? Text()
    {
        var w = Services.Weather.Current;
        return w == null ? null : new FormattedText(Services.Weather.Deg(w.Temp), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, 12.5, new SolidColorBrush(Tone.Bone));
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var t = Text();
        if (BarView.Vertical) return new Size(t == null ? 0 : 6 + 20 + 1 + Math.Ceiling(t.Height) + 6, availableSize.Height);
        return new Size(t == null ? 0 : 8 + 20 + 5 + Math.Ceiling(t.Width) + 4, availableSize.Height);
    }

    protected override void RenderContent(DrawingContext ctx, Rect r)
    {
        var w = Services.Weather.Current;
        var t = Text();
        if (w == null || t == null) return;
        if (BarView.Vertical)
        {
            WeatherIcon.Draw(ctx, new Rect((r.Width - 20) / 2, 6, 20, 20), Services.Weather.KindOf(w.Code), w.IsDay);
            ctx.DrawText(t, new Point((r.Width - t.Width) / 2, 27));
            return;
        }
        double y = (r.Height - 20) / 2 - 1;
        WeatherIcon.Draw(ctx, new Rect(8, y, 20, 20), Services.Weather.KindOf(w.Code), w.IsDay);
        ctx.DrawText(t, new Point(8 + 20 + 5, (r.Height - t.Height) / 2 - 1));
    }
}
