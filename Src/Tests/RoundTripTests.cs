using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Formula.API;
using Microsoft.Formula.API.Nodes;
using Xunit;

namespace Tests
{
    /// <summary>
    /// Parses every model file of the repository, prints the AST and parses the printed text again.
    /// The second print must equal the first one, i.e. the printer writes what the parser reads.
    /// </summary>
    [Collection("FormulaCollection")]
    public class RoundTripTests
    {
        private static readonly string RepoRoot = FindRepoRoot();

        private static string FindRepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "Tst", "Tests")))
            {
                dir = dir.Parent;
            }

            return dir == null ? throw new DirectoryNotFoundException("Tst/Tests not found") : dir.FullName;
        }

        public static IEnumerable<object[]> ModelFiles()
        {
            return new[] { Path.Combine("Tst", "Tests"), Path.Combine("Doc", "Samples") }
                .Select(d => Path.Combine(RepoRoot, d))
                .Where(Directory.Exists)
                .SelectMany(d => Directory.EnumerateFiles(d, "*.4ml", SearchOption.AllDirectories))
                .Select(f => Path.GetRelativePath(RepoRoot, f).Replace('\\', '/'))
                .OrderBy(f => f, StringComparer.Ordinal)
                .Select(f => new object[] { f });
        }

        internal static string Print(AST<Node> ast)
        {
            var sw = new StringWriter();
            ast.Print(sw);
            return sw.ToString().Replace("\r\n", "\n");
        }

        internal static ParseResult ParseText(string text, string name = "roundtrip.4ml")
        {
            var task = Factory.Instance.ParseText(new ProgramName(name), text);
            task.Wait();
            return task.Result;
        }

        [Theory]
        [MemberData(nameof(ModelFiles))]
        public void PrintedProgramParsesToTheSameProgram(string file)
        {
            var task = Factory.Instance.ParseFile(new ProgramName(Path.Combine(RepoRoot, file)));
            task.Wait();
            if (!task.Result.Succeeded)
            {
                //// Some test inputs are syntactically wrong on purpose.
                return;
            }

            var first = Print(task.Result.Program);
            var dumpDir = Environment.GetEnvironmentVariable("FORMULA_ACTUAL_DIR");
            if (!string.IsNullOrEmpty(dumpDir))
            {
                //// Same switch as the golden tests: keep what was printed, to inspect a failure.
                Directory.CreateDirectory(dumpDir);
                File.WriteAllText(Path.Combine(dumpDir, file.Replace('/', '_') + ".printed.4ml"), first);
            }

            var reparsed = ParseText(first, Path.GetFileName(file));
            Assert.True(
                reparsed.Succeeded,
                "The printed program does not parse: " + string.Join("; ", reparsed.Flags.Select(f => string.Format("({0}, {1}) {2}", f.Span.StartLine, f.Span.StartCol, f.Message))));

            var second = Print(reparsed.Program);
            Assert.Equal(first, second);
        }
    }
}
