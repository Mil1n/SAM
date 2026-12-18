using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SAM.Shared
{
    internal static class Downloads
    {
        private static readonly HttpClient Http = new(new HttpClientHandler
        {
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
        })
        {
            Timeout = TimeSpan.FromSeconds(15),
            MaxResponseContentBufferSize = 16 * 1024 * 1024
        };

        public static async Task<byte[]> GetAsync(string url, CancellationToken token)
        {
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    using var response = await Http.GetAsync(url, token).ConfigureAwait(false);
                    response.EnsureSuccessStatusCode();
                    return await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                }
                catch (HttpRequestException) when (attempt == 0) { }
                catch (OperationCanceledException) when (attempt == 0 && !token.IsCancellationRequested) { }
                await Task.Delay(500, token).ConfigureAwait(false);
            }
        }
    }

    // Only the visible items request images. Limit outstanding work when scrolling quickly.
    internal sealed class Artwork : IDisposable
    {
        private readonly Control _view;
        private readonly CancellationTokenSource _stop = new();
        private readonly Dictionary<string, Bitmap> _images = new();
        private readonly Queue<string> _order = new();
        private readonly HashSet<string> _loading = new();
        private readonly Dictionary<string, DateTime> _failed = new();
        private bool _disposed;

        public Artwork(Control view) => _view = view;

        public Bitmap Get(string url)
        {
            if (_disposed || string.IsNullOrEmpty(url)) return null;
            if (_images.TryGetValue(url, out var image)) return image;
            if (_loading.Count < 6 && (!_failed.TryGetValue(url, out var retry) || retry < DateTime.UtcNow)
                && _loading.Add(url))
                Load(url, _stop.Token);
            return null;
        }

        private async void Load(string url, CancellationToken token)
        {
            try
            {
                var image = await Task.Run(() => ReadAsync(url, token), token);
                if (token.IsCancellationRequested) { image.Dispose(); return; }
                if (_order.Count >= 128)
                {
                    var first = _order.Dequeue();
                    _images[first].Dispose();
                    _images.Remove(first);
                }
                _images[url] = image;
                _order.Enqueue(url);
                _failed.Remove(url);
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is OperationCanceledException ||
                ex is IOException || ex is ArgumentException || ex is UnauthorizedAccessException ||
                ex is OutOfMemoryException || ex is System.Runtime.InteropServices.ExternalException)
            {
                _failed[url] = DateTime.UtcNow.AddMinutes(2);
            }
            finally
            {
                _loading.Remove(url);
                if (!_disposed && !_view.IsDisposed) _view.Invalidate();
            }
        }

        private static async Task<Bitmap> ReadAsync(string url, CancellationToken token)
        {
            using var sha = SHA256.Create();
            var name = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(url))).Replace("-", "");
            var cache = Path.Combine("artwork", name);
            var file = Path.Combine(Preferences.DirectoryPath, cache);
            if (File.Exists(file) && File.GetLastWriteTimeUtc(file) > DateTime.UtcNow.AddDays(-30))
            {
                try { return Decode(File.ReadAllBytes(file)); }
                catch (Exception e) when (e is IOException || e is ArgumentException || e is OutOfMemoryException) { }
            }
            var bytes = await Downloads.GetAsync(url, token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            var image = Decode(bytes);
            Preferences.Write(cache, bytes);
            return image;
        }

        private static Bitmap Decode(byte[] bytes)
        {
            using var input = new MemoryStream(bytes, false);
            using var source = Image.FromStream(input);
            int width = Math.Min(source.Width, 520);
            int height = Math.Max(1, (int)Math.Min(260, (long)source.Height * width / source.Width));
            return new Bitmap(source, width, height);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _stop.Cancel();
            _stop.Dispose();
            foreach (var image in _images.Values) image.Dispose();
            _images.Clear();
        }
    }
}
