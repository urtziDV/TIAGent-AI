using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Text;
using System.Windows.Forms;

namespace TIAgentAI
{
    /// <summary>Renderiza Markdown básico en un RichTextBox, sin dependencias externas.</summary>
    internal sealed class MarkdownRenderer : IDisposable
    {
        private readonly Font _baseFont;
        private readonly Font _monoFont;
        private readonly Color _textColor;
        private readonly Color _mutedColor;
        private readonly Color _accentColor;
        private readonly Color _codeColor;
        private readonly float _baseSize;
        private readonly Dictionary<string, Font> _fonts = new Dictionary<string, Font>();
        private RichTextBox _box;

        public MarkdownRenderer(Font baseFont, Font monoFont, Color textColor, Color mutedColor, Color accentColor)
        {
            _baseFont = baseFont;
            _monoFont = monoFont;
            _textColor = textColor;
            _mutedColor = mutedColor;
            _accentColor = accentColor;
            _codeColor = Color.FromArgb(51, 65, 85);
            _baseSize = baseFont.Size;
        }

        public void Render(RichTextBox box, string markdown)
        {
            if (box == null) return;
            _box = box;
            string text = (markdown ?? "").Replace("\r\n", "\n").Replace('\r', '\n');
            string[] lines = text.Split('\n');
            bool inCode = false;
            int i = 0;
            while (i < lines.Length)
            {
                string line = lines[i];
                string trimmed = line.Trim();
                if (trimmed.StartsWith("```"))
                {
                    inCode = !inCode;
                    i++;
                    continue;
                }
                if (inCode)
                {
                    AppendStyled("  " + line, GetFont(true, Math.Max(8f, _baseSize - 0.5f), false, false, false), _codeColor);
                    AppendNewline();
                    i++;
                    continue;
                }
                if (line.Length == 0)
                {
                    AppendNewline();
                    i++;
                    continue;
                }

                int level;
                string heading;
                if (TryHeading(line, out level, out heading))
                {
                    float size = HeadingSize(level);
                    Color color = level <= 2 ? _accentColor : _textColor;
                    RenderInline(heading, size, true, false, false, color);
                    AppendNewline();
                    i++;
                    continue;
                }

                if (i + 1 < lines.Length && IsTableHeader(lines[i], lines[i + 1]))
                {
                    i = RenderTable(lines, i);
                    continue;
                }

                if (IsHorizontalRule(trimmed))
                {
                    AppendStyled("────────────────────────────────", GetFont(true, Math.Max(8f, _baseSize - 1f), false, false, false), _mutedColor);
                    AppendNewline();
                    i++;
                    continue;
                }

                string quote;
                if (TryBlockQuote(line, out quote))
                {
                    AppendStyled("│ ", GetFont(false, _baseSize, false, false, false), _mutedColor);
                    RenderInline(quote, _baseSize, false, true, false, _mutedColor);
                    AppendNewline();
                    i++;
                    continue;
                }

                int indent;
                string content;
                int number;
                if (TryNumbered(line, out indent, out number, out content))
                {
                    AppendStyled(number.ToString(CultureInfo.InvariantCulture) + ". ", GetFont(false, _baseSize, false, false, false), _accentColor);
                    RenderInline(content, _baseSize, false, false, false, _textColor);
                    AppendNewline();
                    i++;
                    continue;
                }

                if (TryBullet(line, out indent, out content))
                {
                    string marker = "• ";
                    if (content.StartsWith("[ ] "))
                    {
                        marker = "☐ ";
                        content = content.Substring(4);
                    }
                    else if (content.StartsWith("[x] ") || content.StartsWith("[X] "))
                    {
                        marker = "☑ ";
                        content = content.Substring(4);
                    }
                    AppendStyled(marker, GetFont(false, _baseSize, false, false, false), _accentColor);
                    RenderInline(content, _baseSize, false, false, false, _textColor);
                    AppendNewline();
                    i++;
                    continue;
                }

                RenderInline(line, _baseSize, false, false, false, _textColor);
                AppendNewline();
                i++;
            }
            _box.Select(_box.TextLength, 0);
        }

        private void AppendNewline()
        {
            AppendStyled("\n", GetFont(false, _baseSize, false, false, false), _textColor);
        }

        private void AppendStyled(string text, Font font, Color color)
        {
            if (string.IsNullOrEmpty(text)) return;
            _box.SelectionStart = _box.TextLength;
            _box.SelectionLength = 0;
            _box.SelectionFont = font;
            _box.SelectionColor = color;
            _box.AppendText(text);
        }

        private bool TryHeading(string line, out int level, out string text)
        {
            level = 0;
            text = "";
            int spaces = 0;
            while (spaces < line.Length && spaces < 3 && line[spaces] == ' ') spaces++;
            int hashes = 0;
            while (spaces + hashes < line.Length && hashes < 6 && line[spaces + hashes] == '#') hashes++;
            if (hashes == 0 || spaces + hashes >= line.Length || line[spaces + hashes] != ' ') return false;
            string value = line.Substring(spaces + hashes + 1).Trim();
            int end = value.Length;
            while (end > 0 && value[end - 1] == '#') end--;
            if (end != value.Length && (end == 0 || value[end - 1] == ' ')) value = value.Substring(0, end).TrimEnd();
            level = hashes;
            text = value;
            return true;
        }

