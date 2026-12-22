using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MusicBeePlugin
{
    internal sealed class CropForm : Form
    {
        private sealed class Canvas : Control
        {
            public Canvas()
            {
                DoubleBuffered = true;
                ResizeRedraw = true;
                BackColor = Color.FromArgb(27, 32, 43);
                Cursor = Cursors.Cross;
                AccessibleName = "图片选区，方向键移动焦点，加减键缩放";
            }

            protected override bool IsInputKey(Keys keyData)
            {
                Keys key = keyData & Keys.KeyCode;
                return (key >= Keys.Left && key <= Keys.Down) || base.IsInputKey(keyData);
            }
        }

        public float FocusX { get; private set; }
        public float FocusY { get; private set; }
        public float Zoom { get; private set; }

        private readonly Bitmap _image;
        private readonly Canvas _view = new Canvas();
        private readonly Label _hint = new Label { Text = "点击定焦，拖动选区或按方向键移动。滚轮或 + / − 缩放。" };
        private readonly Label _amount = new Label { TextAlign = ContentAlignment.MiddleCenter };
        private readonly TrackBar _slider = new TrackBar { Minimum = 100, Maximum = 800, SmallChange = 5,
            LargeChange = 25, AutoSize = false, TickStyle = TickStyle.None, AccessibleName = "缩放百分比" };
        private readonly RadioButton[] _modes = { new RadioButton { Text = "短句" },
            new RadioButton { Text = "标准", Checked = true }, new RadioButton { Text = "长句" },
            new RadioButton { Text = "大字" } };
        private readonly Button _reset = new Button { Text = "重置居中(&R)" };
        private readonly Button _ok = new Button { Text = "确定", DialogResult = DialogResult.OK };
        private readonly Button _cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel };
        private readonly List<Font> _fonts = new List<Font>();
        private float _unit = 1;
        private bool _layout, _dragging;
        private Point _start;
        private PointF _anchor, _initial;

        public CropForm(Bitmap image, float x, float y, float zoom)
        {
            if (image == null) throw new ArgumentNullException("image");
            _image = image;
            Text = "歌词背景取景";
            ShowInTaskbar = MaximizeBox = MinimizeBox = false;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Color.FromArgb(247, 249, 252);
            ForeColor = Color.FromArgb(38, 51, 72);
            _hint.TextAlign = ContentAlignment.MiddleLeft;
            _ok.FlatStyle = FlatStyle.Flat;
            _ok.BackColor = Color.FromArgb(34, 93, 179);
            _ok.ForeColor = Color.White;
            Controls.AddRange(new Control[] { _view, _slider, _amount, _hint });
            foreach (var mode in _modes)
            {
                Controls.Add(mode);
                mode.CheckedChanged += delegate { _view.Invalidate(); };
            }
            Controls.AddRange(new Control[] { _reset, _ok, _cancel });
            AcceptButton = _ok;
            CancelButton = _cancel;
            _view.Paint += PaintView;
            _view.MouseDown += BeginDrag;
            _view.MouseMove += DragSelection;
            _view.MouseUp += EndDrag;
            _view.MouseCaptureChanged += delegate { if (!_view.Capture) _dragging = false; };
            _view.GotFocus += delegate { _view.Invalidate(); };
            _view.LostFocus += delegate { _view.Invalidate(); };
            _view.KeyDown += MoveFocus;
            _view.MouseWheel += delegate(object sender, MouseEventArgs e) {
                ChangeZoom(Math.Sign(e.Delta) * 10);
                var handled = e as HandledMouseEventArgs;
                if (handled != null) handled.Handled = true;
            };
            _slider.ValueChanged += delegate {
                if (_slider.Value != (int)Math.Round(Zoom * 100))
                    SetFrame(FocusX, FocusY, _slider.Value / 100f);
            };
            _reset.Click += delegate { SetFrame(.5f, .5f, 1); _view.Focus(); };
            SetFrame(x, y, zoom);
            Arrange(96, Screen.PrimaryScreen.WorkingArea, true);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            var target = Owner == null ? Screen.FromPoint(Cursor.Position).WorkingArea : Owner.Bounds;
            Location = Display.Constrain(target.Location, Size, Screen.FromRectangle(target).WorkingArea, 0);
            Arrange(Display.WindowDpi(this), target, true);
            ActiveControl = _view;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Display.DpiChanged && m.LParam != IntPtr.Zero && !_layout)
            {
                Arrange(m.WParam.ToInt32() & 65535, Display.SuggestedBounds(m.LParam), false);
                m.Result = IntPtr.Zero;
                return;
            }
            base.WndProc(ref m);
        }

        private int Px(int value) { return (int)Math.Round(value * _unit); }

        private void Arrange(int dpi, Rectangle target, bool center)
        {
            _layout = true;
            SuspendLayout();
            try
            {
                var area = Screen.FromRectangle(target).WorkingArea;
                if (!center) Bounds = target;
                int w = area.Width - (Width - ClientSize.Width) - 8;
                int h = area.Height - (Height - ClientSize.Height) - 8;
                _unit = Math.Max(.5f, Math.Min(dpi / 96f, Math.Min(w / 490f, h / 360f)));
                int width = Math.Min(Px(640), w), height = Math.Min(Px(540), h);
                var font = new Font("Microsoft YaHei UI", 14 * _unit, GraphicsUnit.Pixel);
                _fonts.Add(font);
                Font = font;
                ClientSize = new Size(width, height);
                var pos = center ? new Point(target.Left + (target.Width - Width) / 2,
                    target.Top + (target.Height - Height) / 2) : target.Location;
                Location = Display.Constrain(pos, Size, area, 0);
                _hint.SetBounds(Px(16), 0, width - Px(32), Px(38));
                _view.SetBounds(Px(16), Px(38), width - Px(32), height - Px(146));
                int row = height - Px(99);
                for (int i = 0; i < _modes.Length; i++)
                    _modes[i].SetBounds(Px(16 + 64 * i), row, Px(64), Px(32));
                _slider.SetBounds(Px(275), row, width - Px(360), Px(34));
                _amount.SetBounds(width - Px(84), row, Px(68), Px(32));
                row = height - Px(52);
                _reset.SetBounds(Px(16), row, Px(118), Px(36));
                _ok.SetBounds(width - Px(206), row, Px(90), Px(36));
                _cancel.SetBounds(width - Px(106), row, Px(90), Px(36));
            }
            finally { ResumeLayout(); _layout = false; }
        }

        private void SetFrame(float x, float y, float zoom)
        {
            FocusX = Framing.Focus(x);
            FocusY = Framing.Focus(y);
            Zoom = Framing.Magnification(zoom);
            _slider.Value = (int)Math.Round(Zoom * 100);
            _amount.Text = Zoom.ToString("0.00") + "×";
            _view.Invalidate();
        }

        private void ChangeZoom(int delta)
        {
            _slider.Value = Math.Max(100, Math.Min(800, _slider.Value + delta));
        }

        private void MoveFocus(object sender, KeyEventArgs e)
        {
            float step = e.Shift ? .05f : .01f;
            switch (e.KeyCode)
            {
                case Keys.Left: SetFrame(FocusX - step, FocusY, Zoom); break;
                case Keys.Right: SetFrame(FocusX + step, FocusY, Zoom); break;
                case Keys.Up: SetFrame(FocusX, FocusY - step, Zoom); break;
                case Keys.Down: SetFrame(FocusX, FocusY + step, Zoom); break;
                case Keys.Add: case Keys.Oemplus: ChangeZoom(10); break;
                case Keys.Subtract: case Keys.OemMinus: ChangeZoom(-10); break;
                default: return;
            }
            e.SuppressKeyPress = true;
        }

        private int PreviewWidth { get { return _modes[0].Checked ? 300 : _modes[2].Checked ? 660 : 420; } }
        private int PreviewHeight { get { return _modes[3].Checked ? 148 : 84; } }

        private RectangleF Overview()
        {
            float w = _view.Width - Px(24), h = _view.Height - Px(104);
            float k = Math.Min(w / _image.Width, h / _image.Height);
            return new RectangleF((_view.Width - k * _image.Width) / 2, Px(12) + (h - k * _image.Height) / 2,
                k * _image.Width, k * _image.Height);
        }

        private RectangleF Source()
        {
            return Framing.Source(_image.Size, PreviewWidth, PreviewHeight, 1, FocusX, FocusY, Zoom);
        }

        private void BeginDrag(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            _view.Focus();
            var r = Overview();
            if (!r.Contains(e.Location)) return;
            _start = e.Location;
            var src = Source();
            float x = (e.X - r.Left) / r.Width, y = (e.Y - r.Top) / r.Height;
            bool inside = src.Contains(x * _image.Width, y * _image.Height);
            if (!inside) SetFrame(x, y, Zoom);
            _initial = new PointF(FocusX, FocusY);
            // Drag from the visible center even when the saved focus lies at the image edge.
            _anchor = new PointF(inside && src.Width < _image.Width ? (src.X + src.Width / 2) / _image.Width : FocusX,
                inside && src.Height < _image.Height ? (src.Y + src.Height / 2) / _image.Height : FocusY);
            _dragging = _view.Capture = true;
        }

        private void DragSelection(object sender, MouseEventArgs e)
        {
            if (!_dragging) return;
            var r = Overview();
            SetFrame(e.X == _start.X ? _initial.X : _anchor.X + (e.X - _start.X) / r.Width,
                e.Y == _start.Y ? _initial.Y : _anchor.Y + (e.Y - _start.Y) / r.Height, Zoom);
        }

        private void EndDrag(object sender, MouseEventArgs e)
        {
            if (!_dragging || e.Button != MouseButtons.Left) return;
            var r = Overview();
            if (e.Location == _start) SetFrame((e.X - r.Left) / r.Width, (e.Y - r.Top) / r.Height, Zoom);
            else DragSelection(sender, e);
            _dragging = _view.Capture = false;
        }

        private void PaintView(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            var r = Overview();
            if (r.Width <= 0 || r.Height <= 0) return;
            var src = Source();
            float k = r.Width / _image.Width;
            var box = new RectangleF(r.X + src.X * k, r.Y + src.Y * k, src.Width * k, src.Height * k);
            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
            g.DrawImage(_image, r);
            using (var mask = new Region(r))
            using (var shade = new SolidBrush(Color.FromArgb(146, 8, 13, 22)))
            {
                mask.Exclude(box);
                g.FillRegion(shade, mask);
            }
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var line = new Pen(Color.FromArgb(94, 226, 213), 2 * _unit))
                g.DrawRectangle(line, box.X, box.Y, box.Width, box.Height);
            float cx = r.X + FocusX * r.Width, cy = r.Y + FocusY * r.Height;
            g.FillEllipse(Brushes.White, cx - Px(4), cy - Px(4), Px(8), Px(8));
            g.DrawEllipse(Pens.Black, cx - Px(4), cy - Px(4), Px(8), Px(8));
            float s = Math.Min((_view.Width - Px(24)) / (float)PreviewWidth, Px(70) / (float)PreviewHeight);
            var preview = new RectangleF((_view.Width - PreviewWidth * s) / 2,
                _view.Height - Px(46) - PreviewHeight * s / 2, PreviewWidth * s, PreviewHeight * s);
            g.DrawImage(_image, preview, src, GraphicsUnit.Pixel);
            if (_view.Focused) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(_view.ClientRectangle, -2, -2),
                Color.White, _view.BackColor);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) foreach (var font in _fonts) font.Dispose();
        }
    }
}
