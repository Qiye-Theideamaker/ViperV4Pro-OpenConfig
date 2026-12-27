// ============================================================================
// ViperV4Pro-OpenConfig — 非盈利开源研究项目 / Non-Profit Research Project
// Original Author: Qiye-Theideamaker
// Original Repo:   https://github.com/Qiye-Theideamaker/ViperV4Pro-OpenConfig
// Copyright (c) 2026 Qiye-Theideamaker. All Rights Reserved.
//
// 【严禁商用 · 严禁转载 · 允许署名二次开发】
// 1. 本项目为纯非盈利项目，严禁任何形式的商用、售卖、付费代刷或盈利活动；
// 2. 未经作者书面授权，严禁原样转载、搬运或二次分发本源码及文档；
// 3. 允许二次开发，但必须显著注释来源于原作者 Qiye-Theideamaker 及原仓库，
//    且二次开发产物同样严禁商用盈利。详见仓库根目录 LICENSE。
//
// [STRICTLY NON-COMMERCIAL · NO REPOSTING · ATTRIBUTION REQUIRED]
// Commercial use and unauthorized reposting are prohibited. Derivative works
// are permitted ONLY with clear attribution to Qiye-Theideamaker & the repo
// above, and derivative outputs MUST remain non-commercial. See LICENSE.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ViperConfig4
{
    /// <summary>
    /// 全局滚轮保护与惯性平滑滚动过滤器：阻止滚轮误改下拉框/数字框/滑块，
    /// 并在开启丝滑动画时将页面滚轮无缝转交给 PageCanvasPanel 惯性平滑滚动。
    /// </summary>
    public class WheelGuardFilter : IMessageFilter
    {
        const int WM_MOUSEWHEEL = 0x020A;

        public bool PreFilterMessage(ref Message m)
        {
            if (m.Msg != WM_MOUSEWHEEL) return false;
            Control c = Control.FromHandle(m.HWnd);
            Control underMouse = FindControlAtCursor();
            if (IsGuarded(c) || IsGuarded(underMouse))
            {
                return true;
            }
            if (UiTheme.AnimationsEnabled)
            {
                Control probe = underMouse ?? c;
                if (!HasOwnScroll(probe))
                {
                    PageCanvasPanel page = FindScrollablePage(probe);
                    if (page != null)
                    {
                        int delta = (short)((m.WParam.ToInt64() >> 16) & 0xFFFF);
                        if (delta != 0)
                        {
                            page.SmoothScrollByWheel(delta);
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        static bool HasOwnScroll(Control c)
        {
            while (c != null)
            {
                if (c is ListBox || c is ListView || c is RichTextBox) return true;
                var tb = c as TextBox;
                if (tb != null && tb.Multiline) return true;
                var cb = c as ComboBox;
                if (cb != null && cb.DroppedDown) return true;
                c = c.Parent;
            }
            return false;
        }

        static PageCanvasPanel FindScrollablePage(Control c)
        {
            while (c != null)
            {
                var p = c as PageCanvasPanel;
                if (p != null && !p.IsWallpaperRoot && p.AutoScroll && p.VerticalScroll.Visible)
                    return p;
                c = c.Parent;
            }
            return null;
        }

        static Control FindControlAtCursor()
        {
            Form f = Form.ActiveForm;
            if (f == null) return null;
            Point pt = f.PointToClient(Cursor.Position);
            Control cur = f.GetChildAtPoint(pt, GetChildAtPointSkip.Invisible);
            while (cur != null)
            {
                Control next = cur.GetChildAtPoint(cur.PointToClient(Cursor.Position), GetChildAtPointSkip.Invisible);
                if (next == null) break;
                cur = next;
            }
            return cur;
        }

        static bool IsGuarded(Control c)
        {
            while (c != null)
            {
                if (c is NumericUpDown || c is TrackBar) return true;
                var cb = c as ComboBox;
                if (cb != null) return !cb.DroppedDown;
                c = c.Parent;
            }
            return false;
        }
    }

    /// <summary>
    /// 深午夜蓝灰自绘下拉框（消除原生刺眼白框并防未展开误滚轮）。
    /// </summary>
    public class DarkComboBox : ComboBox
    {
        static readonly Color BG      = UiTheme.Input;
        static readonly Color BG_DIS  = Color.FromArgb(14, 21, 34);
        static readonly Color TXT     = UiTheme.Text;
        static readonly Color TXT_DIS = UiTheme.Dim;

        public DarkComboBox()
        {
            DropDownStyle = ComboBoxStyle.DropDownList;
            DrawMode = DrawMode.OwnerDrawFixed;
            FlatStyle = FlatStyle.Flat;
            BackColor = BG;
            ForeColor = TXT;
            ItemHeight = 23;
            UiTheme.ApplyDarkScrollbars(this);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                using (var g = CreateGraphics())
                {
                    float scale = Math.Max(1.0f, g.DpiX / 96.0f);
                    int targetH = Math.Max(23, (int)Math.Round(23f * scale));
                    if (ItemHeight != targetH) ItemHeight = targetH;
                }
            }
            catch { }
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            bool isEdit = (e.State & DrawItemState.ComboBoxEdit) != 0;
            bool selected = (e.State & DrawItemState.Selected) != 0 && !isEdit;
            Color bg = !Enabled ? BG_DIS : (selected ? UiTheme.AccentSoft : BG);
            using (var br = new SolidBrush(bg)) e.Graphics.FillRectangle(br, e.Bounds);
            if (e.Index < 0 || e.Index >= Items.Count) return;
            Color fg = !Enabled ? TXT_DIS : (selected ? UiTheme.Accent : TXT);
            string text = GetItemText(Items[e.Index]);
            int padRight = isEdit ? UiTheme.S(4) : UiTheme.S(12);
            var r = new Rectangle(e.Bounds.X + UiTheme.S(8), e.Bounds.Y, Math.Max(8, e.Bounds.Width - UiTheme.S(8) - padRight), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, text, Font, r, fg, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x020A && !DroppedDown) return;
            base.WndProc(ref m);
            if (m.Msg == 0x000F)
            {
                using (var g = Graphics.FromHwnd(Handle))
                {
                    int arrowW = UiTheme.S(22);
                    var rect = new Rectangle(0, 0, Width - 1, Height - 1);
                    using (var pen = new Pen(UiTheme.Border, 1f)) g.DrawRectangle(pen, rect);
                    var btnRect = new Rectangle(Math.Max(1, Width - arrowW), 1, Math.Max(1, arrowW - 1), Math.Max(1, Height - 2));
                    using (var br = new SolidBrush(Enabled ? BG : BG_DIS)) g.FillRectangle(br, btnRect);
                    int cx = Width - arrowW / 2, cy = Height / 2;
                    int arm = UiTheme.S(4), dy = UiTheme.S(2);
                    Point[] tri = new[] { new Point(cx - arm, cy - dy), new Point(cx + arm, cy - dy), new Point(cx, cy + dy + 1) };
                    using (var br = new SolidBrush(Enabled ? UiTheme.Muted : TXT_DIS))
                        g.FillPolygon(br, tri);
                }
            }
        }
    }

    /// <summary>
    /// 支持预合成自定义壁纸、柔和主题氛围光、惯性平滑滚轮与双缓冲无闪烁的页面容器。
    /// </summary>
    public class PageCanvasPanel : Panel
    {
        public bool IsWallpaperRoot = false;
        float _scrollCurY = 0f;
        float _scrollTargetY = 0f;
        bool _scrollAnimActive = false;

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool ShowScrollBar(IntPtr hWnd, int wBar, bool bShow);
        const int SB_HORZ = 0;

        public PageCanvasPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = UiTheme.Bg;
            AutoScrollMargin = new Size(0, 16);
        }

        public void SmoothScrollByWheel(int wheelDelta)
        {
            if (IsDisposed || !AutoScroll || !VerticalScroll.Visible) return;
            int maxScroll = Math.Max(0, VerticalScroll.Maximum - VerticalScroll.LargeChange + 1);
            if (maxScroll <= 0) return;

            int actualY = -AutoScrollPosition.Y;
            if (!_scrollAnimActive)
            {
                _scrollCurY = actualY;
                _scrollTargetY = actualY;
            }
            float step = -(wheelDelta / 120.0f) * UiTheme.Sf(96f);
            _scrollTargetY = Math.Max(0f, Math.Min(maxScroll, _scrollTargetY + step));
            _scrollAnimActive = true;

            FluidMotion.Run(this, dt => {
                if (IsDisposed || !Visible || !VerticalScroll.Visible) { _scrollAnimActive = false; return false; }
                int curMax = Math.Max(0, VerticalScroll.Maximum - VerticalScroll.LargeChange + 1);
                if (_scrollTargetY > curMax) _scrollTargetY = curMax;
                bool moving = FluidMotion.StepEase(ref _scrollCurY, _scrollTargetY, 16.5f, dt, 0.5f);
                int ny = Math.Max(0, Math.Min(curMax, (int)Math.Round(_scrollCurY)));
                if (ny != -AutoScrollPosition.Y)
                {
                    AutoScrollPosition = new Point(0, ny);
                }
                if (!moving) _scrollAnimActive = false;
                return moving;
            });
        }

        public void CancelSmoothScroll()
        {
            _scrollAnimActive = false;
            FluidMotion.Cancel(this);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) FluidMotion.Cancel(this);
            base.Dispose(disposing);
        }

        public void HideHorizontalScrollBar()
        {
            try
            {
                HorizontalScroll.Maximum = 0;
                HorizontalScroll.Enabled = false;
                HorizontalScroll.Visible = false;
                if (IsHandleCreated) ShowScrollBar(Handle, SB_HORZ, false);
            }
            catch { }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            UiTheme.ApplyDarkScrollbars(this);
            HideHorizontalScrollBar();
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(UiTheme.Bg);
            var wp = UiTheme.CachedWallpaper;
            if (wp != null)
            {
                int ox = 0, oy = 0;
                if (!IsWallpaperRoot)
                {
                    Control p = this;
                    while (p != null)
                    {
                        var root = p as PageCanvasPanel;
                        if (root != null && root.IsWallpaperRoot) break;
                        ox += p.Left;
                        oy += p.Top;
                        p = p.Parent;
                    }
                }
                e.Graphics.DrawImage(wp, new Rectangle(0, 0, Width, Height), new Rectangle(ox, oy, Width, Height), GraphicsUnit.Pixel);
            }
            else if (Height > 32 && Width > 32)
            {
                int glowH = Math.Min(Height, UiTheme.S(210));
                using (var lg = new LinearGradientBrush(new Rectangle(0, 0, Width, glowH),
                    Color.FromArgb(20, UiTheme.Accent), Color.FromArgb(0, UiTheme.Accent), LinearGradientMode.Vertical))
                {
                    e.Graphics.FillRectangle(lg, 0, 0, Width, glowH);
                }
            }
        }
    }

    /// <summary>
    /// Aero Telemetry 大圆角流光卡片容器（支持主题染色边框、光标追随聚焦流光、零字体分配缓存）。
    /// </summary>
    public class CardPanel : Panel
    {
        public string CardTitle { get; set; }
        public string CardSubtitle { get; set; }
        public Color SubtitleColor = UiTheme.Muted;
        public bool UseThemeBorder = true;
        public Color BorderColor = UiTheme.BorderBase;
        public Color CardBack = UiTheme.Card;

        float _hoverT = 0f;
        bool _hover = false;
        float _glowX = -1f;
        int _lastGlowPaintX = -999;

        public CardPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = UiTheme.Card;
            Padding = new Padding(16, 44, 16, 14);
        }

        void UpdateHoverGlow(bool inside, float localX)
        {
            bool stateChanged = (_hover != inside);
            _hover = inside;
            if (inside && localX >= 0f) _glowX = localX;
            if (!UiTheme.AnimationsEnabled)
            {
                _hoverT = inside ? 1f : 0f;
                if (stateChanged || (inside && Math.Abs((int)_glowX - _lastGlowPaintX) >= 8)) Invalidate(new Rectangle(0, 0, Width, Math.Max(4, HeaderHeight + 4)));
                return;
            }
            if (stateChanged)
            {
                FluidMotion.Run(this, dt => {
                    if (IsDisposed) return false;
                    bool moving = FluidMotion.StepEase(ref _hoverT, _hover ? 1f : 0f, 14f, dt, 0.02f);
                    Invalidate();
                    return moving;
                });
            }
            else if (inside && Math.Abs((int)_glowX - _lastGlowPaintX) >= 6)
            {
                _lastGlowPaintX = (int)_glowX;
                Invalidate(new Rectangle(0, 0, Width, Math.Max(6, UiTheme.S(12))));
            }
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            Point pt = PointToClient(Cursor.Position);
            UpdateHoverGlow(true, pt.X);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            UpdateHoverGlow(true, e.X);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (!ClientRectangle.Contains(PointToClient(Cursor.Position)))
                UpdateHoverGlow(false, _glowX);
        }

        protected override void OnControlAdded(ControlEventArgs e)
        {
            base.OnControlAdded(e);
            if (e != null && e.Control != null)
            {
                Control child = e.Control;
                child.MouseEnter += (cs, ce) => {
                    if (!IsDisposed) UpdateHoverGlow(true, PointToClient(Cursor.Position).X);
                };
                child.MouseMove += (cs, ce) => {
                    if (!IsDisposed) UpdateHoverGlow(true, PointToClient(Cursor.Position).X);
                };
                child.MouseLeave += (cs, ce) => {
                    if (!IsDisposed && !ClientRectangle.Contains(PointToClient(Cursor.Position)))
                        UpdateHoverGlow(false, _glowX);
                };
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) FluidMotion.Cancel(this);
            base.Dispose(disposing);
        }

        /// <summary>动态标题栏高度（随当前 DPI 缩放与字体实测高度自动撑开，绝不出现分割线压字）。</summary>
        public int HeaderHeight
        {
            get
            {
                int baseH = UiTheme.S(40);
                try
                {
                    int th = TextRenderer.MeasureText("测试 Ag", UiTheme.FontCardTitle, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Height;
                    return Math.Max(baseH, th + UiTheme.S(16));
                }
                catch { return baseH; }
            }
        }

        public int ContentTop { get { return HeaderHeight + UiTheme.S(8); } }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // 在 OnPaint 中统一双缓冲绘制，避免闪烁
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var wp = UiTheme.CachedWallpaper;
            if (wp != null)
            {
                int ox = 0, oy = 0;
                Control cur = this;
                while (cur != null)
                {
                    var root = cur as PageCanvasPanel;
                    if (root != null && root.IsWallpaperRoot) break;
                    ox += cur.Left;
                    oy += cur.Top;
                    cur = cur.Parent;
                }
                g.DrawImage(wp, new Rectangle(0, 0, Width, Height), new Rectangle(ox, oy, Width, Height), GraphicsUnit.Pixel);
            }
            else
            {
                g.Clear(UiTheme.Bg);
            }

            int alpha = (wp != null) ? Math.Max(80, Math.Min(255, UiTheme.CardOpacity)) : Math.Max(140, Math.Min(255, UiTheme.CardOpacity));
            int bdAlpha = Math.Max(0, Math.Min(255, UiTheme.BorderAlpha));
            Color baseBd = UseThemeBorder ? UiTheme.Border : BorderColor;
            Color dynBd = (_hoverT > 0.01f) ? UiTheme.Blend(baseBd, UiTheme.Accent, _hoverT * 0.42f) : baseBd;
            Color bd = Color.FromArgb(Math.Min(255, bdAlpha + (int)(28 * _hoverT)), dynBd);
            Color fillCol = (_hoverT > 0.01f) ? UiTheme.Blend(CardBack, UiTheme.Card2, _hoverT * 0.22f) : CardBack;

            int padX = UiTheme.S(16);
            int hdrH = HeaderHeight;
            int rad = UiTheme.S(12);
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = UiTheme.RoundRect(rect, rad))
            using (var br = new SolidBrush(Color.FromArgb(alpha, fillCol)))
            {
                g.FillPath(br, path);
                if (bdAlpha > 0)
                {
                    using (var pen = new Pen(bd, 1.1f))
                        g.DrawPath(pen, path);
                }
            }

            // 顶部主题流光高光线 + 光标追随聚焦微光（Fluent Reveal）
            if (bdAlpha > 10 && Width > rad * 2 + 4)
            {
                int lineAlpha = (int)((58 + 38 * _hoverT) * (bdAlpha / 255f));
                using (var glowPen = new Pen(Color.FromArgb(Math.Min(255, lineAlpha), UiTheme.Accent), 1f))
                    g.DrawLine(glowPen, rad, 1, Width - rad - 1, 1);

                if (_hoverT > 0.03f && _glowX >= 0f)
                {
                    float span = UiTheme.Sf(110f);
                    float gx0 = Math.Max(rad, _glowX - span);
                    float gx1 = Math.Min(Width - rad - 1, _glowX + span);
                    if (gx1 > gx0 + 6f)
                    {
                        using (var lg = new LinearGradientBrush(new PointF(gx0, 1f), new PointF(gx1, 1f),
                            Color.FromArgb(0, UiTheme.Accent), Color.FromArgb(0, UiTheme.Accent)))
                        {
                            var cb = new ColorBlend(3);
                            cb.Colors = new Color[] {
                                Color.FromArgb(0, UiTheme.Accent),
                                Color.FromArgb((int)(195 * _hoverT * (bdAlpha / 255f)), UiTheme.Accent),
                                Color.FromArgb(0, UiTheme.Accent)
                            };
                            cb.Positions = new float[] { 0f, 0.5f, 1f };
                            lg.InterpolationColors = cb;
                            using (var gp = new Pen(lg, 1.8f))
                                g.DrawLine(gp, gx0, 1.2f, gx1, 1.2f);
                        }
                    }
                    _lastGlowPaintX = (int)_glowX;
                }
            }

            int titleRight = padX;
            if (!string.IsNullOrEmpty(CardTitle))
            {
                float pillH = UiTheme.Sf(15f + 3f * _hoverT);
                float pillW = UiTheme.Sf(3.5f);
                using (var pill = UiTheme.RoundRect(new RectangleF(UiTheme.Sf(14f), (hdrH - pillH) * 0.5f, pillW, pillH), pillW * 0.5f))
                using (var br = new SolidBrush(UiTheme.Accent))
                    g.FillPath(br, pill);

                int tx = UiTheme.S(24);
                int maxTw = Math.Max(40, Width - tx - padX);
                var sz = TextRenderer.MeasureText(g, CardTitle, UiTheme.FontCardTitle, new Size(maxTw, hdrH), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                var tr = new Rectangle(tx, 0, Math.Min(sz.Width + UiTheme.S(8), maxTw), hdrH - 1);
                TextRenderer.DrawText(g, CardTitle, UiTheme.FontCardTitle, tr, UiTheme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                titleRight = tr.Right + UiTheme.S(8);
            }

            if (!string.IsNullOrEmpty(CardSubtitle) && Width - padX > titleRight + UiTheme.S(56))
            {
                var sr = new Rectangle(titleRight, 0, Width - padX - titleRight, hdrH - 1);
                TextRenderer.DrawText(g, CardSubtitle, UiTheme.FontCardSub, sr, SubtitleColor, TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            }

            using (var sep = new Pen(Color.FromArgb(30 + (int)(26 * _hoverT), UiTheme.Accent), 1f))
                g.DrawLine(sep, padX, hdrH - 1, Width - padX, hdrH - 1);
        }

        public static GraphicsPath RoundRect(Rectangle r, int rad)
        {
            return UiTheme.RoundRect(r, rad);
        }
    }

    /// <summary>
    /// 5 控制点抗锯齿动态灵敏度曲线画布。
    /// </summary>
    public class CurveCanvas : Control
    {
        public float[] Nodes = new float[] { 1.0f, 1.0f, 1.0f, 1.0f, 1.0f };
        public bool Interactive = true;
        int _dragIdx = -1;
        public event EventHandler CurveChanged;

        public CurveCanvas()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
        }

        public void LoadFrom250(float[] pts)
        {
            if (pts == null || pts.Length != 250) return;
            int[] idx = new[] { 0, 62, 125, 187, 249 };
            for (int i = 0; i < 5; i++)
                Nodes[i] = Math.Max(0.25f, Math.Min(3.00f, pts[idx[i]]));
            Invalidate();
        }

        public float[] ExportTo250()
        {
            float[] pts = new float[250];
            for (int i = 0; i < 250; i++)
            {
                float t = i / 249.0f * 4.0f;
                int seg = Math.Min(3, (int)t);
                float frac = t - seg;
                pts[i] = Nodes[seg] + (Nodes[seg + 1] - Nodes[seg]) * frac;
            }
            return pts;
        }

        Rectangle PlotRect() { return new Rectangle(52, 18, Math.Max(40, Width - 74), Math.Max(40, Height - 44)); }

        PointF NodeToScreen(int i)
        {
            var r = PlotRect();
            float x = r.Left + r.Width * (i / 4.0f);
            float normY = (Nodes[i] - 0.25f) / (3.00f - 0.25f);
            float y = r.Bottom - normY * r.Height;
            return new PointF(x, y);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(UiTheme.Bg);
            var r = PlotRect();

            using (var gridPen = new Pen(UiTheme.BorderSoft, 1f))
            using (var refPen = new Pen(Color.FromArgb(64, 92, 130), 1f) { DashStyle = DashStyle.Dash })
            using (var f = new Font("Segoe UI", 8f))
            using (var br = new SolidBrush(UiTheme.Muted))
            using (var borderPen = new Pen(UiTheme.Border, 1f))
            {
                float[] yMarks = new[] { 0.25f, 1.0f, 2.0f, 3.0f };
                foreach (float ym in yMarks)
                {
                    float y = r.Bottom - ((ym - 0.25f) / 2.75f) * r.Height;
                    g.DrawLine(Math.Abs(ym - 1.0f) < 0.01f ? refPen : gridPen, r.Left, y, r.Right, y);
                    g.DrawString(ym.ToString("0.00x"), f, br, 6, y - 7);
                }
                for (int i = 0; i <= 4; i++)
                {
                    float x = r.Left + r.Width * (i / 4.0f);
                    g.DrawLine(gridPen, x, r.Top, x, r.Bottom);
                    g.DrawString((i * 25) + "%", f, br, x - 12, r.Bottom + 6);
                }
                g.DrawRectangle(borderPen, r);
            }

            var pts = new PointF[5];
            for (int i = 0; i < 5; i++) pts[i] = NodeToScreen(i);
            using (var fillPath = new GraphicsPath())
            {
                fillPath.AddLines(pts);
                fillPath.AddLine(pts[4].X, r.Bottom, pts[0].X, r.Bottom);
                fillPath.CloseFigure();
                using (var lg = new LinearGradientBrush(r, Color.FromArgb(65, UiTheme.Accent), Color.FromArgb(5, UiTheme.Accent), 90f))
                    g.FillPath(lg, fillPath);
            }
            using (var linePen = new Pen(Interactive ? UiTheme.Accent : UiTheme.Dim, 2.4f))
                g.DrawLines(linePen, pts);

            using (var f = new Font("Segoe UI", 7.8f, FontStyle.Bold))
            {
                for (int i = 0; i < 5; i++)
                {
                    var p = pts[i];
                    float rad = (_dragIdx == i) ? 7.5f : 5.5f;
                    using (var br = new SolidBrush(Interactive ? UiTheme.Accent : Color.Gray))
                        g.FillEllipse(br, p.X - rad, p.Y - rad, rad * 2, rad * 2);
                    g.DrawEllipse(Pens.White, p.X - rad, p.Y - rad, rad * 2, rad * 2);
                    g.DrawString(Nodes[i].ToString("0.00"), f, Brushes.LightGray, p.X - 13, p.Y - 21);
                }
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (!Interactive) return;
            for (int i = 0; i < 5; i++)
            {
                var p = NodeToScreen(i);
                if (Math.Abs(e.X - p.X) <= 14 && Math.Abs(e.Y - p.Y) <= 14) { _dragIdx = i; Invalidate(); return; }
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (!Interactive || _dragIdx < 0) return;
            var r = PlotRect();
            float norm = (r.Bottom - e.Y) / (float)r.Height;
            float val = 0.25f + norm * 2.75f;
            val = (float)Math.Round(Math.Max(0.25f, Math.Min(3.00f, val)) * 20f) / 20f;
            if (Math.Abs(Nodes[_dragIdx] - val) > 0.001f)
            {
                Nodes[_dragIdx] = val;
                Invalidate();
                if (CurveChanged != null) CurveChanged(this, EventArgs.Empty);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e) { _dragIdx = -1; Invalidate(); }
    }

    /// <summary>
    /// 8000Hz 帧间隔波形与抖动实时图。
    /// </summary>
    public class TimingGraph : Control
    {
        readonly Queue<double> _samplesUs = new Queue<double>();
        public TimingGraph()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        public void AddSample(double us)
        {
            if (_samplesUs.Count >= 120) _samplesUs.Dequeue();
            _samplesUs.Enqueue(us);
        }

        public void ClearSamples() { _samplesUs.Clear(); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(UiTheme.Bg);
            var r = new Rectangle(52, 12, Math.Max(40, Width - 66), Math.Max(40, Height - 28));
            using (var p = new Pen(UiTheme.Border)) g.DrawRectangle(p, r);

            double[] marks = new[] { 125.0, 250.0, 500.0, 1000.0 };
            using (var f = new Font("Segoe UI", 7.8f))
            using (var br = new SolidBrush(UiTheme.Muted))
            {
                foreach (double m in marks)
                {
                    float y = r.Bottom - (float)(m / 1100.0) * r.Height;
                    Color c = Math.Abs(m - 125.0) < 1 ? UiTheme.Accent : UiTheme.BorderSoft;
                    using (var pen = new Pen(c) { DashStyle = DashStyle.Dot }) g.DrawLine(pen, r.Left, y, r.Right, y);
                    g.DrawString(m.ToString("0") + "us", f, br, 4, y - 6);
                }
            }

            if (_samplesUs.Count < 2) return;
            var arr = _samplesUs.ToArray();
            var pts = new PointF[arr.Length];
            for (int i = 0; i < arr.Length; i++)
            {
                float x = r.Left + (r.Width * i) / (float)Math.Max(1, arr.Length - 1);
                double clamped = Math.Min(1100.0, Math.Max(0.0, arr[i]));
                float y = r.Bottom - (float)(clamped / 1100.0) * r.Height;
                pts[i] = new PointF(x, y);
            }
            using (var pen = new Pen(UiTheme.Accent, 2.0f))
                g.DrawLines(pen, pts);
        }
    }

    /// <summary>
    /// 滑轨预设参考刻度锚点（例如「0 零门槛」「32 V3P默认」「40 V4P默认」）。
    /// </summary>
    public class SliderMarker
    {
        public int Value;
        public string Label;
        public Color Color;
        public SliderMarker(int value, string label, Color color)
        {
            Value = value; Label = label; Color = color;
        }
    }

    /// <summary>
    /// 自绘双缓冲顺滑滑轨（保留全部预设刻度锚点与点击吸附、悬停发光气泡，缓动结束立即 Stop 保证待机 0% CPU）。
    /// </summary>
    public class SmoothSlider : Control
    {
        int _min = 0, _max = 100, _value = 0;
        float _visualVal = 0f;
        bool _dragging = false, _hover = false;
        Timer _anim;

        public Color Accent = UiTheme.Accent;
        public Color TrackBg = Color.FromArgb(30, 44, 68);
        public List<SliderMarker> Markers = new List<SliderMarker>();
        public Func<int, string> FormatBubble;
        public bool Compact = false;
        public event EventHandler ValueChanged;

        public int Minimum
        {
            get { return _min; }
            set { _min = value; if (_value < _min) { _value = _min; _visualVal = _min; } Invalidate(); }
        }
        public int Maximum
        {
            get { return _max; }
            set { _max = value; if (_value > _max) { _value = _max; _visualVal = _max; } Invalidate(); }
        }
        public int Value
        {
            get { return _value; }
            set
            {
                int nv = Math.Max(_min, Math.Min(_max, value));
                if (nv != _value)
                {
                    _value = nv;
                    if (_dragging || !IsHandleCreated || !UiTheme.AnimationsEnabled) _visualVal = _value;
                    else StartAnim();
                    Invalidate();
                    if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
                }
                else
                {
                    if (!IsHandleCreated) _visualVal = _value;
                }
            }
        }

        public void SetValueImmediate(int value)
        {
            _value = Math.Max(_min, Math.Min(_max, value));
            _visualVal = _value;
            Invalidate();
        }

        public SmoothSlider()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            _anim = new Timer { Interval = 16 };
            _anim.Tick += (s, e) => {
                float diff = _value - _visualVal;
                if (Math.Abs(diff) < 0.08f)
                {
                    _visualVal = _value;
                    _anim.Stop();
                }
                else
                {
                    _visualVal += diff * 0.34f;
                }
                Invalidate();
            };
        }

        void StartAnim()
        {
            if (IsHandleCreated && !_anim.Enabled) _anim.Start();
        }

        public static int RecommendedHeight(bool compact)
        {
            if (compact) return UiTheme.S(28);
            int labelH = UiTheme.S(16);
            try
            {
                using (var mf = new Font("Microsoft YaHei UI", 7.6f))
                    labelH = TextRenderer.MeasureText("32 V3P默认", mf, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Height;
            }
            catch { }
            return UiTheme.S(34) + labelH + UiTheme.S(8);
        }

        int PadX { get { return UiTheme.S(14); } }
        int TrackY { get { return Compact ? Height / 2 : UiTheme.S(22); } }

        int XToValue(int x)
        {
            int w = Math.Max(1, Width - PadX * 2);
            float t = (x - PadX) / (float)w;
            if (t < 0f) t = 0f;
            if (t > 1f) t = 1f;
            return _min + (int)Math.Round(t * (_max - _min));
        }

        float ValToX(float v)
        {
            int span = Math.Max(1, _max - _min);
            float t = (v - _min) / (float)span;
            return PadX + t * (Width - PadX * 2);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (!Enabled || e.Button != MouseButtons.Left) return;
            // 若点击在下方刻度锚点文字区域，自动精准吸附到最近的预设锚点！
            if (!Compact && Markers.Count > 0 && e.Y > TrackY + 6)
            {
                SliderMarker best = null;
                float bestDist = 42f;
                for (int i = 0; i < Markers.Count; i++)
                {
                    float dist = Math.Abs(e.X - ValToX(Markers[i].Value));
                    if (dist < bestDist) { bestDist = dist; best = Markers[i]; }
                }
                if (best != null)
                {
                    Value = best.Value;
                    base.OnMouseDown(e);
                    return;
                }
            }
            _dragging = true;
            Capture = true;
            Value = XToValue(e.X);
            Invalidate();
            base.OnMouseDown(e);
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_dragging && Enabled) Value = XToValue(e.X);
            base.OnMouseMove(e);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (_dragging) { _dragging = false; Capture = false; Invalidate(); }
            base.OnMouseUp(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color bg = (Parent is CardPanel) ? ((CardPanel)Parent).CardBack : (Parent != null ? Parent.BackColor : UiTheme.Card);
            if (bg == Color.Transparent) bg = UiTheme.Card;
            g.Clear(bg);

            int ty = TrackY;
            int th = Compact ? UiTheme.S(6) : UiTheme.S(7);
            int tw = Math.Max(4, Width - PadX * 2);
            Color activeCol = Enabled ? Accent : Color.FromArgb(64, 78, 96);

            // 底轨
            using (var gp = UiTheme.RoundRect(new RectangleF(PadX, ty - th / 2f, tw, th), th / 2f))
            using (var br = new SolidBrush(TrackBg))
                g.FillPath(br, gp);

            // 填充高亮轨
            float kx = ValToX(_visualVal);
            float fw = Math.Max(th, kx - PadX);
            using (var gp = UiTheme.RoundRect(new RectangleF(PadX, ty - th / 2f, Math.Min(tw, fw), th), th / 2f))
            using (var br = new SolidBrush(activeCol))
                g.FillPath(br, gp);

            // 预设参考刻度点与下方文字标注（随 DPI 动态缩放，绝不重叠裁切）
            if (!Compact && Markers.Count > 0)
            {
                using (var mf = new Font("Microsoft YaHei UI", 7.6f))
                {
                    float prevRight = -100f;
                    float dotY = ty + th / 2f + UiTheme.Sf(3f);
                    float txtY = dotY + UiTheme.Sf(7f);
                    for (int i = 0; i < Markers.Count; i++)
                    {
                        var mk = Markers[i];
                        float mx = ValToX(mk.Value);
                        bool isExact = (mk.Value == _value);
                        Color mc = Enabled ? mk.Color : UiTheme.Dim;
                        float dr = UiTheme.Sf(isExact ? 3f : 2.2f);
                        using (var pb = new SolidBrush(mc))
                            g.FillEllipse(pb, mx - dr, dotY, dr * 2f, dr * 2f);
                        if (!string.IsNullOrEmpty(mk.Label))
                        {
                            Size sz = TextRenderer.MeasureText(g, mk.Label, mf, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                            float lx = mx - sz.Width / 2f;
                            if (lx < 0f) lx = 0f;
                            if (lx < prevRight + UiTheme.Sf(4f)) lx = prevRight + UiTheme.Sf(4f);
                            if (lx + sz.Width > Width) lx = Math.Max(prevRight + 2f, Width - sz.Width);
                            if (lx + sz.Width <= Width + 4)
                            {
                                TextRenderer.DrawText(g, mk.Label, mf, new Point((int)lx, (int)txtY),
                                    Color.FromArgb(Enabled ? (isExact ? 255 : 195) : 100, mc), TextFormatFlags.NoPrefix);
                                prevRight = lx + sz.Width;
                            }
                        }
                    }
                }
            }

            // 拖动/悬停微发光外环
            float kr = UiTheme.Sf(_dragging ? 8.2f : (_hover ? 7.5f : 6.8f));
            if (Compact) kr = UiTheme.Sf(_dragging ? 7.2f : (_hover ? 6.5f : 5.8f));
            if (Enabled && (_hover || _dragging))
            {
                float glow = UiTheme.Sf(4.5f);
                using (var gb = new SolidBrush(Color.FromArgb(_dragging ? 80 : 44, activeCol)))
                    g.FillEllipse(gb, kx - kr - glow, ty - kr - glow, (kr + glow) * 2f, (kr + glow) * 2f);
            }

            // 滑块圆钮
            using (var kb = new SolidBrush(Enabled ? Color.White : Color.FromArgb(140, 152, 168)))
                g.FillEllipse(kb, kx - kr, ty - kr, kr * 2f, kr * 2f);
            using (var kp = new Pen(activeCol, UiTheme.Sf(2.0f)))
                g.DrawEllipse(kp, kx - kr, ty - kr, kr * 2f, kr * 2f);

            // 拖动或悬停时上方跟随提示气泡
            if (!Compact && Enabled && (_dragging || _hover) && FormatBubble != null)
            {
                string tip = FormatBubble(_value);
                using (var tf = new Font("Microsoft YaHei UI", 7.6f, FontStyle.Bold))
                {
                    Size sz = TextRenderer.MeasureText(g, tip, tf, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                    float bw = sz.Width + UiTheme.Sf(12f), bh = sz.Height + UiTheme.Sf(3f);
                    float bx = kx - bw / 2f;
                    if (bx < 1f) bx = 1f;
                    if (bx + bw > Width - 1f) bx = Width - 1f - bw;
                    float by = Math.Max(0f, ty - kr - bh - UiTheme.Sf(3f));
                    using (var gp = UiTheme.RoundRect(new RectangleF(bx, by, bw, bh), UiTheme.Sf(5f)))
                    using (var bb = new SolidBrush(UiTheme.Bg))
                    using (var bp = new Pen(activeCol, 1.2f))
                    {
                        g.FillPath(bb, gp);
                        g.DrawPath(bp, gp);
                    }
                    TextRenderer.DrawText(g, tip, tf, new Rectangle((int)bx, (int)by, (int)bw, (int)bh), UiTheme.Text,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _anim != null) { _anim.Stop(); _anim.Dispose(); _anim = null; }
            base.Dispose(disposing);
        }
    }

    /// <summary>
    /// 自绘双缓冲现代圆角开关（动画结束立即 Stop）。
    /// </summary>
    public class ToggleSwitch : Control
    {
        bool _checked = false, _hover = false;
        float _pos = 0f;
        Timer _anim;
        public Color OnColor = UiTheme.Accent;
        public Color OffColor = Color.FromArgb(36, 50, 74);
        public event EventHandler CheckedChanged;

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked != value)
                {
                    _checked = value;
                    if (UiTheme.AnimationsEnabled && IsHandleCreated)
                    {
                        if (!_anim.Enabled) _anim.Start();
                    }
                    else
                    {
                        if (_anim.Enabled) _anim.Stop();
                        _pos = _checked ? 1f : 0f;
                    }
                    Invalidate();
                    if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
                }
            }
        }

        public void SetCheckedSilent(bool value)
        {
            _checked = value;
            _pos = _checked ? 1f : 0f;
            Invalidate();
        }

        public ToggleSwitch()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            TabStop = true;
            Size = new Size(44, 22);
            Cursor = Cursors.Hand;
            _anim = new Timer { Interval = 16 };
            _anim.Tick += (s, e) => {
                float target = _checked ? 1f : 0f;
                float diff = target - _pos;
                if (Math.Abs(diff) < 0.03f) { _pos = target; _anim.Stop(); }
                else _pos += diff * 0.35f;
                Invalidate();
            };
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnClick(EventArgs e)
        {
            if (!Enabled) return;
            Focus();
            Checked = !Checked;
            base.OnClick(e);
        }
        protected override bool IsInputKey(Keys keyData)
        {
            if (keyData == Keys.Space || keyData == Keys.Enter) return true;
            return base.IsInputKey(keyData);
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (Enabled && (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter))
            {
                Checked = !Checked;
                e.Handled = true;
                e.SuppressKeyPress = true;
                return;
            }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color bg = (Parent is CardPanel) ? ((CardPanel)Parent).CardBack : (Parent != null ? Parent.BackColor : UiTheme.Card);
            if (bg == Color.Transparent) bg = UiTheme.Card;
            g.Clear(bg);

            int h = Height - 2, w = Width - 2;
            Color cOff = Enabled ? OffColor : Color.FromArgb(26, 36, 52);
            Color cOn = Enabled ? OnColor : Color.FromArgb(32, 74, 62);
            int r = (int)(cOff.R + (cOn.R - cOff.R) * _pos);
            int gr = (int)(cOff.G + (cOn.G - cOff.G) * _pos);
            int b = (int)(cOff.B + (cOn.B - cOff.B) * _pos);

            using (var gp = new GraphicsPath())
            {
                gp.AddArc(1, 1, h, h, 90, 180);
                gp.AddArc(1 + w - h, 1, h, h, 270, 180);
                gp.CloseFigure();
                using (var br = new SolidBrush(Color.FromArgb(r, gr, b)))
                    g.FillPath(br, gp);
                if ((_hover || Focused) && Enabled)
                {
                    using (var pen = new Pen(Focused ? Color.White : Color.FromArgb(110, Color.White), Focused ? 1.8f : 1f))
                        g.DrawPath(pen, gp);
                }
            }
            float kd = h - 6f;
            float kx = 4f + _pos * (w - h);
            using (var kb = new SolidBrush(Enabled ? Color.White : Color.FromArgb(130, 144, 162)))
                g.FillEllipse(kb, kx, 4f, kd, kd);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _anim != null) { _anim.Stop(); _anim.Dispose(); _anim = null; }
            base.Dispose(disposing);
        }
    }

    /// <summary>
    /// 4 档一键手感组合圆角卡片按钮（Fluent 光标微光追随 + 按压弹性回弹 + 单时钟零独立 Timer）。
    /// </summary>
    public class QuickPresetCard : Control
    {
        public string TitleText, SubText, BadgeText, ActiveTagText;
        public Color Accent = UiTheme.Accent;
        public bool IsActive;
        bool _hover;
        bool _pressed;
        float _hoverT = 0f;
        float _pressT = 0f;
        PointF _cursorPt = new PointF(-100f, -100f);

        public QuickPresetCard()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            MouseEnter += (s, e) => { _hover = true; KickAnim(); };
            MouseMove += (s, e) => {
                _cursorPt = new PointF(e.X, e.Y);
                if (Enabled && UiTheme.AnimationsEnabled) Invalidate();
            };
            MouseLeave += (s, e) => { _hover = false; _pressed = false; KickAnim(); };
            MouseDown += (s, e) => { if (e.Button == MouseButtons.Left && Enabled) { _pressed = true; KickAnim(); } };
            MouseUp += (s, e) => { if (_pressed) { _pressed = false; KickAnim(); } };
        }

        void KickAnim()
        {
            if (!UiTheme.AnimationsEnabled || !IsHandleCreated)
            {
                _hoverT = _hover ? 1f : 0f;
                _pressT = _pressed ? 1f : 0f;
                Invalidate();
                return;
            }
            FluidMotion.Run(this, dt => {
                if (IsDisposed) return false;
                bool m1 = FluidMotion.StepEase(ref _hoverT, _hover ? 1f : 0f, 16f, dt, 0.02f);
                bool m2 = FluidMotion.StepEase(ref _pressT, _pressed ? 1f : 0f, 26f, dt, 0.02f);
                Invalidate();
                return m1 || m2;
            });
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) FluidMotion.Cancel(this);
            base.Dispose(disposing);
        }

        /// <summary>按当前卡片宽度与 DPI 字高精确估算不裁切文字的推荐高度。</summary>
        public int MeasureRecommendedHeight(int cardWidth)
        {
            int padTop = UiTheme.S(7), padBot = UiTheme.S(8), innerW = Math.Max(60, cardWidth - UiTheme.S(22));
            int titleH = UiTheme.S(22), subH = UiTheme.S(34);
            try
            {
                titleH = Math.Max(UiTheme.S(20), TextRenderer.MeasureText(TitleText ?? "A", UiTheme.FontPresetTitle, new Size(innerW, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Height + UiTheme.S(3));
                subH = Math.Max(UiTheme.S(28), TextRenderer.MeasureText(SubText ?? "A\nB", UiTheme.FontPresetSub, new Size(innerW, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + UiTheme.S(4));
            }
            catch { }
            return padTop + titleH + UiTheme.S(4) + subH + padBot;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color pbg = (Parent is CardPanel) ? ((CardPanel)Parent).CardBack : (Parent != null ? Parent.BackColor : UiTheme.Card);
            g.Clear(pbg);

            int ctlAlpha = Math.Max(90, Math.Min(255, UiTheme.ControlAlpha));
            int bdAlpha = Math.Max(0, Math.Min(255, UiTheme.BorderAlpha));
            Color hoverBg = UiTheme.Blend(UiTheme.Bg, UiTheme.Card2, _hoverT);
            Color hoverBd = UiTheme.Blend(UiTheme.Border, UiTheme.Blend(Color.FromArgb(62, 86, 122), Accent, 0.45f), _hoverT);
            Color bg = !Enabled ? Color.FromArgb(ctlAlpha, 14, 21, 34) :
                       (IsActive ? Color.FromArgb(Math.Min(255, ctlAlpha + 20), UiTheme.Blend(UiTheme.AccentSoft, UiTheme.Card2, _hoverT * 0.35f)) :
                       Color.FromArgb(ctlAlpha, hoverBg));
            Color bd = !Enabled ? Color.FromArgb(bdAlpha, UiTheme.BorderSoft) :
                       (IsActive ? Accent : Color.FromArgb(Math.Max(bdAlpha, (int)(160 * _hoverT)), hoverBd));

            float inset = 1f + _pressT * 1.4f;
            var r = new RectangleF(inset, inset, Math.Max(8f, Width - 1f - inset * 2f), Math.Max(8f, Height - 1f - inset * 2f));
            using (var path = UiTheme.RoundRect(r, UiTheme.Sf(9f)))
            using (var br = new SolidBrush(bg))
            {
                g.FillPath(br, path);

                // Fluent 光标追随微光斑（零位图分配，严格 using 释放）
                if (Enabled && _hoverT > 0.04f && _cursorPt.X >= 0f)
                {
                    var oldClip = g.Clip;
                    g.SetClip(path, CombineMode.Intersect);
                    float gr = Math.Max(UiTheme.Sf(68f), Width * 0.42f);
                    using (var gp = new GraphicsPath())
                    {
                        gp.AddEllipse(_cursorPt.X - gr, _cursorPt.Y - gr, gr * 2f, gr * 2f);
                        using (var pgb = new PathGradientBrush(gp))
                        {
                            pgb.CenterColor = Color.FromArgb((int)(34 * _hoverT), Accent);
                            pgb.SurroundColors = new Color[] { Color.FromArgb(0, Accent) };
                            g.FillPath(pgb, gp);
                        }
                    }
                    g.Clip = oldClip;
                }

                if (IsActive || bdAlpha > 0)
                {
                    using (var pen = new Pen(bd, IsActive ? 1.6f : (1f + 0.35f * _hoverT)))
                        g.DrawPath(pen, path);
                }
            }

            // 左侧竖向色条指示器
            using (var br = new SolidBrush(Enabled ? (IsActive ? Accent : Color.FromArgb(120 + (int)(110 * _hoverT), Accent)) : UiTheme.Dim))
            using (var barPath = UiTheme.RoundRect(new RectangleF(UiTheme.Sf(4f) + _pressT, UiTheme.Sf(9f), UiTheme.Sf(3f), Math.Max(8f, Height - UiTheme.Sf(18f))), UiTheme.Sf(1.5f)))
                g.FillPath(br, barPath);

            string tag = IsActive ? (ActiveTagText ?? "生效中") : BadgeText;
            int padTop = UiTheme.S(7) + (int)Math.Round(_pressT * 0.6f), padL = UiTheme.S(12), padR = UiTheme.S(8);
            int tagLeft = Width - padR;
            Size sz = TextRenderer.MeasureText(g, tag ?? "", UiTheme.FontTagBold, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            int prW = sz.Width + UiTheme.S(10);
            int prH = Math.Max(UiTheme.S(18), sz.Height + UiTheme.S(4));
            var pr = new Rectangle(Math.Max(padL, Width - prW - padR), padTop, prW, prH);
            tagLeft = pr.Left;
            using (var pp = UiTheme.RoundRect(pr, UiTheme.S(4)))
            using (var br = new SolidBrush(Enabled ? (IsActive ? Accent : Color.FromArgb(34 + (int)(26 * _hoverT), Accent)) : Color.FromArgb(24, 34, 50)))
                g.FillPath(br, pp);
            TextRenderer.DrawText(g, tag, UiTheme.FontTagBold, pr,
                Enabled ? (IsActive ? Color.FromArgb(6, 18, 22) : Accent) : UiTheme.Dim,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);

            Size tsz = TextRenderer.MeasureText(g, TitleText ?? "", UiTheme.FontPresetTitle, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            int th = Math.Max(UiTheme.S(20), tsz.Height + UiTheme.S(2));
            int tw = Math.Max(40, tagLeft - padL - UiTheme.S(4));
            TextRenderer.DrawText(g, TitleText, UiTheme.FontPresetTitle, new Rectangle(padL, padTop, tw, th),
                Enabled ? (IsActive ? Accent : UiTheme.Text) : UiTheme.Dim,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            int subTop = padTop + th + UiTheme.S(3);

            int subH = Math.Max(UiTheme.S(20), Height - subTop - UiTheme.S(6));
            TextRenderer.DrawText(g, SubText, UiTheme.FontPresetSub, new Rectangle(padL, subTop, Math.Max(40, Width - padL - UiTheme.S(8)), subH),
                Enabled ? UiTheme.Muted : Color.FromArgb(72, 86, 108),
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        }
    }

    /// <summary>
    /// 方案 C 极窄图标 Dock 侧栏导航按钮（单时钟微光渐变 + 按压微弹 + 零独立 Timer）。
    /// </summary>
    public class DockNavButton : Control
    {
        public string GlyphText = "";
        public string CaptionText = "";
        public bool IsActive = false;
        public bool ShowDot = false;
        bool _hover = false;
        bool _pressed = false;
        float _hoverT = 0f;
        float _pressT = 0f;

        public DockNavButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Size = new Size(56, 52);
            Cursor = Cursors.Hand;
            MouseEnter += (s, e) => { _hover = true; KickAnim(); };
            MouseLeave += (s, e) => { _hover = false; _pressed = false; KickAnim(); };
            MouseDown += (s, e) => { if (e.Button == MouseButtons.Left) { _pressed = true; KickAnim(); } };
            MouseUp += (s, e) => { if (_pressed) { _pressed = false; KickAnim(); } };
        }

        void KickAnim()
        {
            if (!UiTheme.AnimationsEnabled || !IsHandleCreated)
            {
                _hoverT = _hover ? 1f : 0f;
                _pressT = _pressed ? 1f : 0f;
                Invalidate();
                return;
            }
            FluidMotion.Run(this, dt => {
                if (IsDisposed) return false;
                bool m1 = FluidMotion.StepEase(ref _hoverT, _hover ? 1f : 0f, 18f, dt, 0.02f);
                bool m2 = FluidMotion.StepEase(ref _pressT, _pressed ? 1f : 0f, 28f, dt, 0.02f);
                Invalidate();
                return m1 || m2;
            });
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) FluidMotion.Cancel(this);
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color sideBg = Parent != null ? Parent.BackColor : UiTheme.Side;
            g.Clear(sideBg);

            float inset = 1f + _pressT * 1.4f;
            var r = new RectangleF(inset, inset, Math.Max(8f, Width - 1f - inset * 2f), Math.Max(8f, Height - 1f - inset * 2f));
            if (IsActive || _hoverT > 0.02f)
            {
                Color bg = IsActive
                    ? UiTheme.Blend(UiTheme.AccentSoft, UiTheme.Card2, _hoverT * 0.25f)
                    : UiTheme.Blend(sideBg, Color.FromArgb(22, 33, 52), _hoverT);
                Color bd = IsActive ? UiTheme.AccentBd : Color.FromArgb((int)(255 * _hoverT), UiTheme.Border);
                using (var gp = UiTheme.RoundRect(r, UiTheme.Sf(11f)))
                using (var br = new SolidBrush(bg))
                using (var pen = new Pen(bd, 1f))
                {
                    g.FillPath(br, gp);
                    if (IsActive || _hoverT > 0.1f) g.DrawPath(pen, gp);
                }
            }

            Color fg = IsActive ? UiTheme.Accent : UiTheme.Blend(UiTheme.Muted, UiTheme.Text, _hoverT);
            int iconH = Math.Max(14, (int)Math.Round(Height * 0.52));
            int capY = iconH - 1;
            int capH = Math.Max(12, Height - capY - 2);
            TextRenderer.DrawText(g, GlyphText, UiTheme.FontNavGlyph, new Rectangle(0, 2, Width, iconH), fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, CaptionText, IsActive ? UiTheme.FontNavCapBold : UiTheme.FontNavCap, new Rectangle(0, capY, Width, capH), fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            if (ShowDot)
            {
                int ds = UiTheme.S(7);
                using (var br = new SolidBrush(UiTheme.Accent))
                    g.FillEllipse(br, Width - ds - UiTheme.S(5), UiTheme.S(5), ds, ds);
            }
        }
    }

    /// <summary>
    /// 方案 C 顶部「新手简洁 / 极客专家」物理弹簧胶囊分段切换器。
    /// </summary>
    public class ModeSegmentedSwitch : Control
    {
        bool _expertMode = true;
        float _pillPos = 1f;
        float _pillVel = 0f;
        public string LeftText = "新手简洁";
        public string RightText = "极客专家";
        public event EventHandler ModeChanged;

        public bool ExpertMode
        {
            get { return _expertMode; }
            set
            {
                if (_expertMode != value)
                {
                    _expertMode = value;
                    if (UiTheme.AnimationsEnabled && IsHandleCreated)
                    {
                        FluidMotion.Run(this, dt => {
                            if (IsDisposed) return false;
                            bool moving = FluidMotion.StepSpring(ref _pillPos, ref _pillVel, _expertMode ? 1f : 0f, 360f, 26f, dt, 0.005f, 0.02f);
                            Invalidate();
                            return moving;
                        });
                    }
                    else
                    {
                        FluidMotion.Cancel(this);
                        _pillPos = _expertMode ? 1f : 0f;
                        _pillVel = 0f;
                    }
                    Invalidate();
                    if (ModeChanged != null) ModeChanged(this, EventArgs.Empty);
                }
            }
        }

        public ModeSegmentedSwitch()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Size = new Size(168, 30);
            Cursor = Cursors.Hand;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) FluidMotion.Cancel(this);
            base.Dispose(disposing);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                ExpertMode = (e.X >= Width / 2);
            }
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : UiTheme.HeroMid);

            var outer = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var gp = UiTheme.RoundRect(outer, Height / 2))
            using (var br = new SolidBrush(UiTheme.Bg))
            using (var pen = new Pen(UiTheme.Border, 1f))
            {
                g.FillPath(br, gp);
                g.DrawPath(pen, gp);
            }

            int half = Width / 2;
            float clamped = Math.Max(-0.04f, Math.Min(1.04f, _pillPos));
            float pillW = Math.Max(16f, half - 3f);
            float pillX = Math.Max(2f, Math.Min(Width - 2f - pillW, 3f + clamped * (Width - 6f - pillW)));
            var activeRect = new RectangleF(pillX, 3f, pillW, Math.Max(10f, Height - 6f));
            using (var ap = UiTheme.RoundRect(activeRect, (Height - 6f) * 0.5f))
            using (var br = new SolidBrush(UiTheme.Accent))
                g.FillPath(br, ap);

            var lr = new Rectangle(2, 0, half - 2, Height);
            var rr = new Rectangle(half, 0, Width - half - 2, Height);
            float blendT = Math.Max(0f, Math.Min(1f, _pillPos));
            Color leftFg = UiTheme.Blend(Color.FromArgb(6, 18, 22), UiTheme.Muted, blendT);
            Color rightFg = UiTheme.Blend(UiTheme.Muted, Color.FromArgb(6, 18, 22), blendT);
            TextRenderer.DrawText(g, LeftText, UiTheme.FontSegBold, lr, leftFg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, RightText, UiTheme.FontSegBold, rr, rightFg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }

    /// <summary>
    /// 流式滑行胶囊分段切换轨道（物理阻尼弹簧滑行 + 悬停微光 + 逐项禁态 + 按压回弹 + 零独立 Timer）。
    /// 用于性能页回报率与传感器刷新率等高频切换场景。
    /// </summary>
    public class FluidPillBar : Control
    {
        public sealed class PillItem
        {
            public string Text = "";
            public bool Enabled = true;
            public Color Accent = Color.Empty;
            public Color AccentSoft = Color.Empty;
            public string Tooltip = "";
        }

        PillItem[] _items = new PillItem[0];
        int _selectedIndex = -1;
        int _hoverIndex = -1;
        int _pressIndex = -1;
        float _pillX = 0f, _pillW = 0f, _pillVx = 0f, _pillVw = 0f;
        float _pressT = 0f;
        bool _pillInitialized = false;
        ToolTip _tip;
        int _lastTipIdx = -2;

        public event Action<int> ItemClicked;

        public int SelectedIndex { get { return _selectedIndex; } }

        public FluidPillBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            Size = new Size(340, 36);
        }

        public void AttachToolTip(ToolTip tip) { _tip = tip; }

        public void SetItems(string[] labels)
        {
            int n = (labels != null) ? labels.Length : 0;
            _items = new PillItem[n];
            for (int i = 0; i < n; i++) _items[i] = new PillItem { Text = labels[i] ?? "" };
            _pillInitialized = false;
            Invalidate();
        }

        public void SetItemState(int idx, string text, bool enabled, Color accent, Color accentSoft, string tooltip)
        {
            if (idx < 0 || idx >= _items.Length) return;
            if (text != null) _items[idx].Text = text;
            _items[idx].Enabled = enabled;
            _items[idx].Accent = accent;
            _items[idx].AccentSoft = accentSoft;
            _items[idx].Tooltip = tooltip ?? "";
            Invalidate();
        }

        public void SetSelectedIndex(int idx, bool animate)
        {
            if (idx < -1 || idx >= _items.Length) idx = -1;
            bool changed = (_selectedIndex != idx);
            _selectedIndex = idx;
            RectangleF tgt = GetSlotRect(idx);
            if (idx < 0 || tgt.Width <= 1f)
            {
                _pillInitialized = false;
                Invalidate();
                return;
            }
            if (!animate || !_pillInitialized || !UiTheme.AnimationsEnabled || !IsHandleCreated)
            {
                _pillX = tgt.X; _pillW = tgt.Width; _pillVx = 0f; _pillVw = 0f;
                _pillInitialized = true;
                Invalidate();
                return;
            }
            if (changed) KickSpring();
            else Invalidate();
        }

        RectangleF GetSlotRect(int idx)
        {
            if (_items.Length == 0 || idx < 0 || idx >= _items.Length || Width <= 8) return RectangleF.Empty;
            float pad = 3f;
            float gap = 3f;
            float totalW = Width - pad * 2f - gap * (_items.Length - 1);
            float w = Math.Max(16f, totalW / _items.Length);
            float x = pad + idx * (w + gap);
            return new RectangleF(x, pad, w, Math.Max(12f, Height - pad * 2f));
        }

        int HitTestSlot(int x)
        {
            if (_items.Length == 0 || Width <= 8) return -1;
            for (int i = 0; i < _items.Length; i++)
            {
                var r = GetSlotRect(i);
                if (x >= r.Left - 2f && x <= r.Right + 2f) return i;
            }
            return -1;
        }

        void KickSpring()
        {
            if (!UiTheme.AnimationsEnabled || !IsHandleCreated)
            {
                var tgt = GetSlotRect(_selectedIndex);
                if (tgt.Width > 1f) { _pillX = tgt.X; _pillW = tgt.Width; }
                _pillVx = 0f; _pillVw = 0f; _pressT = _pressIndex >= 0 ? 1f : 0f;
                Invalidate();
                return;
            }
            FluidMotion.Run(this, dt => {
                if (IsDisposed) return false;
                bool keep = false;
                var tgt = GetSlotRect(_selectedIndex);
                if (tgt.Width > 1f)
                {
                    if (!_pillInitialized) { _pillX = tgt.X; _pillW = tgt.Width; _pillInitialized = true; }
                    else
                    {
                        bool mx = FluidMotion.StepSpring(ref _pillX, ref _pillVx, tgt.X, 340f, 25f, dt, 0.35f, 1.5f);
                        bool mw = FluidMotion.StepSpring(ref _pillW, ref _pillVw, tgt.Width, 340f, 25f, dt, 0.35f, 1.5f);
                        keep |= (mx || mw);
                    }
                }
                bool mp = FluidMotion.StepEase(ref _pressT, _pressIndex >= 0 ? 1f : 0f, 28f, dt, 0.02f);
                keep |= mp;
                Invalidate();
                return keep;
            });
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (_selectedIndex >= 0)
            {
                var tgt = GetSlotRect(_selectedIndex);
                if (tgt.Width > 1f) { _pillX = tgt.X; _pillW = tgt.Width; _pillVx = 0f; _pillVw = 0f; _pillInitialized = true; }
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int hit = HitTestSlot(e.X);
            if (hit != _hoverIndex)
            {
                _hoverIndex = hit;
                Cursor = (hit >= 0 && _items[hit].Enabled) ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
            if (_tip != null && hit != _lastTipIdx)
            {
                _lastTipIdx = hit;
                string txt = (hit >= 0 && hit < _items.Length) ? _items[hit].Tooltip : "";
                try { _tip.SetToolTip(this, txt); } catch { }
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hoverIndex = -1;
            _pressIndex = -1;
            _lastTipIdx = -2;
            KickSpring();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            int hit = HitTestSlot(e.X);
            if (hit >= 0 && hit < _items.Length)
            {
                _pressIndex = hit;
                KickSpring();
                if (ItemClicked != null) ItemClicked(hit);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_pressIndex >= 0) { _pressIndex = -1; KickSpring(); }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) FluidMotion.Cancel(this);
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color pbg = (Parent is CardPanel) ? ((CardPanel)Parent).CardBack : (Parent != null ? Parent.BackColor : UiTheme.Card);
            g.Clear(pbg);
            if (Width < 16 || Height < 12) return;

            int rad = UiTheme.S(9);
            var trackRect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var gp = UiTheme.RoundRect(trackRect, rad))
            using (var br = new SolidBrush(Color.FromArgb(Math.Max(140, UiTheme.ControlAlpha), UiTheme.Bg)))
            using (var pen = new Pen(UiTheme.Border, 1f))
            {
                g.FillPath(br, gp);
                g.DrawPath(pen, gp);
            }

            // 1. 悬停格微光底色
            if (_hoverIndex >= 0 && _hoverIndex < _items.Length && _hoverIndex != _selectedIndex && _items[_hoverIndex].Enabled)
            {
                var hr = GetSlotRect(_hoverIndex);
                using (var hp = UiTheme.RoundRect(hr, Math.Max(4f, rad - 2f)))
                using (var br = new SolidBrush(Color.FromArgb(46, UiTheme.Card2)))
                    g.FillPath(br, hp);
            }

            // 2. 物理弹簧滑行发光胶囊
            if (_selectedIndex >= 0 && _selectedIndex < _items.Length && _pillW > 4f)
            {
                var selItem = _items[_selectedIndex];
                Color ac = selItem.Accent.IsEmpty ? UiTheme.Accent : selItem.Accent;
                Color acSoft = selItem.AccentSoft.IsEmpty ? UiTheme.AccentSoft : selItem.AccentSoft;
                float py = 3f + _pressT * 0.9f;
                float ph = Math.Max(10f, Height - py * 2f);
                float px = Math.Max(2f, Math.Min(Width - 2f - _pillW, _pillX));
                var pillRect = new RectangleF(px, py, _pillW, ph);
                using (var pp = UiTheme.RoundRect(pillRect, Math.Max(4f, rad - 2f)))
                using (var lg = new LinearGradientBrush(pillRect,
                    Color.FromArgb(245, UiTheme.Blend(acSoft, ac, 0.22f)),
                    Color.FromArgb(235, acSoft), LinearGradientMode.Vertical))
                using (var pen = new Pen(ac, 1.5f))
                {
                    g.FillPath(lg, pp);
                    g.DrawPath(pen, pp);
                }
                // 胶囊顶部高光细线
                using (var hi = new Pen(Color.FromArgb(120, ac), 1f))
                    g.DrawLine(hi, px + 8f, py + 1.2f, px + _pillW - 8f, py + 1.2f);
            }

            // 3. 逐项绘制文字
            for (int i = 0; i < _items.Length; i++)
            {
                var it = _items[i];
                var r = GetSlotRect(i);
                var ir = new Rectangle((int)Math.Round(r.X), (int)Math.Round(r.Y), (int)Math.Round(r.Width), (int)Math.Round(r.Height));
                Color ac = it.Accent.IsEmpty ? UiTheme.Accent : it.Accent;
                Color fg;
                if (i == _selectedIndex) fg = ac;
                else if (!it.Enabled) fg = Color.FromArgb(68, 82, 106);
                else if (i == _hoverIndex) fg = UiTheme.Text;
                else fg = UiTheme.Muted;

                TextRenderer.DrawText(g, it.Text, UiTheme.FontPillBold, ir, fg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            }
        }
    }

    /// <summary>
    /// 灵动岛式悬浮微光胶囊通知条（物理弹簧下滑入场 + 极细流光倒计时条 + 到期自动隐藏归 0% CPU）。
    /// </summary>
    public class FluidToastPill : Control
    {
        string _text = "";
        Color _accent = UiTheme.Accent;
        float _slideT = 0f;
        float _slideVel = 0f;
        float _progress = 1f;
        float _lifeMs = 0f;
        float _durationMs = 2400f;
        bool _showing = false;

        public FluidToastPill()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Visible = false;
            Cursor = Cursors.Hand;
            Click += (s, e) => Dismiss();
        }

        public void ShowToast(string text, Color accent, int durationMs)
        {
            if (string.IsNullOrWhiteSpace(text) || Parent == null || Parent.IsDisposed) return;
            _text = text.Trim();
            _accent = accent;
            _durationMs = Math.Max(900f, durationMs);
            _lifeMs = 0f;
            _progress = 1f;
            _showing = true;

            Size sz = TextRenderer.MeasureText(_text, UiTheme.FontToast, new Size(Math.Max(220, Parent.ClientSize.Width - UiTheme.S(80)), int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            int w = Math.Min(Math.Max(UiTheme.S(160), sz.Width + UiTheme.S(46)), Math.Max(UiTheme.S(220), Parent.ClientSize.Width - UiTheme.S(40)));
            int h = Math.Max(UiTheme.S(34), sz.Height + UiTheme.S(14));
            Size = new Size(w, h);
            BringToFront();

            if (!UiTheme.AnimationsEnabled || !IsHandleCreated)
            {
                _slideT = 1f; _slideVel = 0f;
                UpdatePosition();
                Visible = true;
                Invalidate();
            }
            else
            {
                Visible = true;
            }

            FluidMotion.Run(this, dt => {
                if (IsDisposed || Parent == null || Parent.IsDisposed) return false;
                if (_showing)
                {
                    _lifeMs += dt * 1000f;
                    _progress = Math.Max(0f, 1f - (_lifeMs / _durationMs));
                    if (_lifeMs >= _durationMs) _showing = false;
                }
                float target = _showing ? 1f : 0f;
                bool moving = FluidMotion.StepSpring(ref _slideT, ref _slideVel, target, 300f, 24f, dt, 0.008f, 0.02f);
                UpdatePosition();
                Invalidate();
                if (!_showing && !moving)
                {
                    Visible = false;
                    return false;
                }
                return true;
            });
        }

        public void Dismiss()
        {
            _showing = false;
        }

        public void UpdatePosition()
        {
            if (Parent == null || Parent.IsDisposed) return;
            int x = (Parent.ClientSize.Width - Width) / 2;
            int hideY = -Height - UiTheme.S(12);
            int showY = UiTheme.S(10);
            int y = (int)Math.Round(hideY + (showY - hideY) * _slideT);
            if (Left != x || Top != y) Location = new Point(x, y);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) FluidMotion.Cancel(this);
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : UiTheme.Bg);
            if (Width < 16 || Height < 12) return;

            var r = new RectangleF(1f, 1f, Width - 2.5f, Height - 2.5f);
            float rad = (Height - 2.5f) * 0.5f;
            using (var gp = UiTheme.RoundRect(r, rad))
            using (var br = new SolidBrush(Color.FromArgb(242, UiTheme.Blend(UiTheme.Side, _accent, 0.12f))))
            using (var pen = new Pen(Color.FromArgb(190, _accent), 1.3f))
            {
                g.FillPath(br, gp);
                g.DrawPath(pen, gp);

                // 底部极细倒计时流光条
                if (_progress > 0.01f)
                {
                    var oldClip = g.Clip;
                    g.SetClip(gp, CombineMode.Intersect);
                    float barW = (Width - UiTheme.Sf(28f)) * _progress;
                    using (var bbr = new SolidBrush(Color.FromArgb(180, _accent)))
                        g.FillRectangle(bbr, UiTheme.Sf(14f), Height - UiTheme.Sf(3.5f), barW, UiTheme.Sf(2.2f));
                    g.Clip = oldClip;
                }
            }

            // 左侧状态光点
            float dotSz = UiTheme.Sf(8f);
            float dotX = UiTheme.Sf(14f);
            float dotY = (Height - dotSz) * 0.5f;
            using (var glow = new SolidBrush(Color.FromArgb(75, _accent)))
                g.FillEllipse(glow, dotX - 2.5f, dotY - 2.5f, dotSz + 5f, dotSz + 5f);
            using (var br = new SolidBrush(_accent))
                g.FillEllipse(br, dotX, dotY, dotSz, dotSz);

            int textX = (int)Math.Round(dotX + dotSz + UiTheme.Sf(10f));
            var tr = new Rectangle(textX, 0, Math.Max(20, Width - textX - UiTheme.S(14)), Height - 1);
            TextRenderer.DrawText(g, _text, UiTheme.FontToast, tr, UiTheme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }
    }

    /// <summary>
    /// 圆角主题色卡按钮（用于独立「外观」页实时换肤）。
    /// </summary>
    public class ThemeSwatchButton : Control
    {
        public Color SwatchColor = UiTheme.Accent;
        public string SwatchName = "";
        public bool IsSelected = false;
        bool _hover = false;

        public ThemeSwatchButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Size = new Size(108, 44);
            Cursor = Cursors.Hand;
            MouseEnter += (s, e) => { _hover = true; Invalidate(); };
            MouseLeave += (s, e) => { _hover = false; Invalidate(); };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : UiTheme.Card);

            int ctlAlpha = Math.Max(90, Math.Min(255, UiTheme.ControlAlpha));
            int bdAlpha = Math.Max(0, Math.Min(255, UiTheme.BorderAlpha));
            var r = new Rectangle(1, 1, Width - 3, Height - 3);
            Color bg = IsSelected ? Color.FromArgb(Math.Min(255, ctlAlpha + 25), UiTheme.Blend(UiTheme.Bg, SwatchColor, 0.24f))
                                  : (_hover ? Color.FromArgb(ctlAlpha, UiTheme.Card2) : Color.FromArgb(ctlAlpha, UiTheme.Bg));
            Color bd = IsSelected ? SwatchColor : (_hover ? UiTheme.Blend(UiTheme.BorderBase, SwatchColor, 0.5f) : Color.FromArgb(bdAlpha, UiTheme.Border));
            using (var gp = UiTheme.RoundRect(r, 9))
            using (var br = new SolidBrush(bg))
            {
                g.FillPath(br, gp);
                if (IsSelected || bdAlpha > 0)
                {
                    using (var pen = new Pen(bd, IsSelected ? 1.8f : 1f))
                        g.DrawPath(pen, gp);
                }
            }

            int dotD = UiTheme.S(15);
            int dotX = UiTheme.S(10);
            int dotY = (Height - dotD) / 2;
            using (var br = new SolidBrush(SwatchColor))
                g.FillEllipse(br, dotX, dotY, dotD, dotD);
            if (IsSelected)
            {
                using (var pen = new Pen(Color.White, 1.5f))
                    g.DrawEllipse(pen, dotX, dotY, dotD, dotD);
            }
            int txtX = dotX + dotD + UiTheme.S(7);
            using (var f = new Font("Microsoft YaHei UI", 8.5f, IsSelected ? FontStyle.Bold : FontStyle.Regular))
            {
                TextRenderer.DrawText(g, SwatchName, f, new Rectangle(txtX, 0, Math.Max(20, Width - txtX - UiTheme.S(4)), Height),
                    IsSelected ? SwatchColor : UiTheme.Text,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }
    }

    /// <summary>
    /// 自绘无边框窗口控制按钮（最小化 / 最大化还原 / 关闭，矢量线条抗锯齿绘制，零字体错位）。
    /// </summary>
    public class WindowCaptionButton : Control
    {
        public int ButtonKind = 0; // 0 = Minimize, 1 = Max/Restore, 2 = Close
        public bool IsMaximized = false;
        bool _hover = false;

        public WindowCaptionButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Size = new Size(44, 32);
            Cursor = Cursors.Hand;
            MouseEnter += (s, e) => { _hover = true; Invalidate(); };
            MouseLeave += (s, e) => { _hover = false; Invalidate(); };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color bg = _hover
                ? (ButtonKind == 2 ? Color.FromArgb(210, 48, 56) : UiTheme.Card2)
                : (Parent != null ? Parent.BackColor : UiTheme.Side);
            g.Clear(bg);

            Color fg = _hover ? Color.White : UiTheme.Muted;
            int cx = Width / 2;
            int cy = Height / 2;
            int r = UiTheme.S(5);

            using (var pen = new Pen(fg, UiTheme.Sf(1.35f)))
            {
                if (ButtonKind == 0)
                {
                    g.DrawLine(pen, cx - r, cy + 1, cx + r, cy + 1);
                }
                else if (ButtonKind == 1)
                {
                    if (IsMaximized)
                    {
                        int d = UiTheme.S(8), o = UiTheme.S(2);
                        g.DrawRectangle(pen, cx - r, cy - r + o, d, d);
                        g.DrawLine(pen, cx - r + o, cy - r, cx - r + o + d, cy - r);
                        g.DrawLine(pen, cx - r + o + d, cy - r, cx - r + o + d, cy - r + d);
                    }
                    else
                    {
                        g.DrawRectangle(pen, cx - r, cy - r, r * 2, r * 2);
                    }
                }
                else
                {
                    g.DrawLine(pen, cx - r, cy - r, cx + r, cy + r);
                    g.DrawLine(pen, cx + r, cy - r, cx - r, cy + r);
                }
            }
        }
    }

    /// <summary>新机首次启动强制验证结果载体</summary>
    public class HardwareGateCheckResult
    {
        public bool Passed;
        public bool HasWirelessDonglePlugged;
        public string DeviceHash = "";
        public string Headline = "";
        public string ReportText = "";
    }

    /// <summary>
    /// 新机首次点开驱动 / 新设备接入强制原厂硬件验证门槛弹窗（无跳过按钮；未通过绝不允许进入驱动）。
    /// </summary>
    public class HardwareGateDialog : Form
    {
        readonly Func<HardwareGateCheckResult> _verifyFn;
        readonly bool _zh;
        readonly string _appName;
        readonly string _modelName;
        readonly string _disclaimer;
        readonly bool _isNewDeviceSwap;
        Label _lblBadge, _lblHint;
        TextBox _txtReport;
        Button _btnVerify, _btnEnter, _btnExit;
        Timer _fadeTimer;
        bool _busy;
        public string VerifiedDeviceHash { get; private set; }

        public HardwareGateDialog(
            string appName,
            string modelName,
            string wiredPidHint,
            string disclaimer,
            bool zh,
            bool isNewDeviceSwap,
            string iconResName,
            Func<HardwareGateCheckResult> verifyFn)
        {
            _appName = appName;
            _modelName = modelName;
            _disclaimer = disclaimer;
            _zh = zh;
            _isNewDeviceSwap = isNewDeviceSwap;
            _verifyFn = verifyFn;

            float sc = Math.Max(1.0f, UiTheme.QueryWindowDpiScale(this));
            UiTheme.DpiScale = sc;
            AutoScaleMode = AutoScaleMode.None;
            Text = zh ? (appName + " · 新机原厂正品硬件安全验证") : (appName + " · Genuine Hardware Verification Gate");
            try { var ic = Icon.ExtractAssociatedIcon(Application.ExecutablePath); if (ic != null) Icon = ic; } catch { }
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = UiTheme.Bg;
            ForeColor = UiTheme.Text;
            Font = new Font("Microsoft YaHei UI", 9.0f);
            ClientSize = new Size(UiTheme.S(640), UiTheme.S(500));
            DoubleBuffered = true;

            int pad = UiTheme.S(20);
            int w = ClientSize.Width - pad * 2;
            int y = UiTheme.S(16);

            PictureBox pb = null;
            try
            {
                using (var s = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream(iconResName))
                    if (s != null)
                        pb = new PictureBox { Image = Image.FromStream(s), SizeMode = PictureBoxSizeMode.Zoom, Bounds = new Rectangle(pad, y, UiTheme.S(46), UiTheme.S(46)), BackColor = Color.Transparent };
            }
            catch { }
            int tx = pad + (pb != null ? UiTheme.S(56) : 0);
            if (pb != null) Controls.Add(pb);

            var lblTitle = new Label
            {
                Text = isNewDeviceSwap
                    ? (zh ? "检测到新接入鼠标 · 强制原厂硬件安全验证" : "New Mouse Detected · Mandatory Genuine Hardware Check")
                    : (zh ? "首次启动驱动 · 强制原厂硬件安全验证" : "First Launch · Mandatory Genuine Hardware Verification"),
                Bounds = new Rectangle(tx, y, ClientSize.Width - tx - pad, UiTheme.S(26)),
                ForeColor = UiTheme.Text,
                Font = new Font("Microsoft YaHei UI", 11.4f, FontStyle.Bold)
            };
            var lblSub = new Label
            {
                Text = zh
                    ? string.Format("为保障硬件安全，首次使用或更换新鼠标进入 {0} 前必须通过 {1} 原厂硬件白名单校验（不支持跳过）。", appName, modelName)
                    : string.Format("Before entering {0} on first launch or with a new mouse, genuine {1} hardware verification is mandatory.", appName, modelName),
                Bounds = new Rectangle(tx, y + UiTheme.S(26), ClientSize.Width - tx - pad, UiTheme.S(34)),
                ForeColor = UiTheme.Muted,
                Font = new Font("Microsoft YaHei UI", 8.4f)
            };
            Controls.AddRange(new Control[] { lblTitle, lblSub });
            y += UiTheme.S(64);

            var lblNotice = new Label
            {
                Text = disclaimer,
                Bounds = new Rectangle(pad, y, w, UiTheme.S(54)),
                BackColor = UiTheme.WarnSoft,
                ForeColor = UiTheme.Warn,
                Padding = new Padding(UiTheme.S(10), UiTheme.S(6), UiTheme.S(10), UiTheme.S(6)),
                Font = new Font("Microsoft YaHei UI", 8.3f, FontStyle.Bold)
            };
            Controls.Add(lblNotice);
            y += UiTheme.S(64);

            _lblHint = new Label
            {
                Text = zh
                    ? string.Format("操作指引：请先彻底拔掉无线接收器，用 USB 数据线直连原厂正品 {0} ({1}) 并退出雷云，然后点击下方「立即验证」。", modelName, wiredPidHint)
                    : string.Format("Instructions: Unplug the wireless dongle, connect genuine {0} ({1}) via USB cable, close Synapse, then click Verify Now.", modelName, wiredPidHint),
                Bounds = new Rectangle(pad, y, w, UiTheme.S(36)),
                ForeColor = UiTheme.Cyan,
                Font = new Font("Microsoft YaHei UI", 8.6f, FontStyle.Bold)
            };
            Controls.Add(_lblHint);
            y += UiTheme.S(42);

            _lblBadge = new Label
            {
                Text = zh ? "● 等待验证：未通过原厂硬件校验前无法进入主界面" : "● Pending: Verification required before entering driver",
                Bounds = new Rectangle(pad, y, w, UiTheme.S(24)),
                ForeColor = UiTheme.Warn,
                Font = new Font("Microsoft YaHei UI", 9.0f, FontStyle.Bold)
            };
            Controls.Add(_lblBadge);
            y += UiTheme.S(28);

            int btnH = UiTheme.S(38);
            int txtH = Math.Max(UiTheme.S(150), ClientSize.Height - y - btnH - UiTheme.S(28));
            _txtReport = new TextBox
            {
                Bounds = new Rectangle(pad, y, w, txtH),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = UiTheme.Card,
                ForeColor = UiTheme.Text,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Consolas", 8.8f),
                Text = zh
                    ? "准备就绪。\r\n\r\n• 本次验证为 100% 只读硬件特征检查，不会写入任何数据；\r\n• 验证通过后将自动记住本台原厂鼠标指纹，后续日常使用（含无线模式）免重复插线验证；\r\n• 若更换未验证的新鼠标接入，将再次触发原厂验证保护。"
                    : "Ready.\r\n\r\n• 100% read-only hardware check.\r\n• Once verified, this genuine mouse fingerprint is remembered for daily wired/wireless use.\r\n• Connecting a different unverified mouse will trigger verification again."
            };
            UiTheme.ApplyDarkScrollbars(_txtReport);
            Controls.Add(_txtReport);

            int btnY = ClientSize.Height - btnH - UiTheme.S(16);
            int wExit = UiTheme.S(112);
            int wEnter = UiTheme.S(142);
            int wVerify = w - wExit - wEnter - UiTheme.S(20);

            _btnVerify = new Button
            {
                Text = zh ? "🔍 立即执行原厂硬件验证" : "🔍 Verify Genuine Hardware Now",
                Bounds = new Rectangle(pad, btnY, wVerify, btnH),
                FlatStyle = FlatStyle.Flat,
                BackColor = UiTheme.Accent,
                ForeColor = Color.FromArgb(6, 18, 22),
                Font = new Font("Microsoft YaHei UI", 9.3f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            _btnVerify.FlatAppearance.BorderSize = 0;
            _btnVerify.Click += (s, e) => RunVerification();

            _btnEnter = new Button
            {
                Text = zh ? "进入驱动 →" : "Enter Driver →",
                Bounds = new Rectangle(pad + wVerify + UiTheme.S(10), btnY, wEnter, btnH),
                FlatStyle = FlatStyle.Flat,
                BackColor = UiTheme.Card2,
                ForeColor = UiTheme.Dim,
                Font = new Font("Microsoft YaHei UI", 9.0f, FontStyle.Bold),
                Enabled = false,
                Cursor = Cursors.Hand
            };
            _btnEnter.FlatAppearance.BorderColor = UiTheme.Border;
            _btnEnter.FlatAppearance.BorderSize = 1;
            _btnEnter.Click += (s, e) => { DialogResult = DialogResult.OK; Close(); };

            _btnExit = new Button
            {
                Text = zh ? "退出程序" : "Exit",
                Bounds = new Rectangle(ClientSize.Width - pad - wExit, btnY, wExit, btnH),
                FlatStyle = FlatStyle.Flat,
                BackColor = UiTheme.ErrSoft,
                ForeColor = UiTheme.Err,
                Font = new Font("Microsoft YaHei UI", 8.9f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            _btnExit.FlatAppearance.BorderColor = UiTheme.Err;
            _btnExit.FlatAppearance.BorderSize = 1;
            _btnExit.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };

            Controls.AddRange(new Control[] { _btnVerify, _btnEnter, _btnExit });

            Shown += (s, e) => {
                UiTheme.ApplyDarkWindowFrame(this);
                if (UiTheme.AnimationsEnabled)
                {
                    Opacity = 0.0;
                    _fadeTimer = new Timer { Interval = 16 };
                    _fadeTimer.Tick += (ts, te) => {
                        if (Opacity >= 0.96) { Opacity = 1.0; _fadeTimer.Stop(); }
                        else Opacity = Math.Min(1.0, Opacity + 0.12);
                    };
                    _fadeTimer.Start();
                }
            };
        }

        void RunVerification()
        {
            if (_busy || _verifyFn == null) return;
            _busy = true;
            _btnVerify.Enabled = false;
            _lblBadge.ForeColor = UiTheme.Cyan;
            _lblBadge.Text = _zh ? "⏳ 正在执行原厂正品硬件白名单校验，请稍候..." : "⏳ Verifying genuine hardware whitelist...";
            _txtReport.Text = _zh ? "正在扫描 USB 有线直连设备并读取只读硬件指纹..." : "Scanning wired USB interface and reading hardware fingerprints...";
            Application.DoEvents();

            try
            {
                HardwareGateCheckResult r = _verifyFn();
                if (r == null)
                {
                    _lblBadge.ForeColor = UiTheme.Err;
                    _lblBadge.Text = _zh ? "⛔ 验证异常，请检查 USB 连接后重试" : "⛔ Verification error. Retry.";
                    return;
                }

                if (r.Passed && r.HasWirelessDonglePlugged)
                {
                    _lblBadge.ForeColor = UiTheme.Warn;
                    _lblBadge.Text = _zh ? "⚠ 检测到无线接收器仍在连接，请先拔掉无线接收器后再点验证！" : "⚠ Unplug wireless dongle first and click Verify again!";
                    _txtReport.Text = (_zh
                        ? "安全提示：虽然鼠标本体校验通过，但检测到无线接收器仍插在电脑上。\r\n为确保首次新机身份校验与后续刷机环境纯净，请先拔掉无线接收器后再次点击验证！\r\n\r\n"
                        : "Notice: Wireless dongle is still plugged in. Please unplug it and verify again.\r\n\r\n") + (r.ReportText ?? "");
                    return;
                }

                _txtReport.Text = r.ReportText ?? "";
                if (r.Passed)
                {
                    VerifiedDeviceHash = r.DeviceHash ?? "";
                    _lblBadge.ForeColor = UiTheme.Accent;
                    _lblBadge.Text = _zh
                        ? "✅ 原厂验证通过！日常用无线 8K 进驱动后拔线插回接收器即可自动秒连"
                        : "✅ Genuine hardware verified! Unplug USB & plug 8K dongle after entering for wireless.";
                    _btnEnter.Enabled = true;
                    _btnEnter.BackColor = UiTheme.AccentSoft;
                    _btnEnter.ForeColor = UiTheme.Accent;
                    _btnEnter.FlatAppearance.BorderColor = UiTheme.Accent;
                    _btnVerify.Text = _zh ? "✓ 验证已通过" : "✓ Verified";
                    var autoGo = new Timer { Interval = 650 };
                    autoGo.Tick += (ts, te) => { autoGo.Stop(); autoGo.Dispose(); if (!IsDisposed) { DialogResult = DialogResult.OK; Close(); } };
                    autoGo.Start();
                }
                else
                {
                    _lblBadge.ForeColor = UiTheme.Err;
                    _lblBadge.Text = string.IsNullOrEmpty(r.Headline)
                        ? (_zh ? "⛔ 原厂硬件验证未通过，拒绝进入驱动！" : "⛔ Hardware verification FAILED — access denied!")
                        : r.Headline;
                }
            }
            catch (Exception ex)
            {
                _lblBadge.ForeColor = UiTheme.Err;
                _lblBadge.Text = (_zh ? "⛔ 验证出错：" : "⛔ Error: ") + ex.Message;
            }
            finally
            {
                _busy = false;
                if (!IsDisposed && string.IsNullOrEmpty(VerifiedDeviceHash))
                    _btnVerify.Enabled = true;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _fadeTimer != null) { _fadeTimer.Stop(); _fadeTimer.Dispose(); _fadeTimer = null; }
            base.Dispose(disposing);
        }
    }
}
