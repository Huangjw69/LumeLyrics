using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace MusicBeePlugin
{
    internal sealed class SettingsForm : Form
    {
        private readonly Settings _s;
        private readonly ComboBox _theme = new ComboBox();
        private readonly NumericUpDown _font = new NumericUpDown();
        private readonly TrackBar _opacity = new TrackBar();
        private readonly TrackBar _cardOpacity = new TrackBar();
        private readonly TrackBar _pictureOpacity = new TrackBar();
        private readonly CheckBox _autoColor = new CheckBox();
        private readonly NumericUpDown _offset = new NumericUpDown();
        private readonly PictureBox _preview = new PictureBox();
        private readonly Label _file = new Label();
        private readonly Button _clear = new Button();
        private Picture _picture;
        private string _path;
        private const int DesignWidth = 468;
        private const int DesignHeight = 626;
        private readonly CheckBox _karaoke = new CheckBox();
        private readonly CheckBox _showNext = new CheckBox();
        private readonly CheckBox _showHeader = new CheckBox();
        private readonly CheckBox _showProgress = new CheckBox();
        private readonly CheckBox _hidePause = new CheckBox();
        private readonly CheckBox _hideStop = new CheckBox();
        private readonly Dictionary<Control, Rectangle> _layout = new Dictionary<Control, Rectangle>();
        private readonly Dictionary<int, Font> _fonts = new Dictionary<int, Font>();
        private bool _layingOut;

        public SettingsForm(Settings s)
        {
            _s = s;
            Text = "Lume Lyrics 设置";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(DesignWidth, DesignHeight);
            BackColor = Color.FromArgb(250, 250, 252);
            _preview.Bounds = new Rectangle(24, 16, 420, 84);
            _preview.BackColor = Color.FromArgb(225, 229, 237);
            _preview.Paint += PaintPreview;
            Controls.Add(_preview);

            AddLabel("手动配色", 116);
            _theme.Location = new Point(150, 114); _theme.Width = 294;
            _theme.DropDownStyle = ComboBoxStyle.DropDownList;
            _theme.Items.AddRange(Theme.Names);
            _theme.SelectedIndex = s.Theme >= 0 && s.Theme < Theme.Names.Length ? s.Theme : 0;
            Controls.Add(_theme);

            var pick = new Button { Text = "选择图片…", Location = new Point(24, 152), Width = 110 };
            pick.Click += ChoosePicture;
            _clear.Text = "清除"; _clear.Location = new Point(374, 152); _clear.Width = 70;
            _clear.Click += (a, b) => SetPicture("", null);
            _file.Bounds = new Rectangle(150, 152, 216, 30);
            _file.TextAlign = ContentAlignment.MiddleLeft;
            _file.AutoEllipsis = true; _file.UseMnemonic = false;
            Controls.Add(pick); Controls.Add(_file); Controls.Add(_clear);
            AddCheck(_autoColor, "自动取色（有图时覆盖手动配色）", 24, 192, s.AutoColor);
            AddSlider(_pictureOpacity, "图片浓度", 228, 0, s.PictureOpacity);
            AddSlider(_cardOpacity, "背景不透明度", 270, 0, s.CardOpacity);
            AddSlider(_opacity, "整体不透明度", 312, 30, s.Opacity);

            AddLabel("字号（pt）", 354);
            _font.Location = new Point(150, 352); _font.Width = 110;
            _font.Minimum = 12; _font.Maximum = 48; _font.DecimalPlaces = 1;
            _font.Value = (decimal)s.FontSize;
            Controls.Add(_font);
            AddLabel("歌词校时（ms）", 396);
            _offset.Location = new Point(150, 394); _offset.Width = 110;
            _offset.Minimum = -10000; _offset.Maximum = 10000; _offset.Increment = 100;
            _offset.Value = s.LyricsOffsetMs;
            Controls.Add(_offset);
            AddLabel("正值提前，负值延后", 396, 274);

            AddCheck(_karaoke, "逐字染色", 24, 442, s.Karaoke);
            AddCheck(_showNext, "显示下一句 / 翻译", 250, 442, s.ShowNext);
            AddCheck(_showHeader, "显示歌曲信息与律动点", 24, 482, s.ShowHeader);
            AddCheck(_showProgress, "显示歌曲进度条", 250, 482, s.ShowProgress);
            AddCheck(_hideStop, "停止播放时隐藏", 24, 522, s.HideOnStop);
            AddCheck(_hidePause, "暂停时隐藏", 250, 522, s.HideOnPause);

            _theme.SelectedIndexChanged += (a, b) => _preview.Invalidate();
            _autoColor.CheckedChanged += (a, b) => UpdatePictureControls();
            _font.ValueChanged += (a, b) => _preview.Invalidate();
            _karaoke.CheckedChanged += (a, b) => _preview.Invalidate();
            _showNext.CheckedChanged += (a, b) => _preview.Invalidate();
            _path = s.PicturePath ?? "";
            if (_path.Length > 0)
            {
                try { _picture = Picture.Load(_path); }
                catch (Exception) { /* Keep the original path until explicitly replaced or cleared. */ }
            }
            UpdatePictureControls();

            var ok = new Button { Text = "确定", Location = new Point(252, 574), Width = 90, DialogResult = DialogResult.OK };
            var cancel = new Button { Text = "取消", Location = new Point(354, 574), Width = 90, DialogResult = DialogResult.Cancel };
            var reset = new Button { Text = "恢复默认", Location = new Point(24, 574), Width = 110 };
            reset.Click += (a, b) => ApplyDefaultsToControls();
            Controls.Add(ok); Controls.Add(cancel); Controls.Add(reset);
            AcceptButton = ok;
            CancelButton = cancel;

            // Capture design coordinates once. Never rescale already rounded coordinates.
            foreach (Control control in Controls)
            {
                if (control is Button) control.Height = 30;
                _layout.Add(control, control.Bounds);
            }

            FormClosing += (a, b) =>
            {
                if (DialogResult != DialogResult.OK) return;
                _s.Theme = _theme.SelectedIndex;
                _s.PicturePath = _path;
                _s.PictureOpacity = _pictureOpacity.Value;
                _s.AutoColor = _autoColor.Checked;
                _s.LyricsOffsetMs = (int)_offset.Value;
                _s.FontSize = (float)_font.Value;
                _s.Opacity = _opacity.Value;
                _s.CardOpacity = _cardOpacity.Value;
                _s.Karaoke = _karaoke.Checked;
                _s.ShowNext = _showNext.Checked;
                _s.ShowHeader = _showHeader.Checked;
                _s.ShowProgress = _showProgress.Checked;
                _s.HideOnStop = _hideStop.Checked;
                _s.HideOnPause = _hidePause.Checked;
            };
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            // 合并 DpiScope 之后，WinForms 对“父窗体句柄建立前就已建好句柄”的子控件（ComboBox）
            // 不再挂回父窗体，它会停在 parking window 里看不见；切一次 DropDownStyle 强制重建句柄，
            // 让它正确挂到对话框上。
            try { var st = _theme.DropDownStyle; _theme.DropDownStyle = ComboBoxStyle.DropDown; _theme.DropDownStyle = st; } catch { }
            var target = Owner != null ? Owner.Bounds : Screen.FromPoint(Cursor.Position).WorkingArea;
            var area = Screen.FromRectangle(target).WorkingArea;
            Location = Display.Constrain(new Point(target.Left + (target.Width - Width) / 2,
                                                  target.Top + (target.Height - Height) / 2), Size, area, 0);
            LayoutForDpi(Display.WindowDpi(this), area, target, true);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Display.DpiChanged && m.LParam != IntPtr.Zero)
            {
                var bounds = Display.SuggestedBounds(m.LParam);
                LayoutForDpi(m.WParam.ToInt32() & 0xffff, Screen.FromRectangle(bounds).WorkingArea, bounds, false);
                m.Result = IntPtr.Zero;
                return;
            }
            base.WndProc(ref m);
        }

        private void LayoutForDpi(int dpi, Rectangle area, Rectangle target, bool center)
        {
            if (_layingOut || dpi <= 0) return;
            _layingOut = true;
            SuspendLayout();
            try
            {
                AutoScrollPosition = Point.Empty;
                AutoScrollMinSize = Size.Empty;
                AutoScroll = false;
                // Let Windows update the title bar and borders before measuring them.
                if (!center) Bounds = target;
                // WM_DPICHANGED and OnLoad can both request the same DPI. WinForms
                // keeps the original Font when assigned an equal one. Keep every
                // font alive until the controls that inherit it have been disposed.
                Font font;
                if (!_fonts.TryGetValue(dpi, out font))
                {
                    font = new Font("Microsoft YaHei UI", 9.5f * dpi / 72f, GraphicsUnit.Pixel);
                    _fonts.Add(dpi, font);
                }
                Font = font;

                foreach (var item in _layout)
                {
                    var r = item.Value;
                    var c = item.Key;
                    c.Location = new Point(Display.Pixels(r.X, dpi), Display.Pixels(r.Y, dpi));
                    if (c.AutoSize && (c is Label || c is CheckBox)) continue;
                    c.Width = Display.Pixels(r.Width, dpi);
                    if (c is Button || c is TrackBar || c == _preview || c == _file)
                        c.Height = Display.Pixels(r.Height, dpi);
                }

                // On short screens keep the bottom buttons accessible by scrolling.
                var content = new Size(Display.Pixels(DesignWidth, dpi), Display.Pixels(DesignHeight, dpi));
                int w = content.Width + Width - ClientSize.Width;
                int h = content.Height + Height - ClientSize.Height;
                if (h > area.Height || w > area.Width)
                {
                    AutoScrollMinSize = content;
                    if (h > area.Height) w += Display.Pixels(20, dpi);
                }
                var size = new Size(Math.Min(w, area.Width), Math.Min(h, area.Height));
                var p = center ? new Point(target.Left + (target.Width - size.Width) / 2,
                                           target.Top + (target.Height - size.Height) / 2) : target.Location;
                Bounds = new Rectangle(Display.Constrain(p, size, area, 0), size);
            }
            finally
            {
                _layingOut = false;
                ResumeLayout(true);
            }
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing)
            {
                if (_picture != null) { _picture.Dispose(); _picture = null; }
                foreach (var font in _fonts.Values) font.Dispose();
                _fonts.Clear();
            }
        }

        private void ChoosePicture(object sender, EventArgs e)
        {
            using (var dialog = new OpenFileDialog {
                Title = "选择本地图片（最大 16 MiB，2000 万像素，单边 8192）",
                Filter = "JPG / PNG 图片|*.jpg;*.jpeg;*.png", RestoreDirectory = true })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                Picture next;
                try { next = Picture.Load(dialog.FileName); }
                catch (Exception)
                {
                    MessageBox.Show(this, "无法读取图片，原设置未变。请选用本地 JPG 或 PNG，最多 16 MiB、2000 万像素，单边不超过 8192 像素。",
                        Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                SetPicture(dialog.FileName, next);
            }
        }

        private void SetPicture(string path, Picture picture)
        {
            if (_picture != null) _picture.Dispose();
            _picture = picture;
            _path = path;
            UpdatePictureControls();
        }

        private void UpdatePictureControls()
        {
            _clear.Enabled = _path.Length > 0;
            _pictureOpacity.Enabled = _picture != null;
            _theme.Enabled = _picture == null || !_autoColor.Checked;
            _file.Text = _picture != null ? System.IO.Path.GetFileName(_path) :
                (_path.Length == 0 ? "未选择图片" : "图片不可用，已保留路径");
            _preview.Invalidate();
        }

        private void PaintPreview(object sender, PaintEventArgs e)
        {
            int w = _preview.Width, h = _preview.Height;
            if (w <= 0 || h <= 0) return;
            float scale = w / 420f;
            var theme = _picture != null && _autoColor.Checked ? _picture.Palette : Theme.Get(_theme.SelectedIndex);
            using (var card = CardArt.Build(w, h, scale, theme, _picture == null ? null : _picture.Image,
                                           _pictureOpacity.Value, _cardOpacity.Value))
            {
                float size = Math.Min(34f, (float)_font.Value) * scale;
                using (var g = Graphics.FromImage(card))
                using (var main = new Font(Font.FontFamily, size, FontStyle.Bold, GraphicsUnit.Pixel))
                using (var sub = new Font(Font.FontFamily, 13 * scale, GraphicsUnit.Pixel))
                using (var ink = new SolidBrush(_karaoke.Checked ? theme.SungA : theme.SungB))
                using (var secondary = new SolidBrush(theme.NextText))
                using (var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    g.DrawString("晚风吹过山海", main, ink, w / 2f, h * (_showNext.Checked ? .38f : .5f), center);
                    if (_showNext.Checked) g.DrawString("月光落在窗台", sub, secondary, w / 2f, h * .78f, center);
                }
                using (var attr = new System.Drawing.Imaging.ImageAttributes())
                {
                    attr.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = _opacity.Value / 100f });
                    e.Graphics.DrawImage(card, _preview.ClientRectangle, 0, 0, w, h, GraphicsUnit.Pixel, attr);
                }
            }
        }

        private void AddSlider(TrackBar bar, string title, int y, int minimum, int value)
        {
            AddLabel(title, y);
            var label = new Label { Location = new Point(398, y + 2), AutoSize = true, Text = value + "%" };
            bar.AutoSize = false; bar.TickStyle = TickStyle.None;
            bar.Bounds = new Rectangle(144, y, 244, 34);
            bar.Maximum = 100; bar.Minimum = minimum; bar.Value = value;
            bar.ValueChanged += (a, b) => { label.Text = bar.Value + "%"; _preview.Invalidate(); };
            Controls.Add(bar); Controls.Add(label);
        }

        private void AddLabel(string text, int y, int x = 24)
        {
            Controls.Add(new Label { Text = text, Location = new Point(x, y + 2), AutoSize = true });
        }

        private void AddCheck(CheckBox box, string text, int x, int y, bool value)
        {
            box.Text = text;
            box.Checked = value;
            box.AutoSize = true;
            box.Location = new Point(x, y);
            Controls.Add(box);
        }

        private void ApplyDefaultsToControls()
        {
            var d = new Settings();
            SetPicture(d.PicturePath, null);
            _pictureOpacity.Value = d.PictureOpacity;
            _autoColor.Checked = d.AutoColor;
            _offset.Value = d.LyricsOffsetMs;
            _theme.SelectedIndex = d.Theme;
            _font.Value = (decimal)d.FontSize;
            _opacity.Value = d.Opacity;
            _cardOpacity.Value = d.CardOpacity;
            _karaoke.Checked = d.Karaoke;
            _showNext.Checked = d.ShowNext;
            _showHeader.Checked = d.ShowHeader;
            _showProgress.Checked = d.ShowProgress;
            _hideStop.Checked = d.HideOnStop;
            _hidePause.Checked = d.HideOnPause;
        }
    }
}
