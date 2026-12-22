using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace MusicBeePlugin
{
    internal static class EditorTests
    {
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        private static T Field<T>(object obj, string key)
        {
            return (T)obj.GetType().GetField(key, Hidden).GetValue(obj);
        }
        private static object Invoke(object obj, string method, params object[] args)
        {
            return obj.GetType().GetMethod(method, Hidden).Invoke(obj, args);
        }
        private static void Finish(SettingsForm form, DialogResult result)
        {
            form.DialogResult = result;
            var args = new FormClosingEventArgs(CloseReason.UserClosing, false);
            Invoke(form, "OnFormClosing", args);
            if (args.Cancel) throw new Exception("Unexpected editor failure");
        }
        public static void Run()
        {
            using (var image = new Bitmap(1200, 800))
            using (var crop = new CropForm(image, .5f, .5f, 2f))
            {
                var modes = Field<RadioButton[]>(crop, "_modes");
                var basic = (RectangleF)Invoke(crop, "Source");
                modes[2].Checked = true;
                var wide = (RectangleF)Invoke(crop, "Source");
                modes[3].Checked = true;
                var tall = (RectangleF)Invoke(crop, "Source");
                if (basic.Width >= wide.Width || basic.Height >= tall.Height || Math.Abs(basic.Height-wide.Height) > .01)
                    throw new Exception("Crop mode sampling");
                var area = (RectangleF)Invoke(crop, "Overview");
                var click = new MouseEventArgs(MouseButtons.Left, 1, (int)(area.X+area.Width*.33), (int)(area.Y+area.Height*.65), 0);
                Invoke(crop, "BeginDrag", null, click);
                Invoke(crop, "EndDrag", null, click);
                if (Math.Abs(crop.FocusX-.33)>.02 || Math.Abs(crop.FocusY-.65)>.02) throw new Exception("Focus");
                Invoke(crop, "ChangeZoom", 10);
                if (Math.Abs(crop.Zoom-2.1)>.01) throw new Exception("Zoom");
                crop.DialogResult = DialogResult.Cancel;
            }
            var s = new Settings();
            var skins = SkinStore.Scan(SkinStore.Folder);
            var plain = s.FindSkin(skins);
            if (File.Exists(Path.Combine("LumeLyrics", "Skins", "01-deepseek.lumeskin")))
            {
                if (plain == null || plain.FileName != "01-deepseek.lumeskin") throw new Exception("Missing default preset");
                s.SelectSkin(plain);
                using (var form = new SettingsForm(s))
                {
                    Finish(form, DialogResult.OK);
                    if (s.SkinFile != plain.FileName || s.AutoColor || s.PictureOpacity != 0)
                        throw new Exception("No-image preset did not survive saving");
                }
                using (var form = new SettingsForm(s))
                {
                    Field<ComboBox>(form, "_theme").SelectedIndex = 1;
                    Finish(form, DialogResult.OK);
                    if (s.SkinFile != "" || s.Theme != 1) throw new Exception("Manual palette ignored");
                }
            }
            const string source = "HD-03-sansai.lumeskin";
            if (!File.Exists(Path.Combine("LumeLyrics", "Skins", source))) return;
            var first = skins.Find(item => item.FileName == source);
            if (first == null) throw new Exception("Missing editor preset: " + source);
            s.SelectSkin(first);
            var name = Guid.NewGuid().ToString("N");
            string target = Path.Combine(SkinStore.Folder, name + ".lumeskin");
            if (File.Exists(target)) throw new Exception("Unexpected test name collision");
            using (var form = new SettingsForm(s))
            {
                Field<TrackBar>(form, "_pictureOpacity").Value = 37;
                Field<TextBox>(form, "_name").Text = name;
                Finish(form, DialogResult.Cancel);
            }
            if (File.Exists(target) || s.PictureOpacity != first.Opacity) throw new Exception("Cancel mutated skin");
            using (var form = new SettingsForm(s))
            {
                Field<TrackBar>(form, "_pictureOpacity").Value = 37;
                Field<TextBox>(form, "_name").Text = name;
                Finish(form, DialogResult.OK);
            }
            if (!File.Exists(target) || s.SkinFile != Path.GetFileName(target) || s.PictureOpacity != 37) throw new Exception("Save copy");
            using (var form = new SettingsForm(s))
            {
                File.Delete(target);
                Invoke(form, "RefreshSkins");
                if (Field<Picture>(form, "_picture") != null) throw new Exception("Deleted active skin not released");
                File.Copy(first.PackagePath, target);
                try
                {
                    Invoke(form, "RefreshSkins");
                    bool found = false;
                    foreach (var item in Field<ComboBox>(form, "_skins").Items)
                        if (item is Skin && ((Skin)item).FileName == Path.GetFileName(target)) found = true;
                    if (!found) throw new Exception("Imported skin not listed");
                }
                finally { File.Delete(target); }
            }
        }
    }
}
