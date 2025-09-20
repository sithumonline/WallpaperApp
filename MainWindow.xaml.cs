using System;
using System.ComponentModel;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Win32;

namespace WallpaperApp
{
    public partial class MainWindow : Window
    {
        private static readonly HttpClient http = new HttpClient();

        public MainWindow() => InitializeComponent();

        private async void OnSetWallpaper(object sender, RoutedEventArgs e)
        {
            SetBtn.IsEnabled = false;
            StatusText.Text = "Downloading...";
            try
            {
                var url = UrlBox.Text.Trim();
                var localPath = await DownloadToTempAsync(url);

                var style = ((System.Windows.Controls.ComboBoxItem)StyleBox.SelectedItem).Content.ToString();
                SetWallpaperStyle(style);

                ApplyWallpaper(localPath);

                StatusText.Text = $"Done ✓  ({localPath})";
            }
            catch (Exception ex)
            {
                StatusText.Text = "Error";
                MessageBox.Show(ex.ToString(), "Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                SetBtn.IsEnabled = true;
            }
        }

        private static async Task<string> DownloadToTempAsync(string url)
        {
            var name = Path.GetFileName(new Uri(url).AbsolutePath);
            if (string.IsNullOrWhiteSpace(name) || name.Contains(".") == false)
                name = "wallpaper.jpg";

            var path = Path.Combine(Path.GetTempPath(), $"wallpaper_{Guid.NewGuid():N}_{name}");

            using var resp = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
            resp.EnsureSuccessStatusCode();
            await using var fs = File.Create(path);
            await resp.Content.CopyToAsync(fs);

            return path;
        }

        private static void SetWallpaperStyle(string style)
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop", writable: true)
                          ?? throw new InvalidOperationException("Cannot open Desktop registry key.");

            // Map WPF combo text -> Windows values
            switch (style)
            {
                case "Fill": key.SetValue("WallpaperStyle", "10"); key.SetValue("TileWallpaper", "0"); break;
                case "Fit": key.SetValue("WallpaperStyle", "6"); key.SetValue("TileWallpaper", "0"); break;
                case "Stretch": key.SetValue("WallpaperStyle", "2"); key.SetValue("TileWallpaper", "0"); break;
                case "Center": key.SetValue("WallpaperStyle", "0"); key.SetValue("TileWallpaper", "0"); break;
                case "Tile": key.SetValue("WallpaperStyle", "0"); key.SetValue("TileWallpaper", "1"); break;
                case "Span": key.SetValue("WallpaperStyle", "22"); key.SetValue("TileWallpaper", "0"); break; // multi-monitor
            }
        }

        private static void ApplyWallpaper(string path)
        {
            const int SPI_SETDESKWALLPAPER = 0x0014;
            const int SPIF_UPDATEINIFILE = 0x01;
            const int SPIF_SENDCHANGE = 0x02;

            if (!File.Exists(path))
                throw new FileNotFoundException("Downloaded file not found", path);

            if (!SystemParametersInfo(SPI_SETDESKWALLPAPER, 0, path, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE))
                throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool SystemParametersInfo(int uAction, int uParam, string lpvParam, int fuWinIni);
    }
}
