using System;
using System.Collections.Generic;
using System.Globalization;

namespace Hacs.Menu
{
    /// <summary>
    /// An SVG path's d attribute as absolute, normalised commands. In: M L H V C S Q T A Z, absolute or relative, with implicit
    /// repeats (extra pairs after M are L), compact numbers ("1.5.5", "-.5", "1e-2") and compact arc flags ("a2 2 0 011 1").
    /// Out: M L C Q A Z only: H and V become L, S becomes C and T becomes Q with the reflected control point.
    /// </summary>
    public static class SvgPath
    {
        public static IReadOnlyList<PathCommand> Parse(string d)
        {
            var result = new List<PathCommand>();
            if (string.IsNullOrWhiteSpace(d)) return result;

            var scan = new Scanner(d);
            float cx = 0, cy = 0, startX = 0, startY = 0;
            float ctrlX = 0, ctrlY = 0;
            char ctrlKind = ' '; // 'C' after a cubic, 'Q' after a quadratic: the control point a smooth command reflects
            char cmd = ' ';
            bool first = true;

            while (true)
            {
                scan.SkipSeparators();
                if (scan.End) break;

                if (scan.AtCommand)
                {
                    cmd = scan.Next();
                    if (first && cmd != 'M' && cmd != 'm') throw new FormatException("SvgPath: a path starts with M, not '" + cmd + "'");
                    if (cmd == 'Z' || cmd == 'z')
                    {
                        result.Add(new PathCommand('Z', Array.Empty<float>()));
                        cx = startX;
                        cy = startY;
                        ctrlKind = ' ';
                        first = false;
                        continue;
                    }
                }
                else if (cmd == ' ' || cmd == 'Z' || cmd == 'z')
                {
                    throw new FormatException("SvgPath: numbers with no command at " + scan.Position);
                }
                first = false;

                bool rel = char.IsLower(cmd);
                float ox = rel ? cx : 0, oy = rel ? cy : 0;
                switch (char.ToUpperInvariant(cmd))
                {
                    case 'M':
                    {
                        float x = ox + scan.Number(), y = oy + scan.Number();
                        result.Add(new PathCommand('M', new[] { x, y }));
                        cx = startX = x;
                        cy = startY = y;
                        ctrlKind = ' ';
                        cmd = rel ? 'l' : 'L'; // the pairs that follow are lines
                        break;
                    }
                    case 'L':
                    {
                        float x = ox + scan.Number(), y = oy + scan.Number();
                        result.Add(new PathCommand('L', new[] { x, y }));
                        cx = x;
                        cy = y;
                        ctrlKind = ' ';
                        break;
                    }
                    case 'H':
                    {
                        float x = ox + scan.Number();
                        result.Add(new PathCommand('L', new[] { x, cy }));
                        cx = x;
                        ctrlKind = ' ';
                        break;
                    }
                    case 'V':
                    {
                        float y = oy + scan.Number();
                        result.Add(new PathCommand('L', new[] { cx, y }));
                        cy = y;
                        ctrlKind = ' ';
                        break;
                    }
                    case 'C':
                    {
                        float x1 = ox + scan.Number(), y1 = oy + scan.Number();
                        float x2 = ox + scan.Number(), y2 = oy + scan.Number();
                        float x = ox + scan.Number(), y = oy + scan.Number();
                        result.Add(new PathCommand('C', new[] { x1, y1, x2, y2, x, y }));
                        ctrlX = x2; ctrlY = y2; ctrlKind = 'C';
                        cx = x; cy = y;
                        break;
                    }
                    case 'S':
                    {
                        float x1 = ctrlKind == 'C' ? 2 * cx - ctrlX : cx;
                        float y1 = ctrlKind == 'C' ? 2 * cy - ctrlY : cy;
                        float x2 = ox + scan.Number(), y2 = oy + scan.Number();
                        float x = ox + scan.Number(), y = oy + scan.Number();
                        result.Add(new PathCommand('C', new[] { x1, y1, x2, y2, x, y }));
                        ctrlX = x2; ctrlY = y2; ctrlKind = 'C';
                        cx = x; cy = y;
                        break;
                    }
                    case 'Q':
                    {
                        float x1 = ox + scan.Number(), y1 = oy + scan.Number();
                        float x = ox + scan.Number(), y = oy + scan.Number();
                        result.Add(new PathCommand('Q', new[] { x1, y1, x, y }));
                        ctrlX = x1; ctrlY = y1; ctrlKind = 'Q';
                        cx = x; cy = y;
                        break;
                    }
                    case 'T':
                    {
                        float x1 = ctrlKind == 'Q' ? 2 * cx - ctrlX : cx;
                        float y1 = ctrlKind == 'Q' ? 2 * cy - ctrlY : cy;
                        float x = ox + scan.Number(), y = oy + scan.Number();
                        result.Add(new PathCommand('Q', new[] { x1, y1, x, y }));
                        ctrlX = x1; ctrlY = y1; ctrlKind = 'Q';
                        cx = x; cy = y;
                        break;
                    }
                    case 'A':
                    {
                        float rx = scan.Number(), ry = scan.Number(), rotation = scan.Number();
                        float large = scan.Flag(), sweep = scan.Flag();
                        float x = ox + scan.Number(), y = oy + scan.Number();
                        result.Add(new PathCommand('A', new[] { rx, ry, rotation, large, sweep, x, y }));
                        cx = x; cy = y;
                        ctrlKind = ' ';
                        break;
                    }
                    default:
                        throw new FormatException("SvgPath: unknown command '" + cmd + "'");
                }
            }
            return result;
        }

        private sealed class Scanner
        {
            private readonly string _s;
            private int _i;

            public Scanner(string s) { _s = s; }

            public bool End => _i >= _s.Length;
            public int Position => _i;
            public bool AtCommand => char.IsLetter(_s[_i]);
            public char Next() => _s[_i++];

            public void SkipSeparators()
            {
                while (_i < _s.Length && (char.IsWhiteSpace(_s[_i]) || _s[_i] == ',')) _i++;
            }

            public float Flag()
            {
                SkipSeparators();
                if (_i < _s.Length && (_s[_i] == '0' || _s[_i] == '1')) return _s[_i++] - '0';
                throw new FormatException("SvgPath: expected an arc flag 0 or 1 at " + _i);
            }

            public float Number()
            {
                SkipSeparators();
                int start = _i;
                if (_i < _s.Length && (_s[_i] == '+' || _s[_i] == '-')) _i++;
                int digits = 0;
                while (_i < _s.Length && char.IsDigit(_s[_i])) { _i++; digits++; }
                if (_i < _s.Length && _s[_i] == '.')
                {
                    _i++;
                    while (_i < _s.Length && char.IsDigit(_s[_i])) { _i++; digits++; }
                }
                if (digits == 0) throw new FormatException("SvgPath: expected a number at " + start);
                if (_i < _s.Length && (_s[_i] == 'e' || _s[_i] == 'E'))
                {
                    int mark = _i++;
                    if (_i < _s.Length && (_s[_i] == '+' || _s[_i] == '-')) _i++;
                    int expDigits = 0;
                    while (_i < _s.Length && char.IsDigit(_s[_i])) { _i++; expDigits++; }
                    if (expDigits == 0) _i = mark; // not an exponent
                }
                return float.Parse(_s.Substring(start, _i - start), NumberStyles.Float, CultureInfo.InvariantCulture);
            }
        }
    }
}
