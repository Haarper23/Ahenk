using System;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Ahenk.Services.Media
{
    internal sealed class LocalAudioService : IDisposable
    {
        readonly MediaPlayer player = new MediaPlayer();
        long discontinuityGeneration = 1;

        public bool IsActive { get; private set; }
        public bool IsPaused { get; private set; }
        public string LocalPath { get; private set; }
        public bool IsDemo { get { return IsActive && LocalPath == null; } }
        public long DiscontinuityGeneration { get { return discontinuityGeneration; } }
        public double Position { get { return player.Position.TotalSeconds; } }
        public double Duration
        {
            get
            {
                if (!IsActive) return 0;
                return player.NaturalDuration.HasTimeSpan
                    ? player.NaturalDuration.TimeSpan.TotalSeconds
                    : (LocalPath == null ? 24 : 0);
            }
        }

        public event Action PlaybackFailed;

        public LocalAudioService()
        {
            player.MediaEnded += delegate
            {
                if (!IsActive) return;
                if (LocalPath != null)
                {
                    IsPaused = true;
                    player.Position = TimeSpan.Zero;
                    player.Pause();
                }
                else
                {
                    player.Position = TimeSpan.Zero;
                    player.Play();
                    discontinuityGeneration++;
                }
            };

            player.MediaFailed += delegate
            {
                if (!IsActive) return;
                IsPaused = true;
                var handler = PlaybackFailed;
                if (handler != null) handler();
            };
        }

        public ImageSource Open(string path, bool demoFile)
        {
            player.Stop();
            discontinuityGeneration++;
            IsActive = true;
            LocalPath = demoFile ? null : path;
            IsPaused = false;

            ImageSource cover = null;
            if (demoFile)
            {
                using (var stream = typeof(LocalAudioService).Assembly.GetManifestResourceStream("Ahenk.Kiyida.jpg"))
                {
                    if (stream != null)
                    {
                        var bmp = new BitmapImage();
                        bmp.BeginInit();
                        bmp.CacheOption = BitmapCacheOption.OnLoad;
                        bmp.StreamSource = stream;
                        bmp.EndInit();
                        bmp.Freeze();
                        cover = bmp;
                    }
                }
            }

            player.Open(new Uri(path));
            player.Play();
            return cover;
        }

        public void TogglePlayback()
        {
            if (!IsActive) return;
            if (IsPaused) player.Play();
            else player.Pause();
            IsPaused = !IsPaused;
        }

        public void SkipBy(double seconds)
        {
            if (!IsActive) return;
            double max = Math.Max(0, Duration - 0.2);
            double next = Math.Max(0, Math.Min(max, player.Position.TotalSeconds + seconds));
            player.Position = TimeSpan.FromSeconds(next);
            discontinuityGeneration++;
        }

        public void Close()
        {
            player.Close();
            discontinuityGeneration++;
            IsActive = false;
            LocalPath = null;
            IsPaused = false;
        }

        public void Dispose()
        {
            player.Close();
        }
    }
}