        private static float HeadingSize(int level)
        {
            switch (level)
            {
                case 1: return 18f;
                case 2: return 15f;
                case 3: return 13f;
                case 4: return 11.5f;
                case 5: return 10.5f;
                default: return 10f;
            }
        }

        private static bool IsHorizontalRule(string trimmed)
        {
            if (trimmed.Length < 3) return false;
            char c = trimmed[0];
            if (c != '-' && c != '*' && c != '_') return false;
            int count = 0;
            for (int i = 0; i < trimmed.Length; i++)
            {
                if (trimmed[i] == ' ') continue;
                if (trimmed[i] != c) return false;
                count++;
            }
            return count >= 3;
        }

        private static bool TryBlockQuote(string line, out string content)
        {
            content = "";
            int i = 0;
            while (i < line.Length && line[i] == ' ') i++;
            if (i >= line.Length || line[i] != '>') return false;
            i++;
            if (i < line.Length && line[i] == ' ') i++;
            content = line.Substring(i);
            return true;
        }

        private static bool TryBullet(string line, out int indent, out string content)
        {
            indent = 0;
            content = "";
            while (indent < line.Length && line[indent] == ' ') indent++;
            if (indent + 1 >= line.Length) return false;
            char marker = line[indent];
            if (marker != '-' && marker != '*' && marker != '+') return false;
            if (line[indent + 1] != ' ') return false;
            content = line.Substring(indent + 2);
            return true;
        }

        private static bool TryNumbered(string line, out int indent, out int number, out string content)
        {
            indent = 0;
            number = 0;
            content = "";
            while (indent < line.Length && line[indent] == ' ') indent++;
            int i = indent;
            while (i < line.Length && line[i] >= '0' && line[i] <= '9') i++;
            if (i == indent || i >= line.Length) return false;
            if (line[i] != '.' && line[i] != ')') return false;
            if (i + 1 >= line.Length || line[i + 1] != ' ') return false;
            if (!int.TryParse(line.Substring(indent, i - indent), NumberStyles.Integer, CultureInfo.InvariantCulture, out number)) return false;
            content = line.Substring(i + 2);
            return true;
        }

