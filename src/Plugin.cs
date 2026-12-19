using System;
using System.IO;
using System.Windows.Forms;

namespace MusicBeePlugin
{
    public partial class Plugin
    {
        internal static void Log(string message)
        {
            try
            {
                File.AppendAllText(Path.Combine(Path.GetTempPath(), "LumeLyrics.log"),
                    DateTime.Now.ToString("HH:mm:ss.fff") + " " + message + "\r\n");
            }
            catch
            {
                // ignore logging failures
            }
        }

        internal MusicBeeApiInterface Api;
        internal Settings Settings;

        private readonly PluginInfo _about = new PluginInfo();
        private OverlayForm _form;
        private ToolStripItem _viewItem;

        private string SettingsPath
        {
            get
            {
                try { return Path.Combine(Api.Setting_GetPersistentStoragePath(), "lumeLyrics.conf"); }
                catch { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "lumeLyrics.conf"); }
            }
        }

        public PluginInfo Initialise(IntPtr apiInterfacePtr)
        {
            Log("Initialise enter");
            Api = new MusicBeeApiInterface();
            Api.Initialise(apiInterfacePtr);

            _about.PluginInfoVersion = PluginInfoVersion;
            _about.Name = "Lume Lyrics";
            _about.Description = "桌面歌词：圆角卡片、逐字染色、四套主题";
            _about.Author = "Huangjw69";
            _about.TargetApplication = "";
            _about.Type = PluginType.General;
            _about.VersionMajor = 1;
            _about.VersionMinor = 3;
            _about.Revision = 5;
            _about.MinInterfaceVersion = MinInterfaceVersion;
            _about.MinApiRevision = MinApiRevision;
            _about.ReceiveNotifications = ReceiveNotificationFlags.PlayerEvents;
            _about.ConfigurationPanelHeight = 0;

            Settings = Settings.Load(SettingsPath);
            Log("Initialise ok, api=" + Api.ApiRevision + ", settings=" + SettingsPath);
            return _about;
        }

        // Clicking "Configure" in MusicBee's plugin list opens the same dialog.
        public bool Configure(IntPtr panelHandle)
        {
            if (_form != null) _form.OpenSettingsDialog();
            return true;
        }

        public void SaveSettings()
        {
            if (Settings == null) return;
            Settings.Save(SettingsPath);
        }

        public void Close(PluginCloseReason reason)
        {
            try
            {
                if (_form != null)
                {
                    _form.Close();
                    _form.Dispose();
                    _form = null;
                }
            }
            catch
            {
                // ignore
            }
            SaveSettings();
        }

        public void Uninstall()
        {
            try
            {
                if (File.Exists(SettingsPath)) File.Delete(SettingsPath);
            }
            catch
            {
                // ignore
            }
        }

        public void ReceiveNotification(string sourceFileUrl, NotificationType type)
        {
            try
            {
                switch (type)
                {
                    case NotificationType.PluginStartup:
                        Application.EnableVisualStyles();
                        Application.SetCompatibleTextRenderingDefault(false);
                        Startup();
                        break;
                    case NotificationType.NowPlayingLyricsReady:
                    case NotificationType.TagsChanged:
                    case NotificationType.TrackChanged:
                        if (_form != null) _form.InvalidateLyrics();
                        break;
                }
            }
            catch (Exception ex)
            {
                Log("ReceiveNotification: " + ex);
                try { Api.MB_Trace("LumeLyrics: " + ex); } catch { }
            }
        }

        private void ShowOverlay()
        {
            using (new DpiScope())
            {
                _form = new OverlayForm(this);
                _form.Show();
                if (Settings.Hidden) _form.Hide();
            }
        }

        private void Startup()
        {
            Log("Startup()");
            var host = Control.FromHandle(Api.MB_GetWindowHandle());
            if (host == null)
            {
                ShowOverlay();
                return;
            }

            host.BeginInvoke(new Action(() =>
            {
                try
                {
                    Log("creating OverlayForm");
                    ShowOverlay();

                    _viewItem = Api.MB_AddMenuItem("mnuView/Lume Lyrics", "显示 / 隐藏 Lume Lyrics",
                        (s, e) => { if (_form != null) _form.ToggleHidden(); });
                    Api.MB_AddMenuItem("mnuView/Lume Lyrics 解锁", "解除锁定：关闭鼠标穿透，恢复拖动与右键菜单（也可单击托盘图标）",
                        (s, e) => { if (_form != null) _form.SetLocked(false); });
                    Api.MB_AddMenuItem("mnuView/Lume Lyrics 锁定", "锁定位置：歌词条鼠标穿透，点击落到下面的窗口",
                        (s, e) => { if (_form != null) _form.SetLocked(true); });
                    Log("OverlayForm shown");
                }
                catch (Exception ex)
                {
                    Log("Startup UI: " + ex);
                }
            }));
        }

        public string[] GetProviders() { return null; }
    }
}
