using System;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace NcmAudioConverter
{
    internal sealed class NcmConverterService
    {
        private readonly object _processLock = new object();
        private Process _currentProcess;
        private volatile bool _cancelRequested;

        public void Cancel()
        {
            _cancelRequested = true;
            lock (_processLock) { TryKill(_currentProcess); }
        }

        public void ResetCancellation() { _cancelRequested = false; }
        public bool IsCancellationRequested { get { return _cancelRequested; } }
        public void PrepareFfmpeg() { FfmpegLocator.EnsureAvailable(); }

        public ConversionOutcome Convert(
            string inputPath,
            string outputDirectory,
            bool asWav,
            bool overwrite,
            Action<int, string> progress)
        {
            string rawTemp = null;
            string convertedTemp = null;
            try
            {
                ThrowIfCancelled();
                if (!File.Exists(inputPath)) return Failure("找不到源文件");
                if (!InputCollector.IsNcm(inputPath)) return Failure("不是 .ncm 文件");
                if (String.IsNullOrWhiteSpace(outputDirectory)) outputDirectory = Path.GetDirectoryName(inputPath);
                if (String.IsNullOrWhiteSpace(outputDirectory)) return Failure("无法确定输出目录");
                Directory.CreateDirectory(outputDirectory);

                string baseName = Path.GetFileNameWithoutExtension(inputPath);
                if (String.IsNullOrEmpty(baseName)) baseName = "audio";
                string extension = asWav ? ".wav" : ".mp3";
                string finalPath = Path.Combine(outputDirectory, baseName + extension);

                if (File.Exists(finalPath) && !overwrite)
                {
                    return new ConversionOutcome
                    {
                        Status = ConversionStatus.Skipped,
                        OutputPath = finalPath,
                        Message = "跳过：同名文件已存在"
                    };
                }

                string token = Guid.NewGuid().ToString("N");
                rawTemp = Path.Combine(outputDirectory, ".ncm_raw_" + token + ".tmp");
                convertedTemp = Path.Combine(outputDirectory, ".ncm_out_" + token + ".tmp");

                Report(progress, 0, "正在读取 NCM 文件头");
                using (FileStream input = new FileStream(inputPath, FileMode.Open, FileAccess.Read, FileShare.Read, 256 * 1024, FileOptions.SequentialScan))
                {
                    NcmContainer container = NcmParser.Parse(input);
                    Report(progress, 3, "正在解密音频");
                    AudioKind kind = NcmParser.DecryptAudio(
                        input,
                        container,
                        rawTemp,
                        delegate(int percent) { Report(progress, 3 + (int)(percent * 0.50), "正在解密音频"); },
                        delegate { return _cancelRequested; });
                    ThrowIfCancelled();

                    if (!asWav && kind == AudioKind.Mp3)
                    {
                        Report(progress, 96, "正在保存 MP3 文件");
                        ReplaceOutput(rawTemp, finalPath, overwrite);
                        Report(progress, 100, "转换完成");
                        return Success(finalPath);
                    }

                    Report(progress, 56, asWav ? "正在转换为 WAV（PCM 16-bit）" : "正在转换为 MP3（320 kbps）");
                    RunFfmpeg(rawTemp, convertedTemp, asWav);
                    ThrowIfCancelled();

                    if (!File.Exists(convertedTemp) || new FileInfo(convertedTemp).Length == 0)
                        return Failure("FFmpeg 没有生成有效的输出文件");

                    Report(progress, 97, "正在写入输出文件");
                    ReplaceOutput(convertedTemp, finalPath, overwrite);
                    Report(progress, 100, "转换完成");
                    return Success(finalPath);
                }
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                if (_cancelRequested) throw new OperationCanceledException();
                return Failure(CleanErrorMessage(ex));
            }
            finally
            {
                TryDelete(rawTemp);
                TryDelete(convertedTemp);
            }
        }

        private void RunFfmpeg(string inputPath, string outputPath, bool asWav)
        {
            string ffmpeg = FfmpegLocator.EnsureAvailable();
            string errorText;
            int exitCode = RunFfmpegOnce(ffmpeg, inputPath, outputPath, asWav, 0, out errorText);
            if (exitCode == 0) return;

            if (!asWav && errorText.IndexOf("sample rate", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                TryDelete(outputPath);
                exitCode = RunFfmpegOnce(ffmpeg, inputPath, outputPath, asWav, 48000, out errorText);
                if (exitCode == 0) return;
            }

            string detail = (errorText ?? String.Empty).Trim();
            if (detail.Length > 600) detail = detail.Substring(0, 600) + "...";
            if (detail.Length == 0) detail = "退出码 " + exitCode;
            throw new InvalidOperationException("FFmpeg 转码失败：" + detail);
        }

        private int RunFfmpegOnce(string ffmpeg, string inputPath, string outputPath, bool asWav, int forcedSampleRate, out string errorText)
        {
            StringBuilder errors = new StringBuilder();
            StringBuilder arguments = new StringBuilder();
            arguments.Append("-hide_banner -loglevel error -nostdin -y -i ");
            arguments.Append(QuoteArgument(inputPath));
            arguments.Append(" -map 0:a:0 -vn -map_metadata -1 ");
            if (forcedSampleRate > 0) arguments.Append("-ar " + forcedSampleRate + " ");
            if (asWav) arguments.Append("-c:a pcm_s16le -f wav ");
            else arguments.Append("-c:a libmp3lame -b:a 320k -f mp3 ");
            arguments.Append(QuoteArgument(outputPath));

            ProcessStartInfo startInfo = new ProcessStartInfo();
            startInfo.FileName = ffmpeg;
            startInfo.Arguments = arguments.ToString();
            startInfo.UseShellExecute = false;
            startInfo.CreateNoWindow = true;
            startInfo.RedirectStandardError = true;
            startInfo.RedirectStandardOutput = false;
            startInfo.StandardErrorEncoding = Encoding.UTF8;
            startInfo.WorkingDirectory = Path.GetDirectoryName(ffmpeg);

            Process process = new Process();
            process.StartInfo = startInfo;
            process.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e)
            {
                if (e.Data != null)
                {
                    lock (errors)
                    {
                        if (errors.Length < 12000) errors.AppendLine(e.Data);
                    }
                }
            };

            try
            {
                process.Start();
                lock (_processLock) { _currentProcess = process; }
                process.BeginErrorReadLine();
                while (!process.WaitForExit(100))
                {
                    if (_cancelRequested)
                    {
                        TryKill(process);
                        process.WaitForExit();
                        throw new OperationCanceledException();
                    }
                }
                process.WaitForExit();
                errorText = errors.ToString();
                return process.ExitCode;
            }
            finally
            {
                lock (_processLock)
                {
                    if (_currentProcess == process) _currentProcess = null;
                }
                process.Dispose();
            }
        }

        private static void ReplaceOutput(string tempPath, string finalPath, bool overwrite)
        {
            if (File.Exists(finalPath))
            {
                if (!overwrite) throw new IOException("同名文件已存在");
                File.Delete(finalPath);
            }
            File.Move(tempPath, finalPath);
        }

        private static ConversionOutcome Success(string outputPath)
        {
            return new ConversionOutcome { Status = ConversionStatus.Done, OutputPath = outputPath, Message = "完成" };
        }

        private static ConversionOutcome Failure(string message)
        {
            return new ConversionOutcome { Status = ConversionStatus.Failed, Message = message };
        }

        private static string CleanErrorMessage(Exception ex)
        {
            if (ex is UnauthorizedAccessException) return "没有权限读写文件或目录";
            if (ex is IOException && String.IsNullOrEmpty(ex.Message)) return "文件读写失败";
            string message = ex.Message;
            if (String.IsNullOrWhiteSpace(message)) message = ex.GetType().Name;
            return message;
        }

        private void ThrowIfCancelled()
        {
            if (_cancelRequested) throw new OperationCanceledException();
        }

        private static void Report(Action<int, string> progress, int percent, string message)
        {
            if (progress != null) progress(percent, message);
        }

        private static void TryDelete(string path)
        {
            if (String.IsNullOrEmpty(path)) return;
            try { if (File.Exists(path)) File.Delete(path); }
            catch { }
        }

        private static void TryKill(Process process)
        {
            if (process == null) return;
            try { if (!process.HasExited) process.Kill(); }
            catch { }
        }

        private static string QuoteArgument(string value)
        {
            if (value == null) return "\"\"";
            StringBuilder result = new StringBuilder();
            result.Append('"');
            int backslashes = 0;
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (c == '\\') backslashes++;
                else if (c == '"')
                {
                    result.Append('\\', backslashes * 2 + 1);
                    result.Append('"');
                    backslashes = 0;
                }
                else
                {
                    if (backslashes > 0) { result.Append('\\', backslashes); backslashes = 0; }
                    result.Append(c);
                }
            }
            if (backslashes > 0) result.Append('\\', backslashes * 2);
            result.Append('"');
            return result.ToString();
        }
    }
}

