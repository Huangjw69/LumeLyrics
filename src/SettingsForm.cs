using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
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
        private readonly ComboBox _skins = new ComboBox();
        private readonly TextBox _name = new TextBox();
        private readonly Label _hint = new Label();
        private readonly Button _crop = new Button();
        private readonly Button _clear = new Button();
        private List<Skin> _available = new List<Skin>();
        private Skin _skin;
        private bool _unreadable;
        private Picture _picture;
        private string _path = "";
        private float _x = .5f, _y = .5f, _zoom = 1f;
        private const int DesignWidth = 468;
        private const int DesignHeight = 704;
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
            AddLabel("皮肤", 17);
            _skins.Location = new Point(70, 15); _skins.Width = 210;
            _skins.DropDownStyle = ComboBoxStyle.DropDownList;
            _skins.SelectionChangeCommitted += SelectFromList;
            var folder = new Button { Text = "打开目录", Location = new Point(288, 12), Width = 90 };
            folder.Click += OpenFolder;
            var refresh = new Button { Text = "刷新", Location = new Point(384, 12), Width = 60 };
            refresh.Click += (a, b) => RefreshSkins();
            Controls.Add(_skins); Controls.Add(folder); Controls.Add(refresh);
            AddLabel("选择皮肤会套用其配色、构图和图片浓度。", 46);
            _preview.Bounds = new Rectangle(24, 76, 420, 84);
            _preview.BackColor = Color.FromArgb(225, 229, 237);
            _preview.Paint += PaintPreview;
            Controls.Add(_preview);

            var pick = new Button { Text = "选择图片…", Location = new Point(24, 170), Width = 136 };
            pick.Click += ChoosePicture;
            _crop.Text = "重新取景"; _crop.Location = new Point(166, 170); _crop.Width = 136;
            _crop.Click += (a, b) => { if (Crop(_picture, _x, _y, _zoom)) UpdatePictureControls(); };
            _clear.Text = "清除图片"; _clear.Location = new Point(308, 170); _clear.Width = 136;
            _clear.Click += (a, b) => ClearPicture();
            Controls.Add(pick); Controls.Add(_crop); Controls.Add(_clear);

            AddCheck(_autoColor, "自动取色", 24, 215, s.AutoColor);
            AddLabel("手动配色", 213, 150);
            _theme.Location = new Point(228, 212); _theme.Width = 216;
            _theme.DropDownStyle = ComboBoxStyle.DropDownList;
            _theme.Items.AddRange(Theme.Names);
            _theme.SelectedIndex = s.Theme >= 0 && s.Theme < Theme.Names.Length ? s.Theme : 0;
            Controls.Add(_theme);
            AddSlider(_pictureOpacity, "图片浓度", 250, 0, s.PictureOpacity);
            AddLabel("另存名称", 290);
            _name.Location = new Point(150, 288); _name.Width = 294; _name.MaxLength = 48;
            _hint.Bounds = new Rectangle(24, 316, 420, 26);
            _hint.TextAlign = ContentAlignment.MiddleLeft;
            _hint.AutoEllipsis = true; _hint.UseMnemonic = false;
            Controls.Add(_name); Controls.Add(_hint);

            AddSlider(_cardOpacity, "背景不透明度", 352, 0, s.CardOpacity);
            AddSlider(_opacity, "整体不透明度", 392, 30, s.Opacity);

            AddLabel("字号（pt）", 432);
            _font.Location = new Point(150, 430); _font.Width = 110;
            _font.Minimum = 12; _font.Maximum = 48; _font.DecimalPlaces = 1;
            _font.Value = (decimal)s.FontSize;
            Controls.Add(_font);
            AddLabel("歌词校时（ms）", 472);
            _offset.Location = new Point(150, 470); _offset.Width = 110;
            _offset.Minimum = -10000; _offset.Maximum = 10000; _offset.Increment = 100;
            _offset.Value = s.LyricsOffsetMs;
            Controls.Add(_offset);
            AddLabel("正值提前，负值延后", 472, 274);

            AddCheck(_karaoke, "逐字染色", 24, 516, s.Karaoke);
            AddCheck(_showNext, "显示下一句 / 翻译", 250, 516, s.ShowNext);
            AddCheck(_showHeader, "显示歌曲信息与律动点", 24, 556, s.ShowHeader);
            AddCheck(_showProgress, "显示歌曲进度条", 250, 556, s.ShowProgress);
            AddCheck(_hideStop, "停止播放时隐藏", 24, 596, s.HideOnStop);
            AddCheck(_hidePause, "暂停时隐藏", 250, 596, s.HideOnPause);

            _theme.SelectedIndexChanged += (a, b) => UpdatePictureControls();
            _theme.SelectionChangeCommitted += (a, b) =>
            {
                // Choosing another palette leaves a named plain preset without modifying its file.
                if (_skin != null && !_skin.HasImage && _theme.SelectedIndex != _skin.Palette)
                    ClearPicture();
            };
            _autoColor.CheckedChanged += (a, b) => UpdatePictureControls();
            _pictureOpacity.ValueChanged += (a, b) => UpdatePictureControls();
            _font.ValueChanged += (a, b) => _preview.Invalidate();
            _karaoke.CheckedChanged += (a, b) => _preview.Invalidate();
            _showNext.CheckedChanged += (a, b) => _preview.Invalidate();
            try { _available = SkinStore.Scan(SkinStore.Folder); }
            catch (Exception)
            {
                _unreadable = string.IsNullOrEmpty(s.PicturePath) && !string.IsNullOrEmpty(s.SkinFile);
                Shown += (a, b) => Warn("无法读取皮肤目录，请检查后刷新。");
            }
            _path = s.PicturePath ?? "";
            if (_path.Length > 0)
            {
                try { _picture = Picture.Load(_path); _name.Text = Path.GetFileNameWithoutExtension(_path); }
                catch (Exception) { /* Keep the original path until explicitly replaced or cleared. */ }
            }
            else
            {
                var initial = s.FindSkin(_available);
                if (initial != null && !ApplySkin(initial))
                    _unreadable = true;
            }
            FillList();
            UpdatePictureControls();

            var ok = new Button { Text = "确定", Location = new Point(252, 652), Width = 90, DialogResult = DialogResult.OK };
            var cancel = new Button { Text = "取消", Location = new Point(354, 652), Width = 90, DialogResult = DialogResult.Cancel };
            var reset = new Button { Text = "恢复默认", Location = new Point(24, 652), Width = 110 };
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
                Skin selected = _skin;
                if (selected != null && !selected.HasImage && selected.Palette != _theme.SelectedIndex)
                    selected = null;
                if (NeedsSave())
                {
                    try { selected = SaveCopy(); }
                    catch (Exception)
                    {
                        b.Cancel = true;
                        DialogResult = DialogResult.None;
                        Warn("皮肤未保存。请检查名称和目录写入权限，或改用较小的图片。");
                        _name.Focus();
                        return;
                    }
                }
                if (selected != null) _s.SelectSkin(selected);
                else
                {
                    if (!_unreadable) _s.SkinFile = "";
                    _s.Theme = _theme.SelectedIndex;
                    _s.PicturePath = _path;
                    _s.PictureOpacity = _pictureOpacity.Value;
                    _s.AutoColor = _autoColor.Checked;
                }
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
            foreach (var combo in new[] { _theme, _skins })
                try { var st = combo.DropDownStyle; combo.DropDownStyle = ComboBoxStyle.DropDown; combo.DropDownStyle = st; } catch { }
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
                    if (c is Button || c is TrackBar || c == _preview || c == _hint)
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

        private void Warn(string message)
        {
            MessageBox.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private void OpenFolder(object sender, EventArgs e)
        {
            try
            {
                string folder = Picture.LocalPath(SkinStore.Folder);
                Directory.CreateDirectory(folder);
                using (System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(folder) { UseShellExecute = true })) { }
            }
            catch (Exception) { Warn("无法打开皮肤目录，请检查访问权限。"); }
        }

        private void FillList()
        {
            _skins.BeginUpdate();
            try
            {
                _skins.Items.Clear();
                _skins.Items.Add("纯色模式");
                foreach (var skin in _available) _skins.Items.Add(skin);
                if (_skin != null) _skins.SelectedItem = _skin;
                else if (_unreadable) _skins.SelectedIndex = _skins.Items.Add("原皮肤不可用");
                else if (_path.Length > 0 || _picture != null)
                    _skins.SelectedIndex = _skins.Items.Add(_path.Length > 0 ? "原本地图片" : "新图片（待保存）");
                else _skins.SelectedIndex = 0;
            }
            finally { _skins.EndUpdate(); }
        }

        private void RefreshSkins()
        {
            List<Skin> found;
            try { found = SkinStore.Scan(SkinStore.Folder); }
            catch (Exception) { Warn("无法读取皮肤目录，请检查后刷新。"); return; }
            if (_skin != null)
            {
                var current = found.Find(item => string.Equals(item.FileName, _skin.FileName, StringComparison.OrdinalIgnoreCase));
                if (NeedsSave())
                {
                    // Preserve the in-memory image and its edit baseline across a directory refresh.
                    if (current == null) _skin = null;
                    else found[found.IndexOf(current)] = _skin;
                }
                else if (current == null) ClearPicture();
                else if (!ApplySkin(current)) { Warn("当前皮肤无法读取，已保留原预览。"); return; }
            }
            else if (_unreadable)
            {
                var original = _s.FindSkin(found);
                if (original != null) ApplySkin(original);
            }
            _available = found;
            FillList();
            UpdatePictureControls();
        }

        private void SelectFromList(object sender, EventArgs e)
        {
            if (_skins.SelectedIndex == 0) { ClearPicture(); return; }
            var skin = _skins.SelectedItem as Skin;
            if (skin == null) return;
            bool loaded = ApplySkin(skin);
            FillList();
            if (!loaded) Warn("皮肤无法读取，已保留原预览。请检查文件后刷新。");
        }

        private bool ApplySkin(Skin skin)
        {
            Picture picture;
            try { picture = skin.LoadPicture(); }
            catch (Exception) { return false; }
            SetPicture(picture, skin, skin.Name + " 副本");
            _x = skin.X; _y = skin.Y; _zoom = skin.Zoom;
            _theme.SelectedIndex = skin.Palette;
            _autoColor.Checked = skin.AutoColor;
            _pictureOpacity.Value = skin.Opacity;
            UpdatePictureControls();
            return true;
        }

        private void ClearPicture()
        {
            SetPicture(null, null, "");
            _x = _y = .5f; _zoom = 1f;
            FillList();
            UpdatePictureControls();
        }

        private void SetPicture(Picture picture, Skin skin, string name)
        {
            if (_picture != null) _picture.Dispose();
            _picture = picture;
            _skin = skin;
            _unreadable = false;
            _path = "";
            _name.Text = name.Length <= _name.MaxLength ? name : name.Substring(0, _name.MaxLength);

        }

        private void ChoosePicture(object sender, EventArgs e)
        {
            using (var dialog = new OpenFileDialog {
                Title = "选择本地图片（最大 16 MiB，2000 万像素，单边 8192）",
                Filter = "JPG / PNG 图片|*.jpg;*.jpeg;*.png", RestoreDirectory = true })
            {
                Picture next = null;
                try
                {
                    if (dialog.ShowDialog(this) != DialogResult.OK) return;
                    string name = Path.GetFileNameWithoutExtension(dialog.FileName);
                    next = Picture.Load(dialog.FileName);
                    // Reserve some neighbouring pixels for longer lines; users can zoom back to 1x.
                    if (!Crop(next, .5f, .5f, 1.6f)) return;
                    SetPicture(next, null, name);
                    next = null;
                    _autoColor.Checked = true;
                    _pictureOpacity.Value = 55;
                    FillList();
                    UpdatePictureControls();
                }
                catch (Exception)
                {
                    Warn("无法读取图片。请选用本地 JPG 或 PNG，最多 16 MiB、2000 万像素，单边不超过 8192 像素。");
                }
                finally { if (next != null) next.Dispose(); }
            }
        }

        private bool Crop(Picture picture, float x, float y, float zoom)
        {
            try
            {
                using (var dialog = new CropForm(picture.Image, x, y, zoom))
                {
                    if (dialog.ShowDialog(this) != DialogResult.OK) return false;
                    _x = dialog.FocusX; _y = dialog.FocusY; _zoom = dialog.Zoom;
                    return true;
                }
            }
            catch (Exception) { Warn("无法取景，请检查图片。"); return false; }
        }

        private bool NeedsSave()
        {
            if (_picture == null) return false;
            if (_skin == null)
                return _path.Length == 0 || _x != .5f || _y != .5f || _zoom != 1f ||
                    _theme.SelectedIndex != _s.Theme || _autoColor.Checked != _s.AutoColor || _pictureOpacity.Value != _s.PictureOpacity;
            return _x != _skin.X || _y != _skin.Y || _zoom != _skin.Zoom ||
                _theme.SelectedIndex != _skin.Palette || _autoColor.Checked != _skin.AutoColor || _pictureOpacity.Value != _skin.Opacity;
        }

        private Skin SaveCopy()
        {
            string name = _name.Text.Trim();
            if (name.Length == 0) throw new ArgumentException();
            string stem = name;
            foreach (char c in Path.GetInvalidFileNameChars()) stem = stem.Replace(c, '_');
            stem = stem.TrimEnd('.', ' ');
            if (stem.Length == 0) stem = "自选皮肤";
            string folder = Picture.LocalPath(SkinStore.Folder);
            for (int i = 1; i <= 9999; i++)
            {
                string suffix = i == 1 ? "" : " (" + i + ")";
                string path = Path.Combine(folder, stem + suffix + ".lumeskin");
                if (File.Exists(path) || Directory.Exists(path) ||
                    _available.Exists(item => string.Equals(item.Name, name + suffix, StringComparison.OrdinalIgnoreCase))) continue;
                return SkinStore.Save(path, name + suffix, _picture.Image, _theme.SelectedIndex, _autoColor.Checked,
                    _x, _y, _zoom, _pictureOpacity.Value);
            }
            throw new IOException();
        }

        private void UpdatePictureControls()
        {
            _clear.Enabled = _unreadable || _path.Length > 0 || _picture != null;
            _crop.Enabled = _pictureOpacity.Enabled = _autoColor.Enabled = _picture != null;
            _theme.Enabled = _picture == null || !_autoColor.Checked;
            _name.Enabled = NeedsSave();
            if (_name.Enabled) _hint.Text = "确定时另存新皮肤，包含框外画面。重名自动编号。";
            else if (_unreadable) _hint.Text = "无法读取原皮肤。保留文件名，清除图片可改用纯色。";
            else if (_skin != null && !_skin.HasImage) _hint.Text = "经典无图底板。选择其他配色可切换为纯色模式。";
            else if (_skin != null && _skin.Classic) _hint.Text = "经典居中取景。修改后按新版取景方式另存副本。";
            else if (_skin != null) _hint.Text = "修改取景、配色或浓度后可另存。当前：" + _skin.FileName;
            else if (_path.Length > 0) _hint.Text = (_picture == null ? "图片不可用，保留路径：" : "保留原图路径：") + _path;
            else _hint.Text = "选择图片并取景，确定时保存为 .lumeskin 文件。";
            _preview.Invalidate();
        }

        private void PaintPreview(object sender, PaintEventArgs e)
        {
            int w = _preview.Width, h = _preview.Height;
            if (w <= 0 || h <= 0) return;
            float scale = w / 420f;
            var theme = _picture != null && _autoColor.Checked ? _picture.Palette : Theme.Get(_theme.SelectedIndex);
            using (var card = CardArt.Build(w, h, scale, theme, _picture == null ? null : _picture.Image,
                                           _pictureOpacity.Value, _cardOpacity.Value, _x, _y, _zoom,
                                           _skin != null && _skin.Classic && !NeedsSave()))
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
            ClearPicture();
            _pictureOpacity.Value = d.PictureOpacity;
            _autoColor.Checked = d.AutoColor;
            _offset.Value = d.LyricsOffsetMs;
            _theme.SelectedIndex = d.Theme;
            var skin = d.FindSkin(_available);
            if (skin != null && ApplySkin(skin)) FillList();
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
