using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;

namespace NcmAudioConverter
{
    internal static class FfmpegLocator
    {
        private const string FfmpegResource = "ffmpeg.exe.gz";
        private const string OpenH264Resource = "libopenh264.dll.gz";
        private const long ExpectedFfmpegSize = 22421504L;
        private const long ExpectedOpenH264Size = 973520L;
        private const string VersionFolder = "ffmpeg-n4.4.3";
        private static readonly object Sync = new object();
        private static string _cachedPath;

        public static string EnsureAvailable()
        {
            if (_cachedPath != null && File.Exists(_cachedPath)) return _cachedPath;
            lock (Sync)
            {
                if (_cachedPath != null && File.Exists(_cachedPath)) return _cachedPath;

                string[] roots = new string[]
                {
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    Path.GetTempPath()
                };
                Exception firstError = null;
                for (int i = 0; i < roots.Length; i++)
                {
                    string root = roots[i];
                    if (String.IsNullOrEmpty(root)) continue;
                    try
                    {
                        string baseDir = Path.Combine(root, "NcmAudioConverter");
                        string binDir = Path.Combine(baseDir, VersionFolder);
                        Directory.CreateDirectory(binDir);

                        string ffmpegPath = Path.Combine(binDir, "ffmpeg.exe");
                        string openH264Path = Path.Combine(binDir, "libopenh264.dll");
                        ExtractIfNeeded(FfmpegResource, ffmpegPath, ExpectedFfmpegSize);
                        ExtractIfNeeded(OpenH264Resource, openH264Path, ExpectedOpenH264Size);
                        _cachedPath = ffmpegPath;
                        return _cachedPath;
                    }
                    catch (Exception ex)
                    {
                        if (firstError == null) firstError = ex;
                    }
                }

                string reason = firstError == null ? "未知错误" : firstError.Message;
                throw new InvalidOperationException("无法释放音频转码组件：" + reason, firstError);
            }
        }

        private static void ExtractIfNeeded(string resourceName, string targetPath, long expectedSize)
        {
            if (File.Exists(targetPath) && new FileInfo(targetPath).Length == expectedSize) return;

            string tempPath = targetPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (Stream resource = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName))
                {
                    if (resource == null)
                        throw new InvalidOperationException("程序内缺少音频转码组件：" + resourceName);
                    using (GZipStream gzip = new GZipStream(resource, CompressionMode.Decompress))
                    using (FileStream output = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        gzip.CopyTo(output);
                        output.Flush(true);
                    }
                }

                if (new FileInfo(tempPath).Length != expectedSize)
                    throw new IOException("音频转码组件解压不完整");

                if (File.Exists(targetPath)) File.Delete(targetPath);
                File.Move(tempPath, targetPath);
            }
            finally
            {
                try { if (File.Exists(tempPath)) File.Delete(tempPath); }
                catch { }
            }
        }
    }
}
