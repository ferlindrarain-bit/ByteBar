using System;
using System.Globalization;

namespace ByteBar.Services;

/// <summary>Kalkulator kecil untuk kotak cari: + - * / ^ % dan kurung. Koma juga dianggap titik desimal.</summary>
public static class Calc
{
    public static bool TryEval(string input, out double result)
    {
        result = 0;
        var s = input.Replace(" ", "").Replace('x', '*').Replace('×', '*').Replace('÷', '/').Replace(':', '/');
        // Batasi panjang dan kedalaman kurung: tulisan yang sangat panjang tidak boleh membuat Byte Bar berhenti.
        if (s.Length < 2 || s.Length > 120) return false;
        int depth = 0, maxDepth = 0;
        foreach (var c in s) { if (c == '(') maxDepth = Math.Max(maxDepth, ++depth); else if (c == ')') depth--; }
        if (maxDepth > 20) return false;
        bool hasDigit = false, hasOp = false;
        foreach (var c in s)
        {
            if (c is >= '0' and <= '9') hasDigit = true;
            else if ("+-*/^%()".IndexOf(c) >= 0) hasOp = true;
            else if (c != '.' && c != ',') return false;
        }
        if (!hasDigit || !hasOp) return false;
        // "1.000,5" (gaya Indonesia) dan "1,5" diubah jadi angka biasa.
        if (s.Contains(',') && s.Contains('.')) s = s.Replace(".", "").Replace(',', '.');
        else s = s.Replace(',', '.');
        try
        {
            int i = 0;
            var v = Expr(s, ref i);
            if (i != s.Length || double.IsNaN(v) || double.IsInfinity(v)) return false;
            result = v;
            return true;
        }
        catch { return false; }
    }

    public static string Format(double v)
    {
        var c = L.English ? CultureInfo.InvariantCulture : Id;
        if (Math.Abs(v - Math.Round(v)) < 1e-9 && Math.Abs(v) < 1e15) return Math.Round(v).ToString("#,0", c);
        return v.ToString("#,0.##########", c);
    }

    private static readonly CultureInfo Id = MakeId();
    private static CultureInfo MakeId()
    {
        try { return new CultureInfo("id-ID"); }
        catch
        {
            var c = (CultureInfo)CultureInfo.InvariantCulture.Clone();
            c.NumberFormat.NumberGroupSeparator = ".";
            c.NumberFormat.NumberDecimalSeparator = ",";
            return c;
        }
    }

    private static double Expr(string s, ref int i)
    {
        var v = Term(s, ref i);
        while (i < s.Length && (s[i] == '+' || s[i] == '-'))
        {
            char op = s[i++];
            var r = Term(s, ref i);
            v = op == '+' ? v + r : v - r;
        }
        return v;
    }

    private static double Term(string s, ref int i)
    {
        var v = Power(s, ref i);
        while (i < s.Length && (s[i] == '*' || s[i] == '/' || s[i] == '%'))
        {
            char op = s[i++];
            // "50%" di akhir angka = persen.
            if (op == '%' && (i >= s.Length || "+-*/)".IndexOf(s[i]) >= 0)) { v /= 100; continue; }
            var r = Power(s, ref i);
            v = op switch { '*' => v * r, '/' => v / r, _ => v % r };
        }
        return v;
    }

    private static double Power(string s, ref int i)
    {
        var b = Unary(s, ref i);
        if (i < s.Length && s[i] == '^') { i++; return Math.Pow(b, Power(s, ref i)); }
        return b;
    }

    private static double Unary(string s, ref int i)
    {
        if (i < s.Length && s[i] == '-') { i++; return -Unary(s, ref i); }
        if (i < s.Length && s[i] == '+') { i++; return Unary(s, ref i); }
        if (i < s.Length && s[i] == '(')
        {
            i++;
            var v = Expr(s, ref i);
            if (i >= s.Length || s[i] != ')') throw new FormatException();
            i++;
            return v;
        }
        int st = i;
        while (i < s.Length && (s[i] is >= '0' and <= '9' || s[i] == '.')) i++;
        if (st == i) throw new FormatException();
        return double.Parse(s.AsSpan(st, i - st), NumberStyles.Float, CultureInfo.InvariantCulture);
    }
}
