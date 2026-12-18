using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using PlayState = MusicBeePlugin.Plugin.PlayState;

namespace MusicBeePlugin
{
    /// <summary>
    /// The floating lyric card. A layered, topmost, borderless window whose pixels we push
    /// with UpdateLayeredWindow. Everything (card, equaliser, text, progress) is drawn
    /// by GDI+ into one reusable ARGB canvas.
    /// </summary>
    internal sealed class OverlayForm : Form
    {
        // 96-dpi base metrics. LayoutCard scales them by _k (screen DPI / 96) so the card keeps
        // the same physical size on a 4K display with scaling (125%-200%).
        private const int BaseMinW = 280;      // pill width follows the text width, clamped
        private const int BaseMaxW = 800;
        private const int BasePadX = 28;
        private const int BasePadTop = 12;
        private const int BasePadBottom = 10;
        private const int BaseHeaderH = 16;
        private const int BaseGapHeader = 6;
        private const int BaseGapMain = 2;
        private const int BaseGapNext = 6;
        private const int BaseProgressH = 2;

        private float _k = 1f;                 // display scale: _g.DpiY / 96
        private float _padX = BasePadX, _padTop = BasePadTop, _padBottom = BasePadBottom;
        private float _headerH = BaseHeaderH, _gapHeader = BaseGapHeader, _gapMain = BaseGapMain, _gapNext = BaseGapNext, _progressH = BaseProgressH;
        private float _maxContentW = BaseMaxW - 2 * BasePadX;
        private int _minW = BaseMinW, _maxW = BaseMaxW;

        private readonly Plugin _plugin;
        private readonly Settings _s;
        private readonly Timer _timer = new Timer { Interval = 15 };
        private readonly Stopwatch _clock = Stopwatch.StartNew();

        private Bitmap _canvas;
        private Graphics _g;
        private int _w = 360, _h = 120;
        private int _songWidth = 360;
        private int _headerTop, _mainTop, _nextTop, _progressTop;
        private int _mainRowH, _subRowH;

        private string _family;
        private Font _mainFont, _subFont, _smallFont;

        private sealed class Shape
        {
            public string Text;
            public GraphicsPath Path;
            public RectangleF Ink;
        }
        private Shape _mainShape, _nextShape, _headerShape;

        // playback / lyrics state
        private string _url = "";
        private LyricsDoc _doc;
        private string _titleLine = "";
        private string _curText = "", _nextText = "";
        private double _progress;
        private int _lastIdx = -1;
        private long _lineAnimStart = -10000;
        private bool _reload = true;
        private float _songProgress;
        private bool _playing;

