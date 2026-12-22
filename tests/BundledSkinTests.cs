using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace MusicBeePlugin
{
    internal static class BundledSkinTests
    {
        private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;
        private static T Read<T>(object owner, string name)
        {
            return (T)owner.GetType().GetField(name, Hidden).GetValue(owner);
        }

        public static void Run()
        {
            var presets = new[] {
                new { File = "01-deepseek", Name = "DeepSeek 蓝", Palette = 0, Classic = true, HasImage = false, AutoColor = false },
                new { File = "02-kimi", Name = "Kimi 黑", Palette = 1, Classic = true, HasImage = false, AutoColor = false },
                new { File = "08-mygo-ave-mujica", Name = "MyGO × Ave Mujica", Palette = 7, Classic = true, HasImage = true, AutoColor = false },
                new { File = "HD-03-sansai", Name = "三色绘恋 · 教室全景", Palette = 2, Classic = false, HasImage = true, AutoColor = false },
                new { File = "HD-04-sea", Name = "悲恸之海 · 浪涌", Palette = 6, Classic = false, HasImage = true, AutoColor = false },
                new { File = "HD-05-phantom", Name = "影之刃零 · 斗笠", Palette = 4, Classic = false, HasImage = true, AutoColor = false },
                new { File = "Mygo_AveMujica", Name = "Mygo/AveMujica", Palette = 2, Classic = false, HasImage = true, AutoColor = true }
            };
            var catalog = SkinStore.Scan(SkinStore.Folder);
            var settings = new Settings();
            var config = Path.Combine("build", Guid.NewGuid().ToString("N") + ".conf");
            var plugin = new Plugin { Settings = settings };
            plugin.Api.NowPlaying_GetFileUrl = () => "test:skin";
            plugin.Api.NowPlaying_GetFileTag = key => "";
            plugin.Api.NowPlaying_GetLyrics = () => "[00:00]晚风吹过山海\n[00:04]月光落在窗台\n[00:08]等春天来时我们再一起去看海";
            plugin.Api.Player_GetPosition = () => 2500;
            plugin.Api.NowPlaying_GetDuration = () => 16000;
            try
            {
                foreach (var expected in presets)
                {
                    string file = expected.File + ".lumeskin";
                    if (!File.Exists(Path.Combine("LumeLyrics", "Skins", file))) continue;
                    var skin = catalog.Find(item => item.FileName == file);
                    if (skin == null || skin.Palette != expected.Palette || skin.Name != expected.Name || skin.AutoColor != expected.AutoColor)
                        throw new Exception("Skin metadata mismatch: " + file);
                    if (skin.HasImage != expected.HasImage || skin.Classic != expected.Classic)
                        throw new Exception("Unexpected image or style: " + file);
                    settings.SelectSkin(skin);
                    settings.Save(config);
                    var saved = Settings.Load(config);
                    if (saved.FindSkin(catalog) != skin || settings.PicturePath != "" ||
                        saved.Theme != expected.Palette || saved.AutoColor != expected.AutoColor)
                        throw new Exception("Skin round trip: " + file);
                    using (var overlay = new OverlayForm(plugin))
                    {
                        if (overlay.IsHandleCreated || (Read<Picture>(overlay, "_picture") != null) != skin.HasImage)
                            throw new Exception("Incorrect artwork state: " + file);
                        var draw = typeof(OverlayForm).GetMethod("UpdateFrame", Hidden);
                        draw.Invoke(overlay, new object[] { 0L });
                        draw.Invoke(overlay, new object[] { 200L });
                        if (Read<Bitmap>(overlay, "_background") == null || Read<Skin>(overlay, "_skin").FileName != file)
                            throw new Exception("Overlay selection: " + file);
                        if (Environment.GetEnvironmentVariable("LUME_CAPTURE") == "1")
                            Read<Bitmap>(overlay, "_canvas").Save(Path.Combine("build", expected.File + ".png"), ImageFormat.Png);
                    }
                    using (var form = new SettingsForm(settings))
                    {
                        var list = Read<ComboBox>(form, "_skins");
                        if (Read<Button>(form, "_crop").Enabled != skin.HasImage ||
                            Read<TrackBar>(form, "_pictureOpacity").Enabled != skin.HasImage ||
                            Read<CheckBox>(form, "_autoColor").Enabled != skin.HasImage)
                            throw new Exception("Unexpected editor controls: " + file);
                        if (list.Text != expected.Name || Read<CheckBox>(form, "_autoColor").Checked != expected.AutoColor ||
                            (bool)typeof(SettingsForm).GetMethod("NeedsSave", Hidden).Invoke(form, null))
                            throw new Exception("Settings initial state: " + file);
                    }
                }
                settings.SkinFile = "missing-" + Guid.NewGuid().ToString("N") + ".lumeskin";
                using (var missing = new OverlayForm(plugin))
                    if (Read<Picture>(missing, "_picture") != null) throw new Exception("Deleted skin resurrected");
                settings.SelectSkin(null);
                settings.Save(config);
                if (Settings.Load(config).SkinFile.Length != 0) throw new Exception("Plain mode was not retained");
            }
            finally { if (File.Exists(config)) File.Delete(config); }
        }
    }
}
