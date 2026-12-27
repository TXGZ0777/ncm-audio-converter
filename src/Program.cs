using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace NcmAudioConverter
{
    internal static class Program
    {
        [DllImport("kernel32.dll")]
        private static extern bool AttachConsole(int processId);

        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length > 0 && IsSwitch(args[0], "--cli"))
            {
                return RunCli(args);
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e)
            {
                MessageBox.Show("程序出现未预期错误：\r\n" + e.Exception.Message, "NCM 音频转换器",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            };

            List<string> initialPaths = new List<string>();
            for (int i = 0; i < args.Length; i++)
            {
                if (!String.IsNullOrEmpty(args[i]) && !args[i].StartsWith("--", StringComparison.Ordinal))
                    initialPaths.Add(args[i]);
            }

            Application.Run(new MainForm(initialPaths.ToArray()));
            return 0;
        }

        private static bool IsSwitch(string value, string expected)
        {
            return String.Equals(value, expected, StringComparison.OrdinalIgnoreCase);
        }

        private static int RunCli(string[] args)
        {
            try { AttachConsole(-1); }
            catch { }

            string mode = "mp3";
            string outputDirectory = null;
            bool overwrite = false;
            List<string> inputs = new List<string>();

            for (int i = 1; i < args.Length; i++)
            {
                string arg = args[i];
                if (IsSwitch(arg, "--help") || IsSwitch(arg, "-h") || IsSwitch(arg, "/?"))
                {
                    PrintHelp();
                    return 0;
                }
                if (IsSwitch(arg, "--mode"))
                {
                    if (i + 1 >= args.Length) return CliError("--mode 后需要指定 mp3 或 wav");
                    mode = args[++i].ToLowerInvariant();
                    if (mode != "mp3" && mode != "wav") return CliError("不支持的输出模式：" + mode + "（仅支持 mp3 或 wav）");
                    continue;
                }
                if (IsSwitch(arg, "--output"))
                {
                    if (i + 1 >= args.Length) return CliError("--output 后需要指定输出文件夹");
                    outputDirectory = Path.GetFullPath(args[++i]);
                    continue;
                }
                if (IsSwitch(arg, "--overwrite"))
                {
                    overwrite = true;
                    continue;
                }
                if (arg.StartsWith("--", StringComparison.Ordinal))
                {
                    return CliError("未知参数：" + arg);
                }
                inputs.Add(arg);
            }

            if (inputs.Count == 0) return CliError("没有指定 NCM 文件或文件夹");

            int ignoredCount;
            List<string> files = InputCollector.Expand(inputs, out ignoredCount);
            if (files.Count == 0)
            {
                Console.Error.WriteLine("没有找到可转换的 .ncm 文件。");
                return 2;
            }

            bool asWav = mode == "wav";
            NcmConverterService service = new NcmConverterService();
            try
            {
                service.PrepareFfmpeg();
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("无法启动音频转码组件：" + ex.Message);
                return 1;
            }

            int done = 0;
            int skipped = 0;
            int failed = 0;
            Console.WriteLine("NCM 音频转换器 - 命令行模式");
            Console.WriteLine("输出格式：" + mode.ToUpperInvariant() + "    文件数：" + files.Count);

            for (int i = 0; i < files.Count; i++)
            {
                string input = files[i];
                string targetDirectory = outputDirectory ?? Path.GetDirectoryName(input);
                try
                {
                    ConversionOutcome outcome = service.Convert(input, targetDirectory, asWav, overwrite, null);
                    if (outcome.Status == ConversionStatus.Done)
                    {
                        done++;
                        Console.WriteLine("[成功] " + Path.GetFileName(input) + " -> " + outcome.OutputPath);
                    }
                    else if (outcome.Status == ConversionStatus.Skipped)
                    {
                        skipped++;
                        Console.WriteLine("[跳过] " + Path.GetFileName(input) + "：" + outcome.Message);
                    }
                    else
                    {
                        failed++;
                        Console.Error.WriteLine("[失败] " + Path.GetFileName(input) + "：" + outcome.Message);
                    }
                }
                catch (Exception ex)
                {
                    failed++;
                    Console.Error.WriteLine("[失败] " + Path.GetFileName(input) + "：" + ex.Message);
                }
            }

            Console.WriteLine("完成：成功 " + done + " 个，跳过 " + skipped + " 个，失败 " + failed + " 个。");
            return failed > 0 ? 1 : 0;
        }

        private static int CliError(string message)
        {
            Console.Error.WriteLine("错误：" + message);
            Console.Error.WriteLine("使用 --cli --help 查看命令行用法。");
            return 2;
        }

        private static void PrintHelp()
        {
            Console.WriteLine("NCM 音频转换器命令行用法：");
            Console.WriteLine("  NCM音频转换器.exe --cli [--mode mp3|wav] [--output 文件夹] [--overwrite] <文件或文件夹> [...]");
            Console.WriteLine();
            Console.WriteLine("  --mode mp3    输出 MP3（默认；源为 MP3 时直接无损提取）");
            Console.WriteLine("  --mode wav    输出 WAV（PCM 16-bit）");
            Console.WriteLine("  --output      指定输出文件夹；默认写到每个 NCM 文件所在文件夹");
            Console.WriteLine("  --overwrite   覆盖已存在的同名输出；默认跳过");
            Console.WriteLine();
            Console.WriteLine("直接双击程序即可使用拖放界面；把 NCM 文件拖到程序图标上也会打开界面并加入列表。");
        }
    }
}
