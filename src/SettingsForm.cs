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
        private readonly Label _opacityVal = new Label();
        private readonly TrackBar _cardOpacity = new TrackBar();
        private readonly Label _cardOpacityVal = new Label();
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
            ClientSize = new Size(430, 474);
            _opacity.AutoSize = _cardOpacity.AutoSize = false;
            _opacity.Height = _cardOpacity.Height = 44;
            BackColor = Color.FromArgb(250, 250, 252);

            int y = 20;

            AddLabel("主题", y); _theme.Location = new Point(150, y - 2); _theme.Width = 240;
            _theme.DropDownStyle = ComboBoxStyle.DropDownList;
            _theme.Items.AddRange(new object[] { "DeepSeek 蓝", "Kimi 墨", "三色绘恋", "MyGO × Ave Mujica", "影之刃零", "丝之歌", "悲恸之海" });
            _theme.SelectedIndex = Math.Max(0, Math.Min(6, s.Theme));
            Controls.Add(_theme); y += 40;

            AddLabel("字号（pt）", y); _font.Location = new Point(150, y - 2); _font.Width = 100;
            _font.Minimum = 14; _font.Maximum = 48; _font.DecimalPlaces = 0;
            _font.Value = (decimal)Math.Max(14f, Math.Min(48f, s.FontSize));
            Controls.Add(_font); y += 40;

            AddLabel("不透明度", y); _opacity.Location = new Point(150, y - 8); _opacity.Width = 200;
            _opacity.Minimum = 30; _opacity.Maximum = 100; _opacity.TickFrequency = 10; _opacity.Value = s.Opacity;
            _opacity.ValueChanged += (a, b) => _opacityVal.Text = _opacity.Value + "%";
            _opacityVal.Location = new Point(360, y + 2); _opacityVal.AutoSize = true;
            _opacityVal.Text = s.Opacity + "%";
            Controls.Add(_opacity); Controls.Add(_opacityVal); y += 52;

            AddLabel("背景不透明度", y); _cardOpacity.Location = new Point(150, y - 8); _cardOpacity.Width = 200;
            _cardOpacity.Minimum = 0; _cardOpacity.Maximum = 100; _cardOpacity.TickFrequency = 10; _cardOpacity.Value = s.CardOpacity;
            _cardOpacity.ValueChanged += (a, b) => _cardOpacityVal.Text = _cardOpacity.Value + "%";
            _cardOpacityVal.Location = new Point(360, y + 2); _cardOpacityVal.AutoSize = true;
            _cardOpacityVal.Text = s.CardOpacity + "%";
            Controls.Add(_cardOpacity); Controls.Add(_cardOpacityVal); y += 52;

            AddCheck(_karaoke, "逐字染色（Karaoke）", ref y, s.Karaoke);
            AddCheck(_showNext, "显示下一句 / 翻译", ref y, s.ShowNext);
            AddCheck(_showHeader, "显示歌曲信息与律动点", ref y, s.ShowHeader);
            AddCheck(_showProgress, "显示歌曲进度条", ref y, s.ShowProgress);
            AddCheck(_hideStop, "停止播放时隐藏", ref y, s.HideOnStop);
            AddCheck(_hidePause, "暂停时隐藏", ref y, s.HideOnPause);

            var ok = new Button { Text = "确定", Location = new Point(180, ClientSize.Height - 46), Width = 90, DialogResult = DialogResult.OK };
            var cancel = new Button { Text = "取消", Location = new Point(280, ClientSize.Height - 46), Width = 90, DialogResult = DialogResult.Cancel };
            var reset = new Button { Text = "恢复默认", Location = new Point(60, ClientSize.Height - 46), Width = 100 };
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
                    if (c is Label || c is CheckBox) continue; // AutoSize tracks the new font.
                    c.Width = Display.Pixels(r.Width, dpi);
                    if (c is Button || c is TrackBar) c.Height = Display.Pixels(r.Height, dpi);
                }

                // On short screens keep the bottom buttons accessible by scrolling.
                var content = new Size(Display.Pixels(430, dpi), Display.Pixels(474, dpi));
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
                foreach (var font in _fonts.Values) font.Dispose();
                _fonts.Clear();
            }
        }

        private void AddLabel(string text, int y)
        {
            var l = new Label { Text = text, Location = new Point(24, y + 2), AutoSize = true };
            Controls.Add(l);
        }

        private void AddCheck(CheckBox box, string text, ref int y, bool value)
        {
            box.Text = text;
            box.Checked = value;
            box.AutoSize = true;
            box.Location = new Point(26, y);
            Controls.Add(box);
            y += 32;
        }

        private void ApplyDefaultsToControls()
        {
            var d = new Settings();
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
