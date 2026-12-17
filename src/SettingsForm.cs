using System;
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

        public SettingsForm(Settings s)
        {
            _s = s;
            Text = "Lume Lyrics 设置";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(430, 474);
            Font = new Font("Microsoft YaHei UI", 9.5f);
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
