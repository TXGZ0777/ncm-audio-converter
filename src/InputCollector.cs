using System;
using System.Collections.Generic;
using System.IO;

namespace NcmAudioConverter
{
    internal static class InputCollector
    {
        public static List<string> Expand(IEnumerable<string> paths, out int ignoredCount)
        {
            List<string> result = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            ignoredCount = 0;

            foreach (string rawPath in paths)
            {
                if (String.IsNullOrWhiteSpace(rawPath)) continue;
                string path = rawPath.Trim().Trim('"');

                if (File.Exists(path))
                {
                    if (IsNcm(path)) AddUnique(result, seen, Path.GetFullPath(path));
                    else ignoredCount++;
                    continue;
                }

                if (Directory.Exists(path))
                {
                    Stack<string> stack = new Stack<string>();
                    stack.Push(Path.GetFullPath(path));
                    while (stack.Count > 0)
                    {
                        string dir = stack.Pop();
                        string[] files;
                        try { files = Directory.GetFiles(dir, "*.ncm", SearchOption.TopDirectoryOnly); }
                        catch { files = new string[0]; }

                        Array.Sort(files, StringComparer.CurrentCultureIgnoreCase);
                        for (int i = 0; i < files.Length; i++)
                        {
                            if (IsNcm(files[i])) AddUnique(result, seen, Path.GetFullPath(files[i]));
                        }

                        string[] subDirs;
                        try { subDirs = Directory.GetDirectories(dir); }
                        catch { subDirs = new string[0]; }

                        for (int i = subDirs.Length - 1; i >= 0; i--)
                        {
                            try
                            {
                                FileAttributes attrs = File.GetAttributes(subDirs[i]);
                                if ((attrs & FileAttributes.ReparsePoint) == 0) stack.Push(subDirs[i]);
                            }
                            catch { }
                        }
                    }
                    continue;
                }

                ignoredCount++;
            }
            return result;
        }

        public static bool IsNcm(string path)
        {
            return String.Equals(Path.GetExtension(path), ".ncm", StringComparison.OrdinalIgnoreCase);
        }

        private static void AddUnique(List<string> result, HashSet<string> seen, string path)
        {
            if (seen.Add(path)) result.Add(path);
        }
    }
}
