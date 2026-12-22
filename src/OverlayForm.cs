using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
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

        private int _dpi = 96;
        private float _k = 1f;
        private Rectangle _area;
        private bool _dragging, _displayChanged;
        private PointF _grip;
        private Point _dragPoint;
        private float _padX = BasePadX, _padTop = BasePadTop, _padBottom = BasePadBottom;
        private float _headerH = BaseHeaderH, _gapHeader = BaseGapHeader, _gapMain = BaseGapMain, _gapNext = BaseGapNext, _progressH = BaseProgressH;
        private float _maxContentW = BaseMaxW - 2 * BasePadX;
        private int _minW = BaseMinW, _maxW = BaseMaxW;

        private readonly Plugin _plugin;
        private readonly Settings _s;
        private readonly Timer _timer = new Timer { Interval = 15 };
        private readonly Stopwatch _clock = Stopwatch.StartNew();

        private Bitmap _background;
        private Picture _picture;
        private Skin _skin;
        private bool _dirty = true;
        private int _retryCount;
        private long _retryAt;
        private const int BeforeFirst = -1, UnsetLine = -2;
        private Bitmap _canvas;
        private Graphics _g;
        private int _w = BaseMinW, _h;
        private int _songWidth = BaseMinW;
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
        private int _lastIdx = UnsetLine;
        private long _lineAnimStart = -10000;
        private volatile bool _reload = true;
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
        private bool _useDefaultPosition;
        private long _lastMove;
        private bool _loaded;

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var area = Screen.FromHandle(Handle).WorkingArea;
            RefreshDisplay(Display.WindowDpi(this), area, Location);
            if (_useDefaultPosition)
            {
                _useDefaultPosition = false;
                _widthSeeded = true;
                SetCardBounds(new Point(area.Left + (area.Width - _w) / 2,
                                        area.Bottom - _h - Display.Pixels(96, _dpi)));
            }
            ApplyLock();
        }

        public OverlayForm(Plugin plugin)
        {
            _plugin = plugin;
            _s = plugin.Settings;

            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            Text = "Lume Lyrics";
            BackColor = Color.Black;

            LoadPicture();
            RebuildFonts();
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
            if (_canvas != null && _canvas.Width == w && _canvas.Height == h &&
                Math.Abs(_canvas.VerticalResolution - _dpi) < 0.1f) return;
            InvalidateCard();
            if (_g != null) _g.Dispose();
            if (_canvas != null) _canvas.Dispose();
            _canvas = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            _canvas.SetResolution(_dpi, _dpi);
            _g = Graphics.FromImage(_canvas);
            _g.SmoothingMode = SmoothingMode.AntiAlias;
            _g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        }

        private void LayoutCard()
        {
            _k = _dpi / 96f;
            _padX = BasePadX * _k;
            _padTop = BasePadTop * _k;
            _padBottom = BasePadBottom * _k;
            _headerH = BaseHeaderH * _k;
            _gapHeader = BaseGapHeader * _k;
            _gapMain = BaseGapMain * _k;
            _gapNext = BaseGapNext * _k;
            _progressH = Math.Max(2f, BaseProgressH * _k);
            _maxW = Math.Min(_area.Width, Display.Pixels(BaseMaxW, _dpi));
            _minW = Math.Min(_maxW, Display.Pixels(BaseMinW, _dpi));
            _maxContentW = Math.Max(1, _maxW - 2f * _padX);

            _mainRowH = (int)Math.Ceiling(_mainFont.GetHeight(_dpi));
            _subRowH = (int)Math.Ceiling(_subFont.GetHeight(_dpi));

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
        }

        private void PlaceInitial()
        {
            var saved = new Point(_s.PosX, _s.PosY);
            bool restore = saved.X != int.MinValue && saved.Y != int.MinValue &&
                           Screen.FromPoint(saved).Bounds.Contains(saved);
            _useDefaultPosition = !restore;
            _area = (restore ? Screen.FromPoint(saved) : Screen.PrimaryScreen).WorkingArea;
            LayoutCard();
            SetCardBounds(restore ? saved : _area.Location);
            _s.PosX = Left;
            _s.PosY = Top;
        }

        /// <summary>Keep the card inside a screen working area: never under the taskbar, never off the left/right edges.</summary>
        private void SetCardBounds(Point location)
        {
            var size = new Size(_w, _h);
            var p = _dragging ? Display.DragLocation(_dragPoint, _grip, size, _area, _dpi)
                              : Display.Constrain(location, size, _area, 0);
            Bounds = new Rectangle(p, size);
        }

        private void RefreshDisplay(int dpi, Rectangle area, Point location)
        {
            if (dpi <= 0 || area.IsEmpty) return;
            bool resize = dpi != _dpi || area.Width != _area.Width;
            _area = area;
            _dpi = dpi;
            if (resize)
            {
                LayoutCard();
                ClearShapes();
                _songWidth = _w = ComputeSongWidth();
                EnsureCanvas(_w, _h);
            }
            SetCardBounds(location);
        }

        protected override void WndProc(ref Message m)
        {
            if (_loaded && m.Msg == Display.DpiChanged && m.LParam != IntPtr.Zero)
            {
                var r = Display.SuggestedBounds(m.LParam);
                var screen = _dragging ? Screen.FromPoint(_dragPoint) : Screen.FromRectangle(r);
                RefreshDisplay(m.WParam.ToInt32() & 0xffff, screen.WorkingArea, r.Location);
                m.Result = IntPtr.Zero;
                return;
            }
            // Re-query after Windows updates the monitor list / work areas.
            const int WM_DISPLAYCHANGE = 0x007E, WM_SETTINGCHANGE = 0x001A;
            if (m.Msg == WM_DISPLAYCHANGE || m.Msg == WM_SETTINGCHANGE) _displayChanged = true;
            base.WndProc(ref m);
        }

        private void ApplyLock()
        {
            // 锁定 = 鼠标穿透（WS_EX_TRANSPARENT）：歌词条照常绘制、置顶，但点击、滚轮与右键都落到下面的窗口。
            // 解锁走锁定期间出现的托盘图标（单击或右键“解锁位置”），或 MusicBee 菜单 View → Lume Lyrics 解锁。
            if (!IsHandleCreated) return;
            Native.SetClickThrough(Handle, _s.Locked);
            SyncTray();
        }

        // ------------------------------------------------------------------ text shapes

        private Shape MakeShape(string text, Font font, float maxWidth)
        {
            if (string.IsNullOrEmpty(text)) return null;
            float em = font.SizeInPoints * _dpi / 72f;
            for (int i = 0; i < 4; i++)
            {
                var path = new GraphicsPath(FillMode.Winding);
                using (var format = StringFormat.GenericTypographic)
                {
                    format.FormatFlags |= StringFormatFlags.NoWrap;
                    path.AddString(text, font.FontFamily, (int)font.Style, em, PointF.Empty, format);
                }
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

        private Theme CurrentTheme
        {
            get { return _picture != null && _s.AutoColor ? _picture.Palette : Theme.Get(_s.Theme); }
        }

        private void InvalidateCard()
        {
            if (_background != null) { _background.Dispose(); _background = null; }
            _dirty = true;
        }

        private void LoadPicture()
        {
            InvalidateCard();
            if (_picture != null) { _picture.Dispose(); _picture = null; }
            _skin = null;
            try
            {
                if (!string.IsNullOrWhiteSpace(_s.PicturePath))
                    _picture = Picture.Load(_s.PicturePath);
                else if (!string.IsNullOrEmpty(_s.SkinFile))
                {
                    Skin skin = _s.FindSkin(SkinStore.Scan(SkinStore.Folder));
                    if (skin != null) SetSkin(skin);
                }
            }
            catch (Exception e) { Plugin.Log("Picture unavailable: " + e.GetType().Name); }
        }

        private void SetSkin(Skin skin)
        {
            // Decode before changing state. A damaged import must not displace a working skin.
            Picture next = skin == null ? null : skin.LoadPicture();
            if (_picture != null) _picture.Dispose();
            _picture = next;
            _skin = skin;
            _s.SelectSkin(skin);
            InvalidateCard();
        }

        private void ChooseSkin(Skin skin)
        {
            try
            {
                SetSkin(skin);
                _plugin.SaveSettings();
            }
            catch (Exception ex)
            {
                Plugin.Log("Skin unavailable: " + ex.GetType().Name);
                MessageBox.Show(this, "皮肤已移走或文件损坏。请检查皮肤目录，再重新选择。",
                    "Lume Lyrics", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        public void ApplySettings()
        {
            RebuildFonts();
            LayoutCard();
            ClearShapes();
            _songWidth = ComputeSongWidth();
            UpdateWidth();
            SetCardBounds(Location);
            ApplyLock();
        }

        private void ClearShapes()
        {
            _dirty = true;
            _lastIdx = UnsetLine;
            ReleaseShape(ref _mainShape);
            ReleaseShape(ref _nextShape);
            ReleaseShape(ref _headerShape);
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
            _dirty = true;
            if (hidden) Hide();
            else _timer.Interval = 15;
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

            if (_trayUnlock != null) _trayUnlock.Available = locked;
            if (_trayShow != null) _trayShow.Available = hidden;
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
                var handle = bmp.GetHicon();
                try { using (var icon = Icon.FromHandle(handle)) return (Icon)icon.Clone(); }
                finally { Native.DestroyIcon(handle); }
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
            if (InvokeRequired)
            {
                try { BeginInvoke((Action)OpenSettingsDialog); } catch { }
                return;
            }
            // 设置窗口留在 MusicBee 的 UI 线程（ShowDialog 带 owner）。
            // 曾把窗口放到单独的 STA 线程，关闭时 WmImeKillFocus → ImmSetOpenStatus 会撞上
            // 第三方 TSF（手心输入法 PalmInputTSF.dll）直接崩进程，所以不能再单开线程。
            using (var f = new SettingsForm(_s))
            {
                var res = Visible ? f.ShowDialog(this) : f.ShowDialog();
                if (res == DialogResult.OK)
                {
                    LoadPicture();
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
            if (_displayChanged)
            {
                _displayChanged = false;
                RefreshDisplay(Display.WindowDpi(this), Screen.FromHandle(Handle).WorkingArea, Location);
            }
            long now = _clock.ElapsedMilliseconds;
            if (_posDirty && now - _lastMove > 700)
            {
                _posDirty = false;
                _plugin.SaveSettings();
            }
            if (_s.Hidden)
            {
                if (Visible) Hide();
                _timer.Interval = 250;
                return;
            }
            var api = _plugin.Api;

            PlayState ps = PlayState.Stopped;
            try { ps = api.Player_GetPlayState(); } catch { }
            bool playing = ps == PlayState.Playing;
            if (playing != _playing) _dirty = true;
            _playing = playing;
            if ((ps == PlayState.Stopped && _s.HideOnStop) || (ps == PlayState.Paused && _s.HideOnPause))
            {
                if (Visible) Hide();
                _timer.Interval = 200;
                return;
            }
            if (!Visible) { Show(); _dirty = true; }
            UpdateFrame(now);
        }

        // Kept separate from window visibility so the same playback path can run offscreen.
        private void UpdateFrame(long now)
        {
            var api = _plugin.Api;
            string url = _url;
            try { url = api.NowPlaying_GetFileUrl() ?? ""; } catch { }
            if (_reload || url != _url)
            {
                _retryCount = 0;
                Reload(url, now);
            }
            else if (_retryAt != 0 && now >= _retryAt) Reload(url, now);

            int pos = 0, dur = 0;
            try { pos = api.Player_GetPosition(); dur = api.NowPlaying_GetDuration(); } catch { }
            float fraction = dur > 0 ? Math.Max(0f, Math.Min(1f, (float)pos / dur)) : 0f;
            if (_s.ShowProgress && fraction != _songProgress) _dirty = true;
            _songProgress = fraction;

            if (_doc != null)
            {
                double p;
                int idx = _doc.Locate((double)pos + _s.LyricsOffsetMs, out p);
                if (idx != _lastIdx)
                {
                    _dirty = true;
                    _lastIdx = idx;
                    _lineAnimStart = now;
                    bool intro = idx == BeforeFirst;
                    var en = _doc.Entries[intro ? 0 : idx];
                    _curText = intro && !string.IsNullOrEmpty(_titleLine) ? _titleLine :
                        (en.Text.Length == 0 ? "♪" : en.Text);
                    if (!_s.ShowNext) _nextText = "";
                    else if (intro) _nextText = _curText != en.Text ? en.Text : "";
                    else if (!string.IsNullOrEmpty(en.Trans)) _nextText = en.Trans;
                    else if (idx + 1 < _doc.Entries.Count) _nextText = _doc.Entries[idx + 1].Text;
                    else _nextText = "";

                    ReleaseShape(ref _mainShape);
                    ReleaseShape(ref _nextShape);
                    _mainShape = MakeShape(_curText, _mainFont, _maxContentW);
                    if (!string.IsNullOrEmpty(_nextText))
                        _nextShape = MakeShape(_nextText, _subFont, _maxContentW);
                }
                if (idx >= 0 && _doc.Entries[idx].Text.Length == 0) p = 1;
                if (_s.Karaoke && p != _progress) _dirty = true;
                _progress = p;
            }
            else
            {
                if (_curText != _titleLine || _lastIdx == UnsetLine)
                {
                    _lastIdx = BeforeFirst;
                    _dirty = true;
                    _curText = _titleLine;
                    _nextText = "";
                    _progress = 0;
                    _lineAnimStart = now;
                    ReleaseShape(ref _mainShape);
                    ReleaseShape(ref _nextShape);
                    _mainShape = MakeShape(_curText, _mainFont, _maxContentW);
                }
            }

            if (ShowTitleHeader)
            {
                if (string.IsNullOrEmpty(_titleLine)) ReleaseShape(ref _headerShape);
                else if (_headerShape == null || _headerShape.Text != _titleLine)
                {
                    ReleaseShape(ref _headerShape);
                    _headerShape = MakeShape(_titleLine, _smallFont, _maxContentW - 26f * _k);
                }
            }

            UpdateWidth();
            bool animating = now - _lineAnimStart < 170;
            _timer.Interval = _playing || animating ? 15 : 150;
            if (_dirty || animating || (_playing && ShowTitleHeader))
            {
                // Keep one final frame after the animation reaches 100%.
                bool painted = Render(now);
                _dirty = animating || !painted;
            }
        }

        private bool ShowTitleHeader { get { return _s.ShowHeader && _lastIdx >= 0; } }

        private void Reload(string url, long now)
        {
            _reload = false;
            _retryAt = 0;
            LyricsDoc doc = null;
            try { doc = LyricsDoc.Parse(_plugin.Api.NowPlaying_GetLyrics()); }
            catch (Exception ex)
            {
                if (_retryCount < 3) _retryAt = now + (500 << _retryCount++);
                else Plugin.Log("Lyrics unavailable: " + ex.GetType().Name);
                if (url == _url && _doc != null) return;
            }
            _url = url ?? "";
            _doc = doc;

            string title = SafeTag(Plugin.MetaDataType.TrackTitle);
            string artist = SafeTag(Plugin.MetaDataType.Artist);
            _titleLine = string.IsNullOrEmpty(artist) ? title : artist + " · " + title;
            _curText = "";
            ClearShapes();
            _songWidth = ComputeSongWidth();
        }

        /// <summary>One width for the whole song: the widest line in the document. The pill does not
        /// resize on every line change (that kept pulling the eye); it only changes per track or settings.</summary>
        private int ComputeSongWidth()
        {
            float max = 0f;
            using (var fmt = StringFormat.GenericTypographic)
            {
                if (_doc != null)
                {
                    foreach (var e in _doc.Entries)
                    {
                        if (!string.IsNullOrEmpty(e.Text))
                        {
                            var wMain = _g.MeasureString(e.Text, _mainFont, 10000, fmt).Width;
                            if (wMain > max) max = wMain;
                        }
                        if (_s.ShowNext && !string.IsNullOrEmpty(e.Trans))
                        {
                            var w = _g.MeasureString(e.Trans, _subFont, 10000, fmt).Width;
                            if (w > max) max = w;
                        }
                    }
                }
                if (!string.IsNullOrEmpty(_titleLine) && (_doc == null || _doc.Entries[0].Time > _s.LyricsOffsetMs))
                {
                    max = Math.Max(max, _g.MeasureString(_titleLine, _mainFont, 10000, fmt).Width);
                }
                if (_s.ShowHeader && !string.IsNullOrEmpty(_titleLine))
                {
                    var w = _g.MeasureString(_titleLine, _smallFont, 10000, fmt).Width + 26f * _k;
                    if (w > max) max = w;
                }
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
            int x = Left;
            // Keep an edge snapped when a shorter song replaces a longer one.
            if (_widthSeeded && Left != _area.Left)
                x = Right == _area.Right ? _area.Right - want : Left + _w / 2 - want / 2;
            _w = want;
            EnsureCanvas(_w, _h);
            SetCardBounds(new Point(x, Top));
            _widthSeeded = true;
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

        private bool Render(long now)
        {
            var g = _g;
            if (g == null || _canvas == null) return false;
            g.ResetTransform();
            g.ResetClip();
            g.Clear(Color.Transparent);
            var th = CurrentTheme;
            if (_background == null)
            {
                _background = CardArt.Build(_w, _h, _k, th, _picture == null ? null : _picture.Image,
                    _s.PictureOpacity, _s.CardOpacity, _skin == null ? 0.5f : _skin.X,
                    _skin == null ? 0.5f : _skin.Y, _skin == null ? 1f : _skin.Zoom,
                    _skin != null && _skin.Classic);
                // DrawImageUnscaled respects physical size. The card already uses device pixels.
                _background.SetResolution(_canvas.HorizontalResolution, _canvas.VerticalResolution);
            }
            g.DrawImageUnscaled(_background, 0, 0);
            if (ShowTitleHeader) DrawHeader(g, th, now);

            float e = Ease(now - _lineAnimStart, 170);
            float rise = (1f - e) * 12f * _k;
            if (_mainShape != null) DrawMain(g, th, _mainShape, e, rise);
            if (_s.ShowNext && _nextShape != null) DrawSub(g, th, _nextShape, e, rise);
            if (_s.ShowProgress) DrawProgress(g, th, _songProgress);

            if (!IsHandleCreated) return true;
            bool ok = Native.Push(Handle, _canvas, Left, Top, (byte)Math.Round(255.0 * _s.Opacity / 100.0));
            if (!ok && _pushErrCount++ < 6)
                Plugin.Log("UpdateLayeredWindow failed: " + System.Runtime.InteropServices.Marshal.GetLastWin32Error());
            return ok;
        }

        private void DrawMain(Graphics g, Theme th, Shape sh, float alpha, float yOffset)
        {
            if (alpha <= 0.001f) return;
            float dx = (_w - sh.Ink.Width) / 2f - sh.Ink.Left;
            float top = _mainTop + (_mainRowH - sh.Ink.Height) / 2f - sh.Ink.Top + yOffset;
            g.TranslateTransform(dx, top);
            try
            {
                if (!_s.Karaoke || _lastIdx == BeforeFirst || _progress <= 0.0005)
                {
                    var color = !_s.Karaoke || _lastIdx == BeforeFirst ? th.SungB : th.Unsung;
                    using (var b = new SolidBrush(Fade(color, alpha)))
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
                _grip = new PointF((float)e.X / Width, (float)e.Y / Height);
                _dragPoint = Cursor.Position;
                _dragging = true;
                Capture = true;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_dragging || !Capture || _s.Locked) return;
            DragTo(Cursor.Position);
        }

        private void DragTo(Point cursor)
        {
            // Use the pointer, not the clamped window: even a shared edge can be crossed.
            _dragPoint = cursor;
            var area = Screen.FromPoint(cursor).WorkingArea;
            if (area != _area) RefreshDisplay(_dpi, area, Location);
            else SetCardBounds(Location);
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            if (!Capture) _dragging = false;
            base.OnMouseCaptureChanged(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left)
            {
                _dragging = false;
                Capture = false;
            }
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

            var themeMenu = new ToolStripMenuItem("皮肤");
            System.Collections.Generic.List<Skin> skins;
            bool readOk = true;
            try { skins = SkinStore.Scan(SkinStore.Folder); }
            catch (Exception ex)
            {
                readOk = false;
                skins = new System.Collections.Generic.List<Skin>();
                Plugin.Log("Skin directory unavailable: " + ex.GetType().Name);
                themeMenu.DropDownItems.Add("皮肤目录暂不可用").Enabled = false;
            }
            Skin active = _s.FindSkin(skins);
            if (readOk && _skin != null && active == null) ChooseSkin(null);
            foreach (Skin candidate in skins)
            {
                Skin skin = candidate;
                var item = new ToolStripMenuItem(skin.Name.Replace("&", "&&"))
                {
                    Checked = active == skin && _skin != null,
                    ToolTipText = skin.FileName
                };
                item.Click += (a, b) => ChooseSkin(skin);
                themeMenu.DropDownItems.Add(item);
            }
            if (skins.Count > 0) themeMenu.DropDownItems.Add(new ToolStripSeparator());
            var plain = new ToolStripMenuItem("仅保留配色") { Checked = _skin == null && _picture == null };
            plain.Click += (a, b) => ChooseSkin(null);
            themeMenu.DropDownItems.Add(plain);
            themeMenu.DropDownItems.Add("重新读取皮肤", null, (a, b) => LoadPicture());
            themeMenu.DropDownItems.Add("自定义皮肤…", null, (a, b) => OpenSettingsDialog());
            m.Items.Add(themeMenu);

            var bigger = new ToolStripMenuItem("字号 +2");
            bigger.Click += (a, b) => { ChangeFontSize(2f); };
            var smaller = new ToolStripMenuItem("字号 -2");
            smaller.Click += (a, b) => { ChangeFontSize(-2f); };
            m.Items.Add(bigger);
            m.Items.Add(smaller);

            var karaoke = new ToolStripMenuItem("逐字染色") { CheckOnClick = true, Checked = _s.Karaoke };
            karaoke.Click += (a, b) => { _s.Karaoke = karaoke.Checked; _dirty = true; _plugin.SaveSettings(); };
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

            var bgMenu = new ToolStripMenuItem("背景不透明度");
            foreach (var pct in new[] { 0, 20, 35, 50, 65, 70, 80, 100 })
            {
                int v = pct;
                var it = new ToolStripMenuItem(v + "%") { Checked = _s.CardOpacity == v };
                it.Click += (a, b) => { _s.CardOpacity = v; InvalidateCard(); _plugin.SaveSettings(); };
                bgMenu.DropDownItems.Add(it);
            }
            m.Items.Add(bgMenu);

            var timing = new ToolStripMenuItem("歌词校时（" + _s.LyricsOffsetMs.ToString("+0;-0;0") + " ms）");
            timing.DropDownItems.Add("提前 100 ms", null, (a, b) => ChangeOffset(100));
            timing.DropDownItems.Add("延后 100 ms", null, (a, b) => ChangeOffset(-100));
            timing.DropDownItems.Add("归零", null, (a, b) => ChangeOffset(0));
            m.Items.Add(timing);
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

        private void ChangeOffset(int delta)
        {
            _s.LyricsOffsetMs = delta == 0 ? 0 : Math.Max(-10000, Math.Min(10000, _s.LyricsOffsetMs + delta));
            _songWidth = ComputeSongWidth();
            _dirty = true;
            _plugin.SaveSettings();
        }

        private void ChangeFontSize(float delta)
        {
            float ns = Math.Max(12f, Math.Min(48f, _s.FontSize + delta));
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
                if (_menu != null) { _menu.Dispose(); _menu = null; }
                if (_picture != null) { _picture.Dispose(); _picture = null; }
                InvalidateCard();
                if (_mainFont != null) { _mainFont.Dispose(); _subFont.Dispose(); _smallFont.Dispose(); }
                ClearShapes();
                if (_g != null) _g.Dispose();
                if (_canvas != null) _canvas.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
