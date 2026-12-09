using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Formula.CommandLine;
using Xunit;

namespace Tests
{
    /// <summary>
    /// Golden-file tests. Each folder under Tst/Tests that has a testconfig.txt describes a
    /// command line session ("arg:" lines); its acc_0.txt holds the accepted console output.
    /// The session is replayed on a fresh CommandInterface and compared with the accepted output.
    /// A folder is skipped if it has no "arg:" lines or contains a skip.txt (which states the reason).
    /// Set FORMULA_UPDATE_ACCEPTED=1 to rewrite the acc_0.txt files from the actual output.
    /// </summary>
    [Collection("FormulaCollection")]
    public class AcceptanceTests
    {
        private static readonly string TstRoot = FindTstRoot();

        private static string FindTstRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "Tst", "Tests")))
            {
                dir = dir.Parent;
            }

            Assert.True(dir != null, "AcceptanceTests: could not locate Tst/Tests above " + AppContext.BaseDirectory);
            return Path.Combine(dir.FullName, "Tst", "Tests");
        }

        public static IEnumerable<object[]> Cases()
        {
            return Directory.EnumerateFiles(TstRoot, "testconfig.txt", SearchOption.AllDirectories)
                .Select(f => Path.GetDirectoryName(f))
                .Where(d => ReadSwitches(Path.Combine(d, "testconfig.txt")).Length > 0)
                .Where(d => !File.Exists(Path.Combine(d, "skip.txt")))
                .Select(d => Path.GetRelativePath(TstRoot, d).Replace('\\', '/'))
                .OrderBy(d => d, StringComparer.Ordinal)
                .Select(d => new object[] { d });
        }

        /// <summary>
        /// Joins the "arg:" lines of a testconfig.txt into one switch string (-cmd: "args" -cmd2 ...).
        /// </summary>
        public static string ReadSwitches(string configFile)
        {
            return string.Join(" ", File.ReadAllLines(configFile)
                .Where(l => l.StartsWith("arg:"))
                .Select(l => l.Substring(4).Trim()));
        }

        /// <summary>
        /// Runs a switch string the way the command line program does and returns the console transcript.
        /// </summary>
        public static string RunSession(string dir, string switches)
        {
            var chooser = new TestChooser();
            var sink = new TestSink(chooser);
            var cwd = Environment.CurrentDirectory;
            var stdout = Console.Out;
            try
            {
                Environment.CurrentDirectory = dir;
                //// Some output (e.g. proof trees) is written directly to the console.
                Console.SetOut(sink.Writer);
                using (var ci = new CommandInterface(sink, chooser))
                {
                    bool isExit, isNonInteractive;
                    Assert.True(ci.DoOptions(switches, out isExit, out isNonInteractive));
                    ci.Cancel();
                }
            }
            finally
            {
                Console.SetOut(stdout);
                Environment.CurrentDirectory = cwd;
            }

            return Normalize(sink.RawOutput, dir);
        }

        private static readonly Regex TimingRx = new Regex(@"^\d+([.,]\d+)?s\.", RegexOptions.Compiled);
        private static readonly Regex AssemblyPathRx = new Regex(@"\([^()]*[/\\]Core\.dll\)", RegexOptions.Compiled);
        private static readonly Regex TookRx = new Regex(@"^(Parsing|Visiting) text took: \d+$", RegexOptions.Compiled);

        /// <summary>
        /// Removes everything that legitimately differs between machines and runs:
        /// line endings, trailing blanks, absolute paths, timings, the location of Core.dll, the folder tree of loaded programs and the date / duration columns of the task table.
        /// </summary>
        private static string Normalize(string text, string dir)
        {
            text = text.Replace("\r\n", "\n");
            text = text.Replace(dir.Replace('\\', '/') + "/", "").Replace(dir + Path.DirectorySeparatorChar, "");
            //// Inside a printed string literal the backslashes of a Windows path are escaped.
            text = text.Replace(dir.Replace("\\", "\\\\") + "\\\\", "");

            //// On Linux and macOS extract re-installs the source program under the env:// scheme; on Windows it stays a file.
            foreach (var file in Directory.EnumerateFiles(dir, "*.4ml"))
            {
                text = text.Replace("env://" + Path.GetFileName(file), Path.GetFileName(file));
            }

            var lines = new List<string>();
            bool inTaskTable = false, inFileTree = false;
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.TrimEnd();
                if (TookRx.IsMatch(line))
                {
                    continue;
                }

                line = TimingRx.Replace(line, "0.00s.");
                line = AssemblyPathRx.Replace(line, "(Core.dll)");
                if (line.StartsWith("(Cached) "))
                {
                    //// Whether a dependency is recompiled or taken from the cache differs between platforms.
                    line = "(Compiled) " + line.Substring("(Cached) ".Length);
                }
                if (line.StartsWith(" Id | Kind"))
                {
                    inTaskTable = true;
                }
                else if (line.Length == 0)
                {
                    inTaskTable = false;
                }

                if (line == "Programs in file root")
                {
                    inFileTree = true;
                }
                else if (line.Length == 0)
                {
                    inFileTree = false;
                }
                else if (inFileTree)
                {
                    //// The tree shows the absolute location of the loaded files. Keep only the
                    //// folders that hold files and the files themselves, without indentation.
                    var entry = line.TrimStart();
                    if (entry.StartsWith("+--") && !entry.EndsWith("file(s)]"))
                    {
                        continue;
                    }

                    line = " " + entry;
                }

                if (inTaskTable)
                {
                    //// Keep Id, Kind, Status and Result; drop Started and Duration. Column widths depend on the dropped cells.
                    var cells = line.Split('|');
                    if (cells.Length >= 4)
                    {
                        line = cells[0].Contains("--")
                            ? "----|----|----|----"
                            : string.Join(" | ", cells.Take(4).Select(c => c.Trim()));
                    }
                }

                lines.Add(line);
            }

            return string.Join("\n", lines).Trim('\n') + "\n";
        }

        private static string ReadAccepted(string accFile, string dir)
        {
            var sb = new StringBuilder();
            foreach (var line in File.ReadAllLines(accFile))
            {
                if (line.StartsWith("OUT: "))
                {
                    sb.Append(line.Substring(5)).Append('\n');
                }
                else if (line.StartsWith("OUT:"))
                {
                    sb.Append('\n');
                }
            }

            return Normalize(sb.ToString(), dir);
        }

        private static void WriteAccepted(string accFile, string actual)
        {
            var sb = new StringBuilder();
            sb.Append("=================================\n");
            sb.Append("         Console output          \n");
            sb.Append("=================================\n");
            foreach (var line in ("\n" + actual.TrimEnd('\n')).Split('\n'))
            {
                sb.Append("OUT: ").Append(line).Append('\n');
            }

            sb.Append("OUT: \n");
            sb.Append("EXIT: 0\n");
            //// Keep the line endings of an existing accepted file.
            var text = sb.ToString();
            if (File.Exists(accFile) && File.ReadAllText(accFile).Contains("\r\n"))
            {
                text = text.Replace("\n", "\r\n");
            }

            File.WriteAllText(accFile, text);
        }

        [Theory]
        [MemberData(nameof(Cases))]
        public void TestAcceptedOutput(string testCase)
        {
            //// GetFullPath makes the separators uniform (the case name uses '/'), so that paths in the output can be removed.
            var dir = Path.GetFullPath(Path.Combine(TstRoot, testCase));
            var accFile = Path.Combine(dir, "acc_0.txt");
            var actual = RunSession(dir, ReadSwitches(Path.Combine(dir, "testconfig.txt")));
            if (Environment.GetEnvironmentVariable("FORMULA_UPDATE_ACCEPTED") == "1")
            {
                WriteAccepted(accFile, actual);
                return;
            }

            var dump = Environment.GetEnvironmentVariable("FORMULA_ACTUAL_DIR");
            if (!string.IsNullOrEmpty(dump))
            {
                Directory.CreateDirectory(dump);
                File.WriteAllText(Path.Combine(dump, testCase.Replace('/', '_') + ".txt"), actual);
            }

            Assert.True(File.Exists(accFile), "No accepted output; run once with FORMULA_UPDATE_ACCEPTED=1 and review " + accFile);
            Assert.Equal(ReadAccepted(accFile, dir), actual);
        }
    }
}