        // interaction state
        private ContextMenuStrip _menu;
        private NotifyIcon _tray;
        private ContextMenuStrip _trayMenu;
        private ToolStripMenuItem _trayUnlock, _trayShow;
        private Icon _trayIconNormal, _trayIconLock;
        private bool _posDirty;
        private bool _widthSeeded;
        private long _lastMove;
        private bool _loaded;

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }
        private const int WM_MOVING = 0x0216;

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            // The ctor runs before the window handle exists, so clamp again here.
            ClampToScreen();
            ApplyLock();
        }

        public OverlayForm(Plugin plugin)
        {
            _plugin = plugin;
            _s = plugin.Settings;

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            Text = "Lume Lyrics";
            BackColor = Color.Black;

            RebuildFonts();
            LayoutCard();
            PlaceInitial();

            _loaded = true;
            ApplyLock();

            _timer.Tick += OnTick;
            _timer.Start();
        }

        // ------------------------------------------------------------------ setup

        private static string PickFamily(string preferred, string fallback)
        {
            try
            {
                using (var f = new FontFamily(preferred)) return preferred;
            }
            catch
            {
                return fallback;
            }
        }

        private void RebuildFonts()
        {
            if (_family == null) _family = PickFamily("Microsoft YaHei UI", "Microsoft YaHei");
            if (_mainFont != null) { _mainFont.Dispose(); _subFont.Dispose(); _smallFont.Dispose(); }
            _mainFont = new Font(_family, _s.FontSize, FontStyle.Bold, GraphicsUnit.Point);
            _subFont = new Font(_family, Math.Max(9f, _s.FontSize * 0.62f), FontStyle.Regular, GraphicsUnit.Point);
            _smallFont = new Font(_family, 10f, FontStyle.Regular, GraphicsUnit.Point);
        }

        private void EnsureCanvas(int w, int h)
        {
            if (_canvas != null && _canvas.Width == w && _canvas.Height == h) return;
            if (_g != null) _g.Dispose();
            if (_canvas != null) _canvas.Dispose();
            _canvas = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            _g = Graphics.FromImage(_canvas);
            _g.SmoothingMode = SmoothingMode.AntiAlias;
            _g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        }

        private void LayoutCard()
        {
            if (_g == null) EnsureCanvas(_w, _h);      // need a graphics to read its DPI
            _k = _g.DpiY / 96f;
            _padX = BasePadX * _k;
            _padTop = BasePadTop * _k;
            _padBottom = BasePadBottom * _k;
            _headerH = BaseHeaderH * _k;
            _gapHeader = BaseGapHeader * _k;
            _gapMain = BaseGapMain * _k;
            _gapNext = BaseGapNext * _k;
            _progressH = Math.Max(2f, BaseProgressH * _k);
            _minW = (int)Math.Round(BaseMinW * _k);
            _maxW = (int)Math.Round(BaseMaxW * _k);
            _maxContentW = _maxW - 2f * _padX;

            // Row heights must use the same DPI as the glyph em in MakeShape (font.SizeInPoints * _g.DpiY / 72).
            _mainRowH = (int)Math.Ceiling(_mainFont.GetHeight(_g.DpiY));
            _subRowH = (int)Math.Ceiling(_subFont.GetHeight(_g.DpiY));

            float y = _padTop;
            _headerTop = (int)Math.Round(y);
            if (_s.ShowHeader) y += _headerH + _gapHeader;
            _mainTop = (int)Math.Round(y);
            y += _mainRowH + _gapMain;
            _nextTop = (int)Math.Round(y);
            if (_s.ShowNext) y += _subRowH;
            _progressTop = (int)Math.Round(y + _gapNext);
            if (_s.ShowProgress) y = _progressTop + _progressH;
            _h = (int)Math.Ceiling(y + _padBottom);

            EnsureCanvas(_w, _h);
            if (Width != _w || Height != _h) Size = new Size(_w, _h);
        }

        private void PlaceInitial()
        {
            var wa = Screen.PrimaryScreen.WorkingArea;
            if (_s.PosX == int.MinValue || _s.PosY == int.MinValue ||
                !IsOnAnyScreen(_s.PosX, _s.PosY))
            {
                _s.PosX = wa.Left + (wa.Width - _w) / 2;
                _s.PosY = wa.Bottom - _h - (int)Math.Round(96 * _k);
            }
            Location = new Point(_s.PosX, _s.PosY);
            ClampToScreen();
            _s.PosX = Left;
            _s.PosY = Top;
        }

        /// <summary>Keep the card inside a screen working area: never under the taskbar, never off the left/right edges.</summary>
        private void ClampToScreen()
        {
            if (!IsHandleCreated) return;
            int w = Width, h = Height;
            var wa = Screen.FromRectangle(new Rectangle(Left, Top, w, h)).WorkingArea;
            int x = Left, y = Top;
            if (x + w > wa.Right) x = wa.Right - w;
            if (x < wa.Left) x = wa.Left;
            if (y + h > wa.Bottom) y = wa.Bottom - h;
            if (y < wa.Top) y = wa.Top;
            if (x != Left || y != Top) Location = new Point(x, y);
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == WM_MOVING && m.LParam != IntPtr.Zero)
            {
                var r = (RECT)Marshal.PtrToStructure(m.LParam, typeof(RECT));
                int w = r.Right - r.Left, h = r.Bottom - r.Top;
                var wa = Screen.FromRectangle(new Rectangle(r.Left, r.Top, w, h)).WorkingArea;
                bool moved = false;
                if (r.Right > wa.Right) { r.Left = wa.Right - w; r.Right = wa.Right; moved = true; }
                if (r.Left < wa.Left) { r.Left = wa.Left; r.Right = wa.Left + w; moved = true; }
                if (r.Bottom > wa.Bottom) { r.Top = wa.Bottom - h; r.Bottom = wa.Bottom; moved = true; }
                if (r.Top < wa.Top) { r.Top = wa.Top; r.Bottom = wa.Top + h; moved = true; }
                if (moved)
                {
                    Marshal.StructureToPtr(r, m.LParam, false);
                    m.Result = (IntPtr)1; // accept the clamped rectangle
                }
            }
        }

        private bool IsOnAnyScreen(int x, int y)
        {
            var r = new Rectangle(x, y, _w, _h);
            foreach (var sc in Screen.AllScreens)
                if (sc.WorkingArea.IntersectsWith(r)) return true;
            return false;
        }

        private void ApplyLock()
        {
            // 锁定 = 鼠标穿透（WS_EX_TRANSPARENT）：歌词条照常绘制、置顶，但点击、滚轮与右键都落到下面的窗口。
            // 解锁走锁定期间出现的托盘图标（单击或右键“解锁位置”），或 MusicBee 菜单 View → Lume Lyrics 解锁。
            if (!IsHandleCreated) return;
            Native.SetClickThrough(Handle, _s.Locked);
            Plugin.Log("ApplyLock locked=" + _s.Locked + " ex=0x" + Native.GetExStyle(Handle).ToString("X"));
            SyncTray();
        }

        // ------------------------------------------------------------------ text shapes

        private Shape MakeShape(string text, Font font, float maxWidth)
        {
            if (string.IsNullOrEmpty(text)) return null;
            float em = font.SizeInPoints * _g.DpiY / 72f;
            for (int i = 0; i < 4; i++)
            {
                var path = new GraphicsPath(FillMode.Winding);
                path.AddString(text, font.FontFamily, (int)font.Style, em,
                    new RectangleF(0, 0, 4000, 1200), StringFormat.GenericTypographic);
                var b = path.GetBounds();
                if (b.Width <= maxWidth || i == 3)
                    return new Shape { Text = text, Path = path, Ink = b };
                path.Dispose();
                em *= (maxWidth / Math.Max(1f, b.Width)) * 0.98f;
            }
            return null;
        }

        // ------------------------------------------------------------------ settings API

        public void InvalidateLyrics()
        {
            _reload = true;
        }

        public void ApplySettings()
        {
            RebuildFonts();
            LayoutCard();
            _lastIdx = -1;
            ReleaseShape(ref _mainShape);
            ReleaseShape(ref _nextShape);
            ReleaseShape(ref _headerShape);
            _songWidth = ComputeSongWidth();
            UpdateWidth();
            ClampToScreen();
            ApplyLock();
        }

        private static void ReleaseShape(ref Shape s)
        {
            if (s != null && s.Path != null) s.Path.Dispose();
            s = null;
        }

        public void ToggleHidden()
        {
            SetHidden(!_s.Hidden);
        }

        public void SetHidden(bool hidden)
        {
            _s.Hidden = hidden;
            _plugin.SaveSettings();
            if (!hidden) Show();
            SyncTray();
        }

        // Tray icon shows in two states: lyrics hidden, or position locked (mouse click-through).
        // Left click restores: hidden -> shown, locked -> unlocked. The menu spells both out.
        private void SyncTray()
        {
            bool hidden = _s.Hidden, locked = _s.Locked;
            bool want = hidden || locked;
            if (want && _tray == null) EnsureTray();
            if (_tray == null) return;

            if (_trayUnlock != null && _trayUnlock.Visible != locked) _trayUnlock.Visible = locked;
            if (_trayShow != null && _trayShow.Visible != hidden) _trayShow.Visible = hidden;
            string tip = hidden
                ? "Lume Lyrics · 歌词已隐藏（单击显示）"
                : "Lume Lyrics · 已锁定，鼠标穿透（单击解锁）";
            if (_tray.Text != tip) _tray.Text = tip;
            var icon = locked && !hidden ? _trayIconLock : _trayIconNormal;
            if (icon != null && !ReferenceEquals(_tray.Icon, icon)) _tray.Icon = icon;
            if (_tray.Visible != want) _tray.Visible = want;
        }

        private void EnsureTray()
        {
            if (_tray != null) return;
            var menu = new ContextMenuStrip();
            var unlock = new ToolStripMenuItem("解锁位置（关闭鼠标穿透）");
            unlock.Click += (s, e) => SetLocked(false);
            var show = new ToolStripMenuItem("显示歌词");
            show.Click += (s, e) => SetHidden(false);
            var setting = new ToolStripMenuItem("设置…");
            setting.Click += (s, e) => OpenSettingsDialog();
            menu.Items.Add(unlock);
            menu.Items.Add(show);
            menu.Items.Add(setting);
            _trayMenu = menu;
            _trayUnlock = unlock;
            _trayShow = show;

            _trayIconNormal = MakeTrayIcon(Color.FromArgb(77, 107, 254), Color.FromArgb(58, 197, 255));
            _trayIconLock = MakeTrayIcon(Color.FromArgb(255, 186, 96), Color.FromArgb(255, 132, 92));
            _tray = new NotifyIcon
            {
                Icon = _trayIconNormal,
                Text = "Lume Lyrics",
                ContextMenuStrip = menu,
                Visible = false
            };
            _tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) TrayActivate(); };
        }

        private void TrayActivate()
        {
            if (_s.Hidden) SetHidden(false);
            else if (_s.Locked) SetLocked(false);
        }

        private static Icon MakeTrayIcon(Color c1, Color c2)
        {
            using (var bmp = new Bitmap(16, 16))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    using (var b = new LinearGradientBrush(new Rectangle(0, 0, 16, 16), c1, c2, 45f))
                        g.FillEllipse(b, 1, 1, 14, 14);
                    using (var w = new SolidBrush(Color.White))
                        g.FillEllipse(w, 5.5f, 5.5f, 5f, 5f);
                }
                return Icon.FromHandle(bmp.GetHicon());
            }
        }

        public void SetLocked(bool locked)
        {
            bool was = _s.Locked;
            _s.Locked = locked;
            ApplyLock();
            _plugin.SaveSettings();
            if (locked && !was && _tray != null && _tray.Visible)
            {
                try
                {
                    _tray.ShowBalloonTip(2600, "Lume Lyrics 已锁定（鼠标穿透）",
                        "歌词条不再拦鼠标。解锁：右键托盘图标选“解锁位置”，或 MusicBee 菜单 View → Lume Lyrics 解锁。", ToolTipIcon.None);
                }
                catch { }
            }
        }

        public void OpenSettingsDialog()
        {
            using (var f = new SettingsForm(_s))
            {
                var res = Visible ? f.ShowDialog(this) : f.ShowDialog();
                if (res == DialogResult.OK)
                {
                    ApplySettings();
                    _plugin.SaveSettings();
                }
            }
        }

        // ------------------------------------------------------------------ timer

        private int _errCount;
        private int _pushErrCount;

        private void OnTick(object sender, EventArgs e)
        {
            try
            {
                TickCore();
            }
            catch (Exception ex)
            {
                if (_errCount++ < 6) Plugin.Log("OnTick: " + ex);
            }
        }

        private void TickCore()
        {
            if (!IsHandleCreated) return;
            SyncTray();
            long now = _clock.ElapsedMilliseconds;
            var api = _plugin.Api;

            PlayState ps = PlayState.Stopped;
            try { ps = api.Player_GetPlayState(); } catch { }
            _playing = ps == PlayState.Playing;

            bool shouldHide = _s.Hidden
                              || (ps == PlayState.Stopped && _s.HideOnStop)
                              || (ps == PlayState.Paused && _s.HideOnPause);
            if (shouldHide)
            {
                if (Visible) Hide();
                return;
            }
            if (!Visible) Show();

            string url = "";
            try { url = api.NowPlaying_GetFileUrl() ?? ""; } catch { }
            if (_reload || url != _url) Reload(url, now);

            int pos = 0, dur = 0;
            try { pos = api.Player_GetPosition(); dur = api.NowPlaying_GetDuration(); } catch { }
            _songProgress = dur > 0 ? Math.Max(0f, Math.Min(1f, (float)pos / dur)) : 0f;

            if (_doc != null)
            {
                double p;
                int idx = _doc.Locate(pos, out p);
                if (idx != _lastIdx)
                {
                    _lastIdx = idx;
                    _lineAnimStart = now;
                    var en = _doc.Entries[idx];
                    _curText = en.Text ?? "";
                    if (!string.IsNullOrEmpty(en.Trans)) _nextText = en.Trans;
                    else if (_s.ShowNext && idx + 1 < _doc.Entries.Count) _nextText = _doc.Entries[idx + 1].Text;
                    else _nextText = "";

                    ReleaseShape(ref _mainShape);
                    ReleaseShape(ref _nextShape);
                    _mainShape = MakeShape(_curText, _mainFont, _maxContentW);
                    if (!string.IsNullOrEmpty(_nextText))
                        _nextShape = MakeShape(_nextText, _subFont, _maxContentW);
                }
                _progress = p;
            }
            else
            {
                if (_curText != _titleLine || _mainShape == null)
                {
                    _curText = _titleLine;
                    _nextText = "";
                    _progress = 0;
                    _lineAnimStart = now;
                    ReleaseShape(ref _mainShape);
                    ReleaseShape(ref _nextShape);
                    _mainShape = MakeShape(_curText, _mainFont, _maxContentW);
                }
            }

            if (_s.ShowHeader)
            {
                if (string.IsNullOrEmpty(_titleLine)) ReleaseShape(ref _headerShape);
                else if (_headerShape == null || _headerShape.Text != _titleLine)
                {
                    ReleaseShape(ref _headerShape);
                    _headerShape = MakeShape(_titleLine, _smallFont, _maxContentW - 26f * _k);
                }
            }

            UpdateWidth();
            Render(now);

            if (_posDirty && now - _lastMove > 700)
            {
                _posDirty = false;
                _plugin.SaveSettings();
            }
        }

        private void Reload(string url, long now)
        {
            _reload = false;
            _url = url ?? "";
            _doc = null;
            try { _doc = LyricsDoc.Parse(_plugin.Api.NowPlaying_GetLyrics()); } catch { }

            string title = SafeTag(Plugin.MetaDataType.TrackTitle);
            string artist = SafeTag(Plugin.MetaDataType.Artist);
            _titleLine = string.IsNullOrEmpty(artist) ? title : artist + " · " + title;
            _lastIdx = -1;
            _curText = "";
            ReleaseShape(ref _mainShape);
            ReleaseShape(ref _nextShape);
            ReleaseShape(ref _headerShape);
            _songWidth = ComputeSongWidth();
        }

        /// <summary>One width for the whole song: the widest line in the document. The pill does not
        /// resize on every line change (that kept pulling the eye); it only changes per track or settings.</summary>
        private int ComputeSongWidth()
        {
            float max = 0f;
            var fmt = StringFormat.GenericTypographic;
            if (_doc != null)
            {
                foreach (var e in _doc.Entries)
                {
                    if (!string.IsNullOrEmpty(e.Text))
                    {
                        var wMain = _g.MeasureString(e.Text, _mainFont, 10000, fmt).Width;
                        var wSub = _g.MeasureString(e.Text, _subFont, 10000, fmt).Width;
                        if (wMain > max) max = wMain;
                        if (wSub > max) max = wSub;
                    }
                    if (!string.IsNullOrEmpty(e.Trans))
                    {
                        var w = _g.MeasureString(e.Trans, _subFont, 10000, fmt).Width;
                        if (w > max) max = w;
                    }
                }
            }
            else if (!string.IsNullOrEmpty(_titleLine))
            {
                max = _g.MeasureString(_titleLine, _mainFont, 10000, fmt).Width;
            }
            if (_s.ShowHeader && !string.IsNullOrEmpty(_titleLine))
            {
                var w = _g.MeasureString(_titleLine, _smallFont, 10000, fmt).Width + 26f * _k;
                if (w > max) max = w;
            }
            if (max > _maxContentW) max = _maxContentW;
            int w2 = (int)Math.Ceiling(max + 2 * _padX + 4 * _k);
            if (w2 < _minW) w2 = _minW;
            if (w2 > _maxW) w2 = _maxW;
            return w2;
        }

        private string SafeTag(Plugin.MetaDataType t)
        {
            try { return _plugin.Api.NowPlaying_GetFileTag(t) ?? ""; } catch { return ""; }
        }

        /// <summary>Apply the per-song width (computed by ComputeSongWidth) around the same centre.</summary>
        private void UpdateWidth()
        {
            int want = _songWidth;
            if (want < _minW) want = _minW;
            if (want > _maxW) want = _maxW;
            if (want == _w) { _widthSeeded = true; return; }
            int centerX = Left + _w / 2;
            _w = want;
            EnsureCanvas(_w, _h);
            if (Width != _w || Height != _h) Size = new Size(_w, _h);
            // 第一次定宽（启动后歌词加载完）沿用已保存的位置；之后换曲、改字号才以中心为轴伸缩。
            if (_widthSeeded) Left = centerX - _w / 2;
            _widthSeeded = true;
            ClampToScreen();
        }

        // ------------------------------------------------------------------ painting

        private static float Ease(long elapsedMs, long durationMs)
        {
            if (elapsedMs <= 0) return 0f;
            if (elapsedMs >= durationMs) return 1f;
            float t = (float)elapsedMs / durationMs;
            float inv = 1f - t;
            return 1f - inv * inv * inv;
        }

        private static Color Fade(Color c, float a)
        {
            int alpha = (int)Math.Round(c.A * Math.Max(0f, Math.Min(1f, a)));
            return Color.FromArgb(Math.Max(0, Math.Min(255, alpha)), c.R, c.G, c.B);
        }

        private static GraphicsPath RoundRect(float x, float y, float w, float h, float r)
        {
            var p = new GraphicsPath();
            float d = r * 2f;
            p.AddArc(x, y, d, d, 180, 90);
            p.AddArc(x + w - d, y, d, d, 270, 90);
            p.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            p.AddArc(x, y + h - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        private void Render(long now)
        {
            var g = _g;
            if (g == null || _canvas == null) return;

            g.ResetTransform();
            g.ResetClip();
            g.Clear(Color.Transparent);

            var th = Theme.Get(_s.Theme);
            float cardAlpha = Math.Max(0, Math.Min(100, _s.CardOpacity)) / 100f;

            float margin = 0.7f * _k;
            using (var card = RoundRect(margin, margin, _w - 2 * margin, _h - 2 * margin, Theme.CardRadius * _k))
            {
                using (var bg = new LinearGradientBrush(new Point(0, 0), new Point(_w, _h),
                           Fade(th.CardTop, cardAlpha), Fade(th.CardBottom, cardAlpha)))
                    g.FillPath(bg, card);

                // Optional picture background: an embedded themed image, clipped to the rounded card,
                // dimmed and veiled so the lyrics stay readable on top.
                var bgImg = Theme.GetBackground(th);
                if (bgImg != null)
                {
                    var ist = g.Save();
                    g.SetClip(card, CombineMode.Intersect);
                    float cardAspect = (float)_w / _h;
                    float imgAspect = (float)bgImg.Width / bgImg.Height;
                    RectangleF srcRect;
                    if (imgAspect > cardAspect)
                    {
                        float sw = bgImg.Height * cardAspect;
                        srcRect = new RectangleF((bgImg.Width - sw) / 2f, 0, sw, bgImg.Height);
                    }
                    else
                    {
                        float sh = bgImg.Width / cardAspect;
                        srcRect = new RectangleF(0, (bgImg.Height - sh) / 2f, bgImg.Width, sh);
                    }
                    using (var ia = new ImageAttributes())
                    {
                        var cm = new ColorMatrix();
                        cm.Matrix33 = Math.Max(0f, Math.Min(1f, th.BgImageOpacity * cardAlpha));
                        ia.SetColorMatrix(cm);
                        g.DrawImage(bgImg, new Rectangle(0, 0, _w, _h), srcRect.X, srcRect.Y, srcRect.Width, srcRect.Height, GraphicsUnit.Pixel, ia);
                    }
                    int va = (int)Math.Round(th.BgVeilAlpha * cardAlpha);
                    using (var veil = new LinearGradientBrush(new Point(0, 0), new Point(_w, _h),
                               Color.FromArgb(va, th.CardTop.R, th.CardTop.G, th.CardTop.B),
                               Color.FromArgb(va, th.CardBottom.R, th.CardBottom.G, th.CardBottom.B)))
                        g.FillRectangle(veil, 0, 0, _w, _h);
                    g.Restore(ist);
                }

                using (var pen = new Pen(Fade(th.Border, cardAlpha), 1.4f * _k))
                    g.DrawPath(pen, card);

                // Optional theme ribbon: a 3px coloured strip along the top edge, clipped to the rounded card.
                if (th.TopStripe != null && th.TopStripe.Length > 0)
                {
                    var state = g.Save();
                    g.SetClip(card, CombineMode.Intersect);
                    int n = th.TopStripe.Length;
                    float segW = _w / (float)n;
                    for (int i = 0; i < n; i++)
                    {
                        using (var b = new SolidBrush(Fade(th.TopStripe[i], cardAlpha)))
                            g.FillRectangle(b, i * segW, 0, segW + 0.6f, 3f * _k);
                    }
                    g.Restore(state);
                }
            }

            if (_s.ShowHeader) DrawHeader(g, th, now);

            float e = Ease(now - _lineAnimStart, 170);
            float rise = (1f - e) * 12f * _k;
            if (_mainShape != null) DrawMain(g, th, _mainShape, e, rise);
            if (_s.ShowNext && _nextShape != null) DrawSub(g, th, _nextShape, e, rise);
            if (_s.ShowProgress) DrawProgress(g, th, _songProgress);

            bool ok = Native.Push(Handle, _canvas, Left, Top, (byte)Math.Round(255.0 * _s.Opacity / 100.0));
            if (!ok && _pushErrCount++ < 6)
                Plugin.Log("UpdateLayeredWindow failed: " + System.Runtime.InteropServices.Marshal.GetLastWin32Error());
        }

        private void DrawMain(Graphics g, Theme th, Shape sh, float alpha, float yOffset)
        {
            if (alpha <= 0.001f) return;
            float dx = (_w - sh.Ink.Width) / 2f - sh.Ink.Left;
            float top = _mainTop + (_mainRowH - sh.Ink.Height) / 2f - sh.Ink.Top + yOffset;
            g.TranslateTransform(dx, top);
            try
            {
                if (!_s.Karaoke || _progress <= 0.0005)
                {
                    using (var b = new SolidBrush(Fade(th.Unsung, alpha)))
                        g.FillPath(b, sh.Path);
                }
                else
                {
                    var rect = new RectangleF(sh.Ink.X, sh.Ink.Y, Math.Max(1f, sh.Ink.Width), Math.Max(1f, sh.Ink.Height));
                    using (var b = BuildKaraokeBrush(rect, th, (float)_progress, alpha))
                        g.FillPath(b, sh.Path);
                }
            }
            finally
            {
                g.ResetTransform();
            }
        }

        private void DrawSub(Graphics g, Theme th, Shape sh, float alpha, float yOffset)
        {
            if (alpha <= 0.001f) return;
            float dx = (_w - sh.Ink.Width) / 2f - sh.Ink.Left;
            float top = _nextTop + (_subRowH - sh.Ink.Height) / 2f - sh.Ink.Top + yOffset;
            g.TranslateTransform(dx, top);
            try
            {
                using (var b = new SolidBrush(Fade(th.NextText, alpha)))
                    g.FillPath(b, sh.Path);
            }
            finally
            {
                g.ResetTransform();
            }
        }

        private Brush BuildKaraokeBrush(RectangleF rect, Theme th, float p, float alpha)
        {
            float feather = Math.Min(0.05f, 14f * _k / Math.Max(1f, rect.Width));
            bool three = th.SungC.A > 0;
            Color[] colors;
            float[] pos;
            if (three)
            {
                if (p >= 0.999f)
                {
                    colors = new[] { Fade(th.SungA, alpha), Fade(th.SungB, alpha), Fade(th.SungC, alpha) };
                    pos = new[] { 0f, 0.5f, 1f };
                }
                else if (p + feather >= 1f)
                {
                    colors = new[] { Fade(th.SungA, alpha), Fade(th.SungB, alpha), Fade(th.SungC, alpha), Fade(th.Unsung, alpha) };
                    pos = new[] { 0f, p * 0.5f, p, 1f };
                }
                else
                {
                    colors = new[] { Fade(th.SungA, alpha), Fade(th.SungB, alpha), Fade(th.SungC, alpha), Fade(th.Unsung, alpha), Fade(th.Unsung, alpha) };
                    pos = new[] { 0f, p * 0.5f, p, p + feather, 1f };
                }
            }
            else if (p >= 0.999f)
            {
                colors = new[] { Fade(th.SungA, alpha), Fade(th.SungB, alpha) };
                pos = new[] { 0f, 1f };
            }
            else if (p + feather >= 1f)
            {
                colors = new[] { Fade(th.SungA, alpha), Fade(th.SungB, alpha), Fade(th.Unsung, alpha) };
                pos = new[] { 0f, p, 1f };
            }
            else
            {
                colors = new[] { Fade(th.SungA, alpha), Fade(th.SungB, alpha), Fade(th.Unsung, alpha), Fade(th.Unsung, alpha) };
                pos = new[] { 0f, p, p + feather, 1f };
            }

            var brush = new LinearGradientBrush(rect, th.SungA, th.SungB, LinearGradientMode.Horizontal);
            brush.InterpolationColors = new ColorBlend { Colors = colors, Positions = pos };
            return brush;
        }

        private void DrawHeader(Graphics g, Theme th, long now)
        {
            float baseY = _headerTop + 14f * _k;
            for (int i = 0; i < 3; i++)
            {
                float hgt = (_playing
                    ? 3.5f + 6.5f * (float)Math.Abs(Math.Sin(now / 230.0 + i * 1.83))
                    : 4f + (i == 1 ? 2f : 0f)) * _k;
                using (var pen = new Pen(th.Equalizer, 3f * _k) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawLine(pen, _padX + 1.5f * _k + i * 6.5f * _k, baseY, _padX + 1.5f * _k + i * 6.5f * _k, baseY - hgt);
            }

            if (_headerShape != null)
            {
                float dx = _padX + 24f * _k - _headerShape.Ink.Left;
                float dy = _headerTop + (_headerH - _headerShape.Ink.Height) / 2f - _headerShape.Ink.Top;
                g.TranslateTransform(dx, dy);
                try
                {
                    using (var b = new SolidBrush(th.HeaderText))
                        g.FillPath(b, _headerShape.Path);
                }
                finally
                {
                    g.ResetTransform();
                }
            }
        }

        private void DrawProgress(Graphics g, Theme th, float songProgress)
        {
            float x1 = _padX, x2 = _w - _padX;
            float y = _progressTop + _progressH / 2f;
            using (var track = new Pen(th.ProgressTrack, _progressH) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawLine(track, x1, y, x2, y);

            if (songProgress > 0.001f)
            {
                float xe = x1 + (x2 - x1) * songProgress;
                using (var b = new LinearGradientBrush(new PointF(x1, y - _progressH), new PointF(x2, y + _progressH),
                           th.ProgressFill1, th.ProgressFill2))
                using (var pen = new Pen(b, _progressH) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawLine(pen, x1, y, Math.Max(x1 + 0.1f, xe), y);
            }
        }

        // ------------------------------------------------------------------ interaction

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= Native.WS_EX_LAYERED | Native.WS_EX_TOOLWINDOW;
                if (_s != null && _s.Locked) cp.ExStyle |= Native.WS_EX_TRANSPARENT;
                return cp;
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && !_s.Locked)
            {
                Native.ReleaseCapture();
                Native.SendMessage(Handle, 0xA1, (IntPtr)0x2, IntPtr.Zero);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Right) ShowMenu(e.Location);
        }

        protected override void OnMove(EventArgs e)
        {
            base.OnMove(e);
            if (!_loaded) return;
            _s.PosX = Left;
            _s.PosY = Top;
            _posDirty = true;
            _lastMove = _clock.ElapsedMilliseconds;
        }

        private void ShowMenu(Point pt)
        {
            if (_menu != null) _menu.Dispose();
            var m = new ContextMenuStrip { ShowCheckMargin = true };

            var themeMenu = new ToolStripMenuItem("主题");
            string[] themeNames = { "DeepSeek 蓝", "Kimi 墨", "三色绘恋", "MyGO × Ave Mujica", "影之刃零", "丝之歌", "悲恸之海" };
            for (int i = 0; i < themeNames.Length; i++)
            {
                int idx = i;
                var item = new ToolStripMenuItem(themeNames[i]) { Checked = _s.Theme == idx };
                item.Click += (a, b) => { _s.Theme = idx; _plugin.SaveSettings(); };
                themeMenu.DropDownItems.Add(item);
            }
            m.Items.Add(themeMenu);

            var bigger = new ToolStripMenuItem("字号 +2");
            bigger.Click += (a, b) => { ChangeFontSize(2f); };
            var smaller = new ToolStripMenuItem("字号 -2");
            smaller.Click += (a, b) => { ChangeFontSize(-2f); };
            m.Items.Add(bigger);
            m.Items.Add(smaller);

            var karaoke = new ToolStripMenuItem("逐字染色") { CheckOnClick = true, Checked = _s.Karaoke };
            karaoke.Click += (a, b) => { _s.Karaoke = karaoke.Checked; _plugin.SaveSettings(); };
            m.Items.Add(karaoke);

            var next = new ToolStripMenuItem("显示下一句 / 翻译") { CheckOnClick = true, Checked = _s.ShowNext };
            next.Click += (a, b) => { _s.ShowNext = next.Checked; ApplySettings(); _plugin.SaveSettings(); };
            m.Items.Add(next);

            var progress = new ToolStripMenuItem("显示进度条") { CheckOnClick = true, Checked = _s.ShowProgress };
            progress.Click += (a, b) => { _s.ShowProgress = progress.Checked; ApplySettings(); _plugin.SaveSettings(); };
            m.Items.Add(progress);

            var header = new ToolStripMenuItem("显示歌曲信息") { CheckOnClick = true, Checked = _s.ShowHeader };
            header.Click += (a, b) => { _s.ShowHeader = header.Checked; ApplySettings(); _plugin.SaveSettings(); };
            m.Items.Add(header);

            var bgMenu = new ToolStripMenuItem("背景透明度");
            foreach (var pct in new[] { 20, 35, 50, 65, 80, 100 })
            {
                int v = pct;
                var it = new ToolStripMenuItem(v + "%") { Checked = _s.CardOpacity == v };
                it.Click += (a, b) => { _s.CardOpacity = v; _plugin.SaveSettings(); };
                bgMenu.DropDownItems.Add(it);
            }
            m.Items.Add(bgMenu);

            m.Items.Add(new ToolStripSeparator());

            var setting = new ToolStripMenuItem("设置…");
            setting.Click += (a, b) => OpenSettingsDialog();
            m.Items.Add(setting);

            var locked = new ToolStripMenuItem("锁定位置（鼠标穿透）") { Checked = _s.Locked };
            locked.Click += (a, b) => SetLocked(!_s.Locked);
            m.Items.Add(locked);

            var hide = new ToolStripMenuItem("隐藏歌词");
            hide.Click += (a, b) => ToggleHidden();
            m.Items.Add(hide);

            _menu = m;
            m.Show(this, pt);
        }

        private void ChangeFontSize(float delta)
        {
            float ns = Math.Max(14f, Math.Min(48f, _s.FontSize + delta));
            if (Math.Abs(ns - _s.FontSize) < 0.01f) return;
            _s.FontSize = ns;
            ApplySettings();
            _plugin.SaveSettings();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _timer.Stop();
                _timer.Dispose();
                if (_tray != null) { _tray.Visible = false; _tray.Dispose(); _tray = null; }
                if (_trayMenu != null) { _trayMenu.Dispose(); _trayMenu = null; }
                if (_trayIconNormal != null) { _trayIconNormal.Dispose(); _trayIconNormal = null; }
                if (_trayIconLock != null) { _trayIconLock.Dispose(); _trayIconLock = null; }
                if (_g != null) _g.Dispose();
                if (_canvas != null) _canvas.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