        private static bool IsTableHeader(string header, string separator)
        {
            if (header.IndexOf('|') < 0) return false;
            string s = separator.Trim();
            if (s.Length == 0 || s.IndexOf('-') < 0) return false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c != '|' && c != '-' && c != ':' && c != ' ') return false;
            }
            return true;
        }

        private static string[] SplitTableRow(string line)
        {
            string t = line.Trim();
            if (t.StartsWith("|")) t = t.Substring(1);
            if (t.EndsWith("|")) t = t.Substring(0, t.Length - 1);
            string[] parts = t.Split('|');
            for (int i = 0; i < parts.Length; i++) parts[i] = parts[i].Trim();
            return parts;
        }

        private int RenderTable(string[] lines, int index)
        {
            List<string[]> rows = new List<string[]>();
            rows.Add(SplitTableRow(lines[index]));
            index += 2;
            while (index < lines.Length)
            {
                string line = lines[index];
                if (line.Trim().Length == 0 || line.IndexOf('|') < 0) break;
                rows.Add(SplitTableRow(line));
                index++;
            }
            int columns = 1;
            foreach (string[] row in rows)
            {
                if (row.Length > columns) columns = row.Length;
            }

            int tableStart = _box.TextLength;
            for (int r = 0; r < rows.Count; r++)
            {
                string[] row = rows[r];
                for (int c = 0; c < columns; c++)
                {
                    string cell = c < row.Length ? row[c] : "";
                    RenderInline(cell, _baseSize, r == 0, false, false, r == 0 ? _accentColor : _textColor);
                    if (c < columns - 1) AppendStyled("\t", GetFont(false, _baseSize, false, false, false), _textColor);
                }
                AppendNewline();
            }

            int tableLength = _box.TextLength - tableStart;
            if (tableLength > 0)
            {
                try
                {
                    _box.Select(tableStart, tableLength);
                    _box.SelectionTabs = TableTabs(columns);
                    _box.Select(_box.TextLength, 0);
                }
                catch { }
            }
            AppendNewline();
            return index;
        }

        private int[] TableTabs(int columns)
        {
            int width = 860;
            try { if (_box.ClientSize.Width > 360) width = _box.ClientSize.Width - 40; } catch { }
            if (columns <= 1) return new int[0];
            if (columns == 2) return new[] { Math.Max(160, (int)(width * 0.42f)) };
            if (columns == 3) return new[] { 60, Math.Max(200, (int)(width * 0.62f)) };
            if (columns == 4) return new[] { 48, Math.Max(140, (int)(width * 0.26f)), Math.Max(300, (int)(width * 0.58f)) };
            int[] tabs = new int[columns - 1];
            for (int i = 1; i < columns; i++) tabs[i - 1] = (int)(width * (float)i / columns);
            return tabs;
        }

        private void RenderInline(string text, float size, bool bold, bool italic, bool strike, Color color)
        {
            RenderInlineRange(text, 0, text.Length, size, bold, italic, strike, color);
        }

        private void RenderInlineRange(string text, int start, int end, float size, bool bold, bool italic, bool strike, Color color)
        {
            if (start >= end) return;
            StringBuilder plain = new StringBuilder();
            int i = start;
            while (i < end)
            {
                char c = text[i];
                if (c == '\\' && i + 1 < end)
                {
                    plain.Append(text[i + 1]);
                    i += 2;
                    continue;
                }
                if (c == '*' && i + 1 < end && text[i + 1] == '*')
                {
                    int close = IndexOfMarker(text, "**", i + 2, end);
                    if (close >= 0)
                    {
                        FlushPlain(plain, size, bold, italic, strike, color);
                        RenderInlineRange(text, i + 2, close, size, true, italic, strike, color);
                        i = close + 2;
                        continue;
                    }
                    plain.Append("**");
                    i += 2;
                    continue;
                }
                if (c == '*')
                {
                    int close = text.IndexOf('*', i + 1, end - (i + 1));
                    if (close >= 0)
                    {
                        FlushPlain(plain, size, bold, italic, strike, color);
                        RenderInlineRange(text, i + 1, close, size, bold, true, strike, color);
                        i = close + 1;
                        continue;
                    }
                    plain.Append('*');
                    i++;
                    continue;
                }
                if (c == '`')
                {
                    int close = text.IndexOf('`', i + 1, end - (i + 1));
                    if (close >= 0)
                    {
                        FlushPlain(plain, size, bold, italic, strike, color);
                        if (close > i + 1)
                        {
                            string code = text.Substring(i + 1, close - i - 1);
                            AppendStyled(code, GetFont(true, Math.Max(7.5f, size - 0.5f), bold, italic, strike), _codeColor);
                        }
                        i = close + 1;
                        continue;
                    }
                    plain.Append('`');
                    i++;
                    continue;
                }
                if (c == '~' && i + 1 < end && text[i + 1] == '~')
                {
                    int close = IndexOfMarker(text, "~~", i + 2, end);
                    if (close >= 0)
                    {
                        FlushPlain(plain, size, bold, italic, strike, color);
                        RenderInlineRange(text, i + 2, close, size, bold, italic, true, color);
                        i = close + 2;
                        continue;
                    }
                    plain.Append("~~");
                    i += 2;
                    continue;
                }
                if (c == '[')
                {
                    int rb = text.IndexOf(']', i + 1, end - (i + 1));
                    if (rb > 0 && rb + 1 < end && text[rb + 1] == '(')
                    {
                        int rp = text.IndexOf(')', rb + 2, end - (rb + 2));
                        if (rp > 0)
                        {
                            FlushPlain(plain, size, bold, italic, strike, color);
                            string label = StripInlineMarkers(text.Substring(i + 1, rb - i - 1));
                            if (label.Length == 0) label = text.Substring(rb + 2, rp - rb - 2);
                            AppendStyled(label, GetFont(false, size, bold, italic, true), _accentColor);
                            i = rp + 1;
                            continue;
                        }
                    }
                    plain.Append('[');
                    i++;
                    continue;
                }
                plain.Append(c);
                i++;
            }
            FlushPlain(plain, size, bold, italic, strike, color);
        }

        private void FlushPlain(StringBuilder plain, float size, bool bold, bool italic, bool strike, Color color)
        {
            if (plain.Length == 0) return;
            AppendStyled(plain.ToString(), GetFont(false, size, bold, italic, strike), color);
            plain.Length = 0;
        }

        private static string StripInlineMarkers(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            return text.Replace("**", "").Replace("__", "").Replace("~~", "").Replace("`", "").Replace("*", "");
        }

        private static int IndexOfMarker(string text, string marker, int start, int end)
        {
            if (start >= end) return -1;
            int result = text.IndexOf(marker, start, end - start, StringComparison.Ordinal);
            return result;
        }

        private Font GetFont(bool mono, float size, bool bold, bool italic, bool strike)
        {
            string key = (mono ? "m" : "b") + "|" + size.ToString("0.##", CultureInfo.InvariantCulture) + "|" +
                         (bold ? "B" : "") + (italic ? "I" : "") + (strike ? "S" : "");
            Font font;
            if (_fonts.TryGetValue(key, out font)) return font;
            FontStyle style = FontStyle.Regular;
            if (bold) style |= FontStyle.Bold;
            if (italic) style |= FontStyle.Italic;
            if (strike) style |= FontStyle.Strikeout;
            FontFamily family = mono ? _monoFont.FontFamily : _baseFont.FontFamily;
            font = new Font(family, size, style);
            _fonts[key] = font;
            return font;
        }

        public void Dispose()
        {
            foreach (Font font in _fonts.Values)
            {
                try { font.Dispose(); } catch { }
            }
            _fonts.Clear();
        }
    }
}
