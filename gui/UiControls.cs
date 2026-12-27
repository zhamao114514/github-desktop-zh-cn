// 自绘控件：圆角按钮、卡片、版本标签、警告图标。
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GhdL10nTool
{
    internal static class GraphicsHelpers
    {
        public static GraphicsPath RoundRect(Rectangle bounds, int radius)
        {
            int d = radius * 2;
            if (d <= 0) d = 1;
            if (d > bounds.Width) d = bounds.Width;
            if (d > bounds.Height) d = bounds.Height;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    public sealed class RoundedButton : Button
    {
        public int CornerRadius { get; set; }
        public Color NormalBackColor { get; set; }
        public Color HoverBackColor { get; set; }
        public Color PressedBackColor { get; set; }
        public Color DisabledBackColor { get; set; }
        public Color BorderColor { get; set; }
        public int BorderWidth { get; set; }

        private bool hovered;
        private bool pressed;

        public RoundedButton()
        {
            CornerRadius = 10;
            NormalBackColor = Color.White;
            HoverBackColor = Color.FromArgb(243, 246, 250);
            PressedBackColor = Color.FromArgb(230, 237, 245);
            DisabledBackColor = Color.FromArgb(234, 238, 242);
            BorderColor = Color.FromArgb(208, 215, 222);
            BorderWidth = 1;

            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            BackColor = Color.FromArgb(246, 248, 250);
            UseVisualStyleBackColor = false;
            Cursor = Cursors.Hand;
            TextAlign = ContentAlignment.MiddleCenter;
        }

        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
            Color background = Parent != null ? Parent.BackColor : SystemColors.Control;
            using (SolidBrush brush = new SolidBrush(background))
            {
                pevent.Graphics.FillRectangle(brush, ClientRectangle);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // Button 的双缓冲在 AllPaintingInWmPaint 下不会自动调用 OnPaintBackground，
            // 这里必须自己先铺满父容器底色，圆角外侧才不会露出黑色缓冲区。
            Color backdrop = Parent != null ? Parent.BackColor : BackColor;
            using (SolidBrush backdropBrush = new SolidBrush(backdrop))
            {
                g.FillRectangle(backdropBrush, ClientRectangle);
            }

            Color fill;
            if (!Enabled) fill = DisabledBackColor;
            else if (pressed) fill = PressedBackColor;
            else if (hovered) fill = HoverBackColor;
            else fill = NormalBackColor;

            Color textColor = Enabled ? ForeColor : Color.FromArgb(140, 149, 159);
            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = GraphicsHelpers.RoundRect(rect, CornerRadius))
            {
                using (SolidBrush brush = new SolidBrush(fill))
                {
                    g.FillPath(brush, path);
                }
                if (BorderWidth > 0)
                {
                    using (Pen pen = new Pen(Enabled ? BorderColor : Color.FromArgb(208, 215, 222), BorderWidth))
                    {
                        g.DrawPath(pen, path);
                    }
                }
            }

            Rectangle textRect = new Rectangle(10, 0, Math.Max(0, Width - 20), Height);
            TextRenderer.DrawText(g, Text, Font, textRect, textColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            if (Focused && ShowFocusCues)
            {
                Rectangle focusRect = new Rectangle(4, 4, Width - 9, Height - 9);
                ControlPaint.DrawFocusRectangle(g, focusRect, textColor, fill);
            }
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            hovered = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hovered = false;
            pressed = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            if (mevent.Button == MouseButtons.Left)
            {
                pressed = true;
                Invalidate();
            }
            base.OnMouseDown(mevent);
        }

        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            pressed = false;
            Invalidate();
            base.OnMouseUp(mevent);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            Invalidate();
            base.OnEnabledChanged(e);
        }
    }

    public sealed class CardPanel : Panel
    {
        public int CornerRadius { get; set; }
        public Color BorderColor { get; set; }

        public CardPanel()
        {
            CornerRadius = 12;
            BorderColor = Color.FromArgb(216, 222, 228);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
        }

        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            UpdateRegion();
        }

        private void UpdateRegion()
        {
            if (Width <= 0 || Height <= 0) return;
            using (GraphicsPath path = GraphicsHelpers.RoundRect(new Rectangle(0, 0, Width, Height), CornerRadius))
            {
                Region old = Region;
                Region = new Region(path);
                if (old != null) old.Dispose();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = GraphicsHelpers.RoundRect(new Rectangle(0, 0, Width - 1, Height - 1), CornerRadius))
            using (Pen pen = new Pen(BorderColor, 1))
            {
                e.Graphics.DrawPath(pen, path);
            }
        }
    }

    public sealed class PillLabel : Control
    {
        public Color FillColor { get; set; }
        public Color OutlineColor { get; set; }

        public PillLabel()
        {
            FillColor = Color.FromArgb(221, 244, 255);
            OutlineColor = Color.FromArgb(178, 224, 255);
            ForeColor = Color.FromArgb(5, 80, 174);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
            Height = 28;
        }

        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
            Color background = Parent != null ? Parent.BackColor : SystemColors.Control;
            using (SolidBrush brush = new SolidBrush(background))
            {
                pevent.Graphics.FillRectangle(brush, ClientRectangle);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = GraphicsHelpers.RoundRect(rect, Height / 2))
            using (SolidBrush brush = new SolidBrush(FillColor))
            using (Pen pen = new Pen(OutlineColor, 1))
            {
                g.FillPath(brush, path);
                g.DrawPath(pen, path);
            }
            Rectangle textRect = new Rectangle(14, 0, Width - 28, Height);
            TextRenderer.DrawText(g, Text, Font, textRect, ForeColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }
    }

    public sealed class WarningIcon : Control
    {
        public WarningIcon()
        {
            Size = new Size(46, 46);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
            Color background = Parent != null ? Parent.BackColor : SystemColors.Control;
            using (SolidBrush brush = new SolidBrush(background))
            {
                pevent.Graphics.FillRectangle(brush, ClientRectangle);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float w = Width;
            float h = Height;
            PointF[] triangle = new PointF[]
            {
                new PointF(w * 0.50f, h * 0.10f),
                new PointF(w * 0.94f, h * 0.86f),
                new PointF(w * 0.06f, h * 0.86f)
            };
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddPolygon(triangle);
                using (LinearGradientBrush fill = new LinearGradientBrush(new RectangleF(0, 0, w, h),
                    Color.FromArgb(255, 212, 102), Color.FromArgb(247, 178, 56), 90f))
                {
                    g.FillPath(fill, path);
                }
                using (Pen pen = new Pen(Color.FromArgb(191, 135, 0), 1.6f))
                {
                    pen.LineJoin = LineJoin.Round;
                    g.DrawPath(pen, path);
                }
            }
            using (Pen mark = new Pen(Color.FromArgb(125, 78, 0), 3.6f))
            {
                mark.StartCap = LineCap.Round;
                mark.EndCap = LineCap.Round;
                g.DrawLine(mark, w * 0.50f, h * 0.36f, w * 0.50f, h * 0.58f);
            }
            using (SolidBrush dot = new SolidBrush(Color.FromArgb(125, 78, 0)))
            {
                float r = w * 0.055f;
                g.FillEllipse(dot, w * 0.50f - r, h * 0.69f - r, r * 2, r * 2);
            }
        }
    }
}
