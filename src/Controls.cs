using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace NcmAudioConverter
{
    internal static class Theme
    {
        public static readonly Color Background = Color.FromArgb(246, 248, 252);
        public static readonly Color Surface = Color.White;
        public static readonly Color Text = Color.FromArgb(29, 39, 60);
        public static readonly Color Muted = Color.FromArgb(116, 128, 151);
        public static readonly Color Accent = Color.FromArgb(45, 104, 255);
        public static readonly Color AccentDark = Color.FromArgb(34, 86, 225);
        public static readonly Color Border = Color.FromArgb(221, 227, 238);
        public static readonly Color Soft = Color.FromArgb(237, 242, 250);
        public static readonly Color Success = Color.FromArgb(18, 143, 88);
        public static readonly Color Warning = Color.FromArgb(194, 112, 12);
        public static readonly Color Danger = Color.FromArgb(211, 67, 67);
    }

    internal static class Geometry
    {
        public static GraphicsPath RoundedRectangle(RectangleF rect, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float diameter = radius * 2f;
            if (diameter > rect.Width) diameter = rect.Width;
            if (diameter > rect.Height) diameter = rect.Height;
            if (diameter <= 0.5f)
            {
                path.AddRectangle(rect);
                return path;
            }
            RectangleF arc = new RectangleF(rect.X, rect.Y, diameter, diameter);
            path.AddArc(arc, 180, 90);
            arc.X = rect.Right - diameter;
            path.AddArc(arc, 270, 90);
            arc.Y = rect.Bottom - diameter;
            path.AddArc(arc, 0, 90);
            arc.X = rect.X;
            path.AddArc(arc, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal sealed class LogoControl : Control
    {
        public LogoControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Size = new Size(48, 48);
            TabStop = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF r = new RectangleF(2, 2, 42, 42);
            using (GraphicsPath path = Geometry.RoundedRectangle(r, 12))
            using (LinearGradientBrush brush = new LinearGradientBrush(r, Color.FromArgb(68, 128, 255), Color.FromArgb(35, 85, 224), 55f))
            {
                g.FillPath(brush, path);
            }

            using (Pen notePen = new Pen(Color.White, 2.6f))
            using (SolidBrush white = new SolidBrush(Color.White))
            {
                notePen.StartCap = LineCap.Round;
                notePen.EndCap = LineCap.Round;
                notePen.LineJoin = LineJoin.Round;
                g.FillEllipse(white, 11.5f, 27f, 9f, 6.5f);
                g.DrawLine(notePen, 20.2f, 29.5f, 20.2f, 14f);
                g.DrawBezier(notePen, 20.2f, 14f, 24f, 13f, 27.5f, 14.5f, 29.5f, 17f);
                g.DrawLine(notePen, 29.5f, 17f, 29.5f, 22.5f);
            }

            using (Pen arrowPen = new Pen(Color.FromArgb(235, 244, 255), 2f))
            {
                arrowPen.StartCap = LineCap.Round;
                arrowPen.EndCap = LineCap.Round;
                arrowPen.LineJoin = LineJoin.Round;
                g.DrawLine(arrowPen, 34f, 29f, 34f, 37f);
                g.DrawLine(arrowPen, 31f, 34f, 34f, 37f);
                g.DrawLine(arrowPen, 37f, 34f, 34f, 37f);
            }
        }
    }

    internal sealed class SlimProgressBar : Control
    {
        private int _value;

        public SlimProgressBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Height = 8;
        }

        public int Value
        {
            get { return _value; }
            set
            {
                int next = Math.Max(0, Math.Min(100, value));
                if (next != _value) { _value = next; Invalidate(); }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF trackRect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            using (GraphicsPath track = Geometry.RoundedRectangle(trackRect, Height / 2f))
            using (SolidBrush trackBrush = new SolidBrush(Color.FromArgb(226, 232, 243)))
                g.FillPath(trackBrush, track);

            if (_value <= 0) return;
            float fillWidth = (Width * _value) / 100f;
            using (GraphicsPath track = Geometry.RoundedRectangle(trackRect, Height / 2f))
            using (SolidBrush fillBrush = new SolidBrush(Theme.Accent))
            {
                GraphicsState state = g.Save();
                g.SetClip(track);
                g.FillRectangle(fillBrush, 0f, 0f, fillWidth, Height);
                g.Restore(state);
            }
        }
    }

    internal sealed class RoundedButton : Button
    {
        private bool _hover;
        private bool _down;

        public int Radius = 10;
        public Color NormalBack = Theme.Accent;
        public Color HoverBack = Theme.AccentDark;
        public Color PressedBack = Color.FromArgb(27, 72, 194);
        public Color DisabledBack = Color.FromArgb(205, 214, 232);
        public Color NormalFore = Color.White;
        public Color DisabledFore = Color.FromArgb(246, 248, 252);
        public Color BorderColor = Color.Transparent;

        public RoundedButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            Height = 44;
            TabStop = true;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            Graphics g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color back = !Enabled ? DisabledBack : (_down ? PressedBack : (_hover ? HoverBack : NormalBack));
            Color fore = Enabled ? NormalFore : DisabledFore;
            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath path = Geometry.RoundedRectangle(rect, Radius))
            using (SolidBrush brush = new SolidBrush(back))
            {
                g.FillPath(brush, path);
                if (BorderColor != Color.Transparent)
                {
                    using (Pen pen = new Pen(BorderColor, 1f)) g.DrawPath(pen, path);
                }
            }
            TextRenderer.DrawText(
                g, Text, Font, new Rectangle(4, 0, Width - 8, Height), fore,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            if (Focused && ShowFocusCues && Enabled)
            {
                RectangleF focusRect = new RectangleF(4f, 4f, Width - 9f, Height - 9f);
                using (GraphicsPath path = Geometry.RoundedRectangle(focusRect, Math.Max(1f, Radius - 4f)))
                using (Pen focusPen = new Pen(Color.FromArgb(170, Color.White), 1f))
                {
                    focusPen.DashStyle = DashStyle.Dot;
                    g.DrawPath(focusPen, path);
                }
            }
        }
    }

    internal sealed class ModeOption : RadioButton
    {
        private bool _hover;

        public ModeOption()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            Appearance = Appearance.Button;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            BackColor = Color.Transparent;
            TextAlign = ContentAlignment.MiddleCenter;
            Cursor = Cursors.Hand;
            AutoSize = false;
            TabStop = true;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnCheckedChanged(EventArgs e) { Invalidate(); base.OnCheckedChanged(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            Graphics g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color back;
            Color fore;
            Color border;
            if (!Enabled)
            {
                back = Color.FromArgb(240, 243, 248);
                fore = Color.FromArgb(166, 175, 191);
                border = Color.FromArgb(229, 234, 243);
            }
            else if (Checked)
            {
                back = Theme.Accent;
                fore = Color.White;
                border = Theme.Accent;
            }
            else
            {
                back = _hover ? Color.FromArgb(235, 241, 252) : Color.FromArgb(241, 244, 250);
                fore = Color.FromArgb(61, 74, 96);
                border = Color.FromArgb(218, 225, 238);
            }

            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath path = Geometry.RoundedRectangle(rect, 10))
            using (SolidBrush brush = new SolidBrush(back))
            using (Pen pen = new Pen(border, 1f))
            {
                g.FillPath(brush, path);
                if (!Checked || !Enabled || !_hover) g.DrawPath(pen, path);
            }
            TextRenderer.DrawText(
                g, Text, Font, new Rectangle(4, 0, Width - 8, Height), fore,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            if (Focused && ShowFocusCues && Enabled)
            {
                RectangleF focusRect = new RectangleF(4f, 4f, Width - 9f, Height - 9f);
                using (GraphicsPath path = Geometry.RoundedRectangle(focusRect, 6f))
                using (Pen pen = new Pen(Checked ? Color.FromArgb(180, Color.White) : Theme.Accent, 1f))
                {
                    pen.DashStyle = DashStyle.Dot;
                    g.DrawPath(pen, path);
                }
            }
        }
    }

    internal sealed class DropZone : Panel
    {
        private bool _hot;
        private readonly Font _titleFont;
        private readonly Font _hintFont;

        public DropZone()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Background;
            Cursor = Cursors.Hand;
            _titleFont = new Font("Microsoft YaHei UI", 12.5f, FontStyle.Bold, GraphicsUnit.Point);
            _hintFont = new Font("Microsoft YaHei UI", 8.8f, FontStyle.Regular, GraphicsUnit.Point);
        }

        public bool Hot
        {
            get { return _hot; }
            set { if (_hot != value) { _hot = value; Invalidate(); } }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF rect = new RectangleF(2f, 2f, Width - 5f, Height - 5f);
            using (GraphicsPath path = Geometry.RoundedRectangle(rect, 15))
            using (SolidBrush fill = new SolidBrush(_hot ? Color.FromArgb(239, 245, 255) : Theme.Surface))
            using (Pen pen = new Pen(_hot ? Theme.Accent : Color.FromArgb(194, 205, 224), _hot ? 2f : 1.4f))
            {
                pen.DashStyle = DashStyle.Dash;
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }

            int centerX = Width / 2;
            RectangleF iconRect = new RectangleF(centerX - 20f, 10f, 40f, 40f);
            using (GraphicsPath iconPath = Geometry.RoundedRectangle(iconRect, 12))
            using (SolidBrush iconBrush = new SolidBrush(_hot ? Theme.Accent : Color.FromArgb(232, 240, 255)))
            {
                g.FillPath(iconBrush, iconPath);
            }

            using (Pen arrowPen = new Pen(_hot ? Color.White : Theme.Accent, 2.2f))
            {
                arrowPen.StartCap = LineCap.Round;
                arrowPen.EndCap = LineCap.Round;
                arrowPen.LineJoin = LineJoin.Round;
                float x = centerX;
                g.DrawLine(arrowPen, x, 19f, x, 35f);
                g.DrawLine(arrowPen, x - 5.5f, 29.5f, x, 35f);
                g.DrawLine(arrowPen, x + 5.5f, 29.5f, x, 35f);
                g.DrawLine(arrowPen, x - 9f, 41f, x + 9f, 41f);
            }

            string title = _hot ? "松开鼠标即可添加" : "把 .ncm 文件拖到这里";
            string hint = "支持多个文件或文件夹 · 也可以点击这里浏览";
            Rectangle titleRect = new Rectangle(10, 55, Width - 20, 26);
            Rectangle hintRect = new Rectangle(10, 82, Width - 20, 22);
            TextRenderer.DrawText(g, title, _titleFont, titleRect, _hot ? Theme.Accent : Theme.Text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g, hint, _hintFont, hintRect, Theme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _titleFont.Dispose();
                _hintFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
