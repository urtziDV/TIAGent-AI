using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace TIAgentAI
{
    internal sealed class FluentMenuColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Color.White; } }
        public override Color MenuBorder { get { return FluentPalette.Border; } }
        public override Color MenuItemBorder { get { return Color.Transparent; } }
        public override Color MenuItemSelected { get { return FluentPalette.AccentSoft; } }
        public override Color MenuItemSelectedGradientBegin { get { return FluentPalette.AccentSoft; } }
        public override Color MenuItemSelectedGradientEnd { get { return FluentPalette.AccentSoft; } }
        public override Color MenuItemPressedGradientBegin { get { return FluentPalette.SurfaceMuted; } }
        public override Color MenuItemPressedGradientEnd { get { return FluentPalette.SurfaceMuted; } }
        public override Color ImageMarginGradientBegin { get { return Color.White; } }
        public override Color ImageMarginGradientMiddle { get { return Color.White; } }
        public override Color ImageMarginGradientEnd { get { return Color.White; } }
        public override Color SeparatorDark { get { return FluentPalette.Border; } }
        public override Color SeparatorLight { get { return Color.White; } }
        public override Color GripDark { get { return FluentPalette.Border; } }
        public override Color GripLight { get { return Color.White; } }
    }

    internal static class FluentPalette
    {
        public static readonly Color Canvas = Color.FromArgb(244, 246, 250);
        public static readonly Color Surface = Color.White;
        public static readonly Color SurfaceMuted = Color.FromArgb(241, 245, 249);
        public static readonly Color Text = Color.FromArgb(15, 23, 42);
        public static readonly Color Muted = Color.FromArgb(100, 116, 139);
        public static readonly Color Border = Color.FromArgb(226, 232, 240);
        public static readonly Color Accent = Color.FromArgb(37, 99, 235);
        public static readonly Color AccentHover = Color.FromArgb(29, 78, 216);
        public static readonly Color AccentPressed = Color.FromArgb(30, 64, 175);
        public static readonly Color AccentSoft = Color.FromArgb(239, 246, 255);
        public static readonly Color Success = Color.FromArgb(21, 128, 61);
        public static readonly Color SuccessSoft = Color.FromArgb(220, 252, 231);
        public static readonly Color Danger = Color.FromArgb(220, 38, 38);
        public static readonly Color DangerSoft = Color.FromArgb(254, 226, 226);
        public static readonly Color Sidebar = Color.FromArgb(11, 18, 32);
        public static readonly Color SidebarHover = Color.FromArgb(23, 35, 56);
        public static readonly Color SidebarPressed = Color.FromArgb(32, 48, 74);
        public static readonly Color SidebarText = Color.FromArgb(203, 213, 225);
        public static readonly Color SidebarMuted = Color.FromArgb(129, 145, 169);

        public static GraphicsPath RoundRect(Rectangle bounds, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            if (radius <= 0)
            {
                path.AddRectangle(bounds);
                return path;
            }
            int d = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
            if (d <= 0) return path;
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    /// <summary>Panel con fondo y borde redondeados; no usa recursos externos.</summary>
    internal class RoundedPanel : Panel
    {
        public int CornerRadius { get; set; }
        public Color FillColor { get; set; }
        public Color BorderColor { get; set; }
        public int BorderWidth { get; set; }

        public RoundedPanel()
        {
            CornerRadius = 14;
            FillColor = Color.White;
            BorderColor = FluentPalette.Border;
            BorderWidth = 1;
            BackColor = Color.Transparent;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            base.OnPaintBackground(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = FluentPalette.RoundRect(rect, CornerRadius))
            {
                using (SolidBrush fill = new SolidBrush(FillColor)) e.Graphics.FillPath(fill, path);
                if (BorderWidth > 0 && BorderColor.A > 0)
                {
                    using (Pen pen = new Pen(BorderColor, BorderWidth)) e.Graphics.DrawPath(pen, path);
                }
            }
        }
    }

    /// <summary>Botón plano redondeado con estados hover/pressed y glifo Fluent.</summary>
    internal sealed class ModernButton : Button
    {
        public string Glyph { get; set; }
        public float GlyphSize { get; set; }
        public Color FillColor { get; set; }
        public Color HoverColor { get; set; }
        public Color PressedColor { get; set; }
        public Color BorderColor { get; set; }
        public int BorderWidth { get; set; }
        public int CornerRadius { get; set; }
        public Color GlyphColor { get; set; }
        public Color DisabledTextColor { get; set; }
        public Color DisabledFillColor { get; set; }

        private bool _hover;
        private bool _pressed;

        public ModernButton()
        {
            Glyph = "";
            GlyphSize = 11f;
            FillColor = Color.White;
            HoverColor = FluentPalette.SurfaceMuted;
            PressedColor = Color.FromArgb(226, 232, 240);
            BorderColor = FluentPalette.Border;
            BorderWidth = 1;
            CornerRadius = 9;
            GlyphColor = FluentPalette.Muted;
            DisabledTextColor = Color.FromArgb(148, 163, 184);
            DisabledFillColor = Color.FromArgb(248, 250, 252);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            BackColor = Color.Transparent;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
        }

        private Color OutsideColor()
        {
            Control p = Parent;
            while (p != null)
            {
                if (p.BackColor.A == 255) return p.BackColor;
                p = p.Parent;
            }
            return Color.White;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(OutsideColor());
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Color fill = !Enabled ? DisabledFillColor : (_pressed ? PressedColor : (_hover ? HoverColor : FillColor));
            Color text = Enabled ? ForeColor : DisabledTextColor;
            Color glyph = Enabled ? GlyphColor : DisabledTextColor;
            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = FluentPalette.RoundRect(rect, CornerRadius))
            {
                using (SolidBrush brush = new SolidBrush(fill)) e.Graphics.FillPath(brush, path);
                if (BorderWidth > 0 && BorderColor.A > 0)
                {
                    using (Pen pen = new Pen(BorderColor, BorderWidth)) e.Graphics.DrawPath(pen, path);
                }
            }

            bool hasGlyph = !string.IsNullOrEmpty(Glyph);
            bool leftAligned = TextAlign == ContentAlignment.MiddleLeft || TextAlign == ContentAlignment.TopLeft;
            int textLeft = 14;
            int glyphWidth = 0;
            Font glyphFont = null;
            if (hasGlyph)
            {
                try { glyphFont = new Font("Segoe MDL2 Assets", GlyphSize, FontStyle.Regular); }
                catch { glyphFont = new Font("Segoe UI Symbol", GlyphSize, FontStyle.Regular); }
                Size gs = TextRenderer.MeasureText(Glyph, glyphFont);
                glyphWidth = gs.Width;
            }

            int totalGlyphText = 0;
            Size textSize = Size.Empty;
            if (!string.IsNullOrEmpty(Text))
            {
                textSize = TextRenderer.MeasureText(Text, Font);
                if (hasGlyph) totalGlyphText = glyphWidth + 8 + textSize.Width;
                else totalGlyphText = textSize.Width;
            }
            else if (hasGlyph) totalGlyphText = glyphWidth;

            int contentX = leftAligned ? 14 : Math.Max(8, (Width - totalGlyphText) / 2);
            int glyphX = contentX;
            if (hasGlyph && !string.IsNullOrEmpty(Text) && !leftAligned)
            {
                int combined = glyphWidth + 8 + textSize.Width;
                glyphX = Math.Max(8, (Width - combined) / 2);
            }
            if (hasGlyph)
            {
                Rectangle gr = new Rectangle(glyphX, 0, glyphWidth + 4, Height);
                TextRenderer.DrawText(e.Graphics, Glyph, glyphFont, gr, glyph, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);
                textLeft = glyphX + glyphWidth + 8;
            }
            if (!string.IsNullOrEmpty(Text))
            {
                int tx = leftAligned ? Math.Max(10, textLeft) : (hasGlyph ? glyphX + glyphWidth + 8 : contentX);
                int tw = Math.Max(0, Width - tx - 10);
                Rectangle tr = new Rectangle(tx, 0, tw, Height);
                TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
                TextRenderer.DrawText(e.Graphics, Text, Font, tr, text, flags);
            }
            if (Focused && ShowFocusCues)
            {
                using (Pen pen = new Pen(Color.FromArgb(120, FluentPalette.Accent), 1) { DashStyle = DashStyle.Dot })
                {
                    e.Graphics.DrawRectangle(pen, 3, 3, Width - 7, Height - 7);
                }
            }
            if (glyphFont != null) glyphFont.Dispose();
        }
    }

    /// <summary>Etiqueta tipo chip, con fondo redondeado; respeta ForeColor para el estado.</summary>
    internal sealed class PillLabel : Label
    {
        public Color PillColor { get; set; }
        public Color PillBorderColor { get; set; }
        public int BorderWidth { get; set; }
        public int CornerRadius { get; set; }

        public PillLabel()
        {
            PillColor = FluentPalette.SurfaceMuted;
            PillBorderColor = Color.Transparent;
            BorderWidth = 0;
            CornerRadius = 11;
            BackColor = Color.Transparent;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = FluentPalette.RoundRect(rect, CornerRadius))
            {
                using (SolidBrush brush = new SolidBrush(PillColor)) e.Graphics.FillPath(brush, path);
                if (BorderWidth > 0 && PillBorderColor.A > 0)
                {
                    using (Pen pen = new Pen(PillBorderColor, BorderWidth)) e.Graphics.DrawPath(pen, path);
                }
            }
            Rectangle textRect = new Rectangle(10, 0, Math.Max(0, Width - 20), Height);
            TextRenderer.DrawText(e.Graphics, Text, Font, textRect, Enabled ? ForeColor : Color.FromArgb(148, 163, 184),
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    /// <summary>Casilla de verificación Fluent, con caja redondeada y marca vectorial.</summary>
    internal sealed class ModernCheckBox : CheckBox
    {
        public ModernCheckBox()
        {
            AutoSize = false;
            BackColor = Color.White;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Color textColor = Enabled ? Color.FromArgb(51, 65, 85) : Color.FromArgb(148, 163, 184);
            int box = 18;
            Rectangle boxRect = new Rectangle(2, Math.Max(0, (Height - box) / 2), box, box);
            using (GraphicsPath path = FluentPalette.RoundRect(boxRect, 4))
            {
                using (SolidBrush fill = new SolidBrush(Checked ? FluentPalette.Accent : (Enabled ? Color.White : Color.FromArgb(248, 250, 252))))
                    e.Graphics.FillPath(fill, path);
                using (Pen pen = new Pen(Checked ? FluentPalette.Accent : Color.FromArgb(203, 213, 225), 1))
                    e.Graphics.DrawPath(pen, path);
            }
            if (Checked)
            {
                using (Font iconFont = new Font("Segoe MDL2 Assets", 10f, FontStyle.Bold))
                {
                    Rectangle check = new Rectangle(4, Math.Max(0, (Height - 18) / 2) - 1, 18, 18);
                    TextRenderer.DrawText(e.Graphics, "\uE73E", iconFont, check, Color.White,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }
            }
            Rectangle tr = new Rectangle(28, 0, Math.Max(0, Width - 30), Height);
            TextRenderer.DrawText(e.Graphics, Text, Font, tr, textColor,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }
    internal static class FluentUi
    {
        public static void Primary(Button b) { Style(b, FluentPalette.Accent, FluentPalette.AccentHover, FluentPalette.AccentPressed, Color.White, false, FluentPalette.Accent, Color.White); }
        public static void Secondary(Button b) { Style(b, Color.White, FluentPalette.SurfaceMuted, Color.FromArgb(226, 232, 240), FluentPalette.Text, true, FluentPalette.Border, FluentPalette.Muted); }
        public static void Danger(Button b) { Style(b, FluentPalette.DangerSoft, Color.FromArgb(254, 202, 202), Color.FromArgb(252, 165, 165), FluentPalette.Danger, false, FluentPalette.Danger, FluentPalette.Danger); }

        private static void Style(Button b, Color fill, Color hover, Color pressed, Color fore, bool border, Color borderColor, Color glyph)
        {
            if (b == null) return;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.UseVisualStyleBackColor = false;
            b.BackColor = Color.Transparent;
            b.ForeColor = fore;
            ModernButton mb = b as ModernButton;
            if (mb != null)
            {
                mb.FillColor = fill;
                mb.HoverColor = hover;
                mb.PressedColor = pressed;
                mb.ForeColor = fore;
                mb.BorderWidth = border ? 1 : 0;
                mb.BorderColor = borderColor;
                mb.GlyphColor = glyph;
                mb.CornerRadius = 8;
            }
        }
    }

}
