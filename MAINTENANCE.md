# Maintenance notes

Notes for maintainers: dependency workarounds, known issues and open tasks.
Last updated 2026-12-09 (upgrade to .NET 8/10/11, Z3 5.5.0, Antlr 4.13.1; golden tests enabled).

## Toolchain

| Component | Version | Notes |
|---|---|---|
| .NET target frameworks | net8.0, net10.0, net11.0 | Building all targets needs the .NET 11 SDK; running a target needs its runtime. |
| Z3 (`Microsoft.Z3`) | 5.5.0 | From the Z3 GitHub release through a local NuGet feed, see below. |
| Antlr (`Antlr4.Runtime.Standard`) | 4.13.1 | Parser in `Src/Core/API/Parser` generated with the 4.13.1 tool. |

## Z3 package

Z3 has not published a release to nuget.org since 4.12.2 (checked 2026-12-08). The 4.12.2
package only ships native libraries for win-x64 and osx-x64, so it cannot be used on Linux or
Apple Silicon. Every Z3 GitHub release, however, includes a complete NuGet package
(`Microsoft.Z3.<version>.nupkg`) with natives for win/linux/osx on x64 and arm64.

The build therefore uses a local feed:

- `nuget.config` adds the source `Ext/Z3/nuget` and maps the package id `Microsoft.Z3` to it
  (all other packages come from nuget.org).
- `Bld/fetch-z3.sh` downloads the release package into `Ext/Z3/nuget` and verifies its SHA-256.
  `Ext/Z3/` is gitignored, so the package is never committed.
- Restore fails with `NU1301` (local source does not exist) or `NU1101` (package not found)
  if the script has not been run.

### Setting it up by hand (e.g. Windows without bash)

1. Download `Microsoft.Z3.5.5.0.nupkg` from
   <https://github.com/Z3Prover/z3/releases/tag/z3-5.5.0>.
2. Optionally verify it: SHA-256 `363adc26030acc8e7d7ea50beff529aa31610dd19eb4116646dde395e1255619`
   (`shasum -a 256 <file>` on macOS, `Get-FileHash <file>` in PowerShell).
3. Put it in `Ext/Z3/nuget/` at the repository root (create the folder).
4. Build as usual. If an older Z3 was restored before, run `dotnet nuget locals all --clear`
   or delete `~/.nuget/packages/microsoft.z3/5.5.0` first.

### Moving to a newer Z3

1. Pick the release on <https://github.com/Z3Prover/z3/releases> and note the `sha256:` digest
   GitHub shows for `Microsoft.Z3.<version>.nupkg`.
2. Update `Z3_VERSION` and `Z3_SHA256` in `Bld/fetch-z3.sh`, the `Microsoft.Z3` version in
   `Src/Core/Core.csproj`, and `z3Version`/`z3Hash` in `formula.nix` (SRI form:
   `sha256-` + base64 of the digest); run the script and the tests.

### When Z3 publishes to nuget.org again

Check with `curl -s https://api.nuget.org/v3-flatcontainer/microsoft.z3/index.json`. If the new
package contains `runtimes/{linux-x64,osx-arm64,...}/native` (list it with `unzip -l`), remove the
`z3-local` source and its `packageSourceMapping` entry from `nuget.config`, the CI "Fetch Z3"
steps, `Bld/fetch-z3.sh`, and the Z3 section of the README.

## Nix build

`flake.nix` exposes the CLI as `packages.<system>.default` (and `defaultPackage` for older Nix);
`formula.nix` builds `Src/CommandLine/CommandLine.csproj` for net10.0 with the .NET 10 SDK and
runtime from nixpkgs, for x64 or ARM64 depending on the host.

- **NuGet lock:** `deps.json` pins every NuGet package except Z3. Regenerate it whenever a
  `PackageReference` changes: `nix build .#default.fetch-deps && ./result deps.json`.
- **Z3:** `formula.nix` fetches the GitHub release package by URL and hash (`z3Version`/`z3Hash`;
  the hash is the SHA-256 from `Bld/fetch-z3.sh` in SRI form). The Nix build replaces the repo's
  NuGet sources with its own offline source, so Z3 is provided through `buildInputs`. For
  `fetch-deps`, which keeps `nuget.config`, the package is also copied into `Ext/Z3/nuget`.
- **Verified (2026-12-08):** builds with 0 warnings and solves models on aarch64-darwin
  (native Nix 2.36) and on aarch64-linux and x86_64-linux (in Docker). x86_64-darwin is untested.

Without a local Nix install (or to build for Linux from a Mac), the Linux build can be checked in Docker. On macOS the Docker VM
emulates x86_64, so both Linux systems can be built:

```bash
docker run -d --name formula-nix -v formula-nix-store:/nix -v "$PWD":/src -w /src nixos/nix sleep infinity
docker exec formula-nix sh -c 'printf "experimental-features = nix-command flakes\nsandbox = false\nfilter-syscalls = false\nbuild-users-group =\n" >> /etc/nix/nix.conf; git config --global --add safe.directory /src'
docker exec formula-nix nix build -L .#defaultPackage.aarch64-linux
docker exec formula-nix nix build -L --option extra-platforms x86_64-linux .#defaultPackage.x86_64-linux
```

`build-users-group =` makes builds run as root: as the unprivileged `nixbld` user the .NET CLI
fails in this container with `IOException ... 'NuGet-Migrations'`. The flake only sees files
known to git, so `git add` new files before building.

## Tests and coverage

Tests live in `Src/Tests` (xUnit). Besides the hand-written test classes there are golden-file
tests (`AcceptanceTests.cs`): every folder under `Tst/Tests` with a `testconfig.txt` is a command
line session (its `arg:` lines are the switches passed to the CLI) and `acc_0.txt` is the accepted
console output. The session is replayed in-process through `CommandInterface.DoOptions` and
compared after removing timings, dates and absolute paths.

- **Add a case:** create a folder with `tests.4ml` and `testconfig.txt`, run the tests once with
  `FORMULA_UPDATE_ACCEPTED=1`, then review the generated `acc_0.txt` by hand before committing.
- **Other test classes:** `RoundTripTests` parses every `.4ml` file under `Tst/Tests` and
  `Doc/Samples`, prints it and checks that the printed text parses to the same program;
  `AstConstructionTests` builds a program with the `Builder` and with the `Factory` and compares it
  with the parsed source. `Tst/Tests/Generators/CSharp` is the golden output of `generate`.
- **Inspect a failure:** set `FORMULA_ACTUAL_DIR=<dir>` to get the actual transcripts as files.
- **Skip a case:** put a `skip.txt` stating the reason in its folder. Currently skipped:
  `Parsers/RenderErrors` and `Parsers/PostRenderErrors` (need the unbuilt ListParser plugin) and
  `TypeSystem/UnificationSat` (see the linter item under open tasks).
- **Coverage:** from `Src/Tests` run
  `dotnet test Tests.csproj -f net11.0 -p:Platform=<x64|ARM64> --settings coverage.runsettings --collect:"XPlat Code Coverage"`.
  The settings exclude the Antlr-generated parser. Measured 2026-12-09 on hand-written code:
  62.4% of lines and 55.5% of branches (41.3% / 35.1% before the golden tests were enabled).
  The target is 95-100% branch coverage; see the open tasks for what is left.

## Known issues and workarounds

### Z3 .NET binding: `ConstructorList` finalizer crash

- **Symptom:** the process (in practice the xUnit test host) dies with no managed exception at a
  random point after a few solves. A .NET crash report
  (`DOTNET_DbgEnableMiniDump=1 DOTNET_EnableCrashReport=1`) shows the crash in
  `Microsoft.Z3.ConstructorList.Finalize()` on the GC finalizer thread.
- **Cause (Z3 5.5.0 binding, `src/api/dotnet/ConstructorList.cs`):** the finalizer calls
  `Native.Z3_del_constructor_list(Context.nCtx, NativeObject)` without checking that the context is
  still alive. Every other wrapper (`AST`, `Solver`, `Constructor`, ...) takes `lock (Context)` and
  checks `Context.nCtx != IntPtr.Zero` first. `Context.MkDatatypeSorts` creates these objects as
  temporaries. If the GC finalizes the owning `Context` before them, `nCtx` is zero and native
  code dereferences a null context.
- **Why it hits Formula:** Formula never disposes its Z3 contexts (nothing calls
  `Solver.Dispose()`), so each finished solve leaves a context to the GC, which finalizes it
  together with its leftover `ConstructorList`s in arbitrary order.
- **Workaround:** `Src/Core/Solver/TypeEmbedding/TypeEmbedder.cs` runs
  `GC.Collect(); GC.WaitForPendingFinalizers();` right after `MkDatatypeSorts`, so the temporaries
  are finalized while the context is still reachable. Cost: one full GC per solver set-up.
- **To do:** report this upstream (Z3Prover/z3) with a fix that guards the finalizer like
  `Constructor`'s. Once a fixed Z3 is used, the workaround can be removed.

### Z3 5.x removed `core.minimize_partial`

`Solver.CreateContextAndSolver` used to set this solver parameter; Z3 5.x rejects it as unknown.
It was removed and Z3's default core handling is used. The closest remaining option,
`core.minimize`, performs full (more expensive) core minimisation and was deliberately not used.
Unsat-core output may differ slightly from older releases.

### Interactive prompt needs a terminal

On macOS the CLI starts an interactive prompt that reads keys directly and throws
`InvalidOperationException` when input is piped. Use `-noninteractive` for scripted runs.

### Defects found by the golden tests

Fixed (each has a golden case, mostly `Tst/Tests/Solving/Values` and `Tst/Tests/Transforms/Graphs`):

- **Wrong solver answers when a rule joins symbolic facts.** `ok :- A(p), B(q), p = q + 4, p + q = 12.`
  over `{ A(x). B(y). }` returned `A(7) B(4)` (`A(9) B(4)` on the original master with Z3 4.8.11).
  When the rule was triggered by `B`, `p` was bound to `y + 4` before `A(p)` met the fact `A(x)`, and
  `CoreRule.Propagate` dropped the equality `x = y + 4`. This fix is also on its own branch off the
  upstream master, `fix-solver-lost-equality`, so it can be sent upstream by itself.
- **Enumeration, range and string typed symbolic values.** Equalities and disequalities between values
  with different Z3 encodings are coerced (`TypeEmbedder.MkEquality`), arithmetic unboxes range and
  union values and adds the range bounds, and solutions are decoded into FORMULA terms instead of
  being printed as Z3 expressions. Unconstrained values print the default member of their type.
- **A failed task** is reported (`Task N failed: ...`, status `Failed` in `ls tasks`) by `solve`,
  `extract`, `truth` and `proof` instead of rethrowing its exception.
- **`proof` on a relabeled transform output** no longer fails the assert in `ProofTree`.
- **Syntax errors in command arguments** (`query M V(`) are reported as syntax errors with a position.
- **Quoted switch values on Unix** (`formula -l: "file.4ml" -ap: "out = Add(11, M)"`) work: the option
  parser puts back the quotes the shell removed.
- **`extract <apply_id>` on Linux and macOS** no longer registers a second copy of the source program
  under `env://`: an absolute Unix path in a module reference is now a file name.
- A prompt for a choice (`proof`, `solve` without arguments) stops at the end of piped input
  instead of looping forever; `solve` without arguments and without a partial model prints the usage.
- **`generate` threw `ArgumentNullException`** for any type without interfaces (LINQ's `Prepend`
  replaced a null-tolerant helper), i.e. for every domain: C# generation did not work at all.
- **The printer changed the meaning of expressions:** `a / (b * c)` and `a - (b - c)` were printed
  without the parentheses. It also dropped the escapes inside quotations (`$$` and two back quotes),
  so a printed quotation did not parse.
- **`Builder.AddField`, `AddMapDom` and `AddMapCod` always failed** (the field check tested for a
  `Find` node).
- Earlier: the `truth` crash on `_` and malformed goals, 0-based span columns, and the result types of
  `lstGetAt`, `lstFind` and `lstFindAll`.

Not a defect after all: `truth <apply_id> GraphOut.V(11)` does list a term made from a transform
parameter (could not be reproduced), and `solve` without arguments deliberately solves the only
partial model, or asks which one.

Still open:

- **String (and list) operators have no symbolic encoding.** `A(s), strJoin(s, "a") = "ba"` makes the
  solve task fail with `Object reference not set to an instance of an object`; it should be rejected
  with a message that names the operator.
- **`extract <solve_id> <n> <name>` prints the solution but does not install a model** called
  `<name>`; `extract <apply_id> <name>` does. The code that built the model is disabled
  (`#if SOLVER` in `CommandInterface.DoExtract`) and relies on solver output that is no longer kept.
- **`x : Integer + String` in a rule body** is rejected with "The symbol Integer has multiple
  definitions"; a named union type works.
- **`toSymbol("TRUE")` returns the string unchanged** (it only converts constructor applications).

## Open tasks

- [ ] **Raise test coverage to 95-100% of branches.** Done so far: concrete execution (query,
      truth, proof, apply, extract), most CLI commands, every built-in operator on concrete
      values (`Tst/Tests/Operators`), operator misuse errors, and the solver on integers, naturals,
      reals and booleans. Next: the remaining branches of `OpLibrary.cs` (53%; mostly the type
      approximations and the symbolic evaluators), Z3 embeddings for strings, enumerations and
      ranges (basic cases are in `Tst/Tests/Solving/Values`), the rest of `Builder.cs` and
      `Factory.cs` (transforms, machines, configs; 50% and 29%), `Configuration.cs` and plugins,
      `Env.cs`, then per-file branch fill-in. Printing, C# generation and the basic builder / factory
      paths are covered now. Decide first what to do with code that nothing calls (e.g. `ShapeTrie.cs`,
      `LiftedRational.cs`, `ByteMap.cs`, `PartiallyOrderedCollection.cs`, the old GPPG parser in
      `ShiftReduceParserCode.cs` / `Parser.cs`, `OldPrinter.cs`): delete it or exclude it.
- [ ] **Rule linter vs. legacy models.** The linter error "variable with no binding type" rejects
      rules such as `q14 :- x.lft = Tree(...)` that the original FORMULA type-checked. Because of it
      `Tst/Tests/TypeSystem/UnificationSat` no longer compiles (skipped), and in `UnificationUnsat`
      and `InterpretedUnsat` it replaces the original type errors. Decide whether that is intended.
- [ ] **Fix the defects still open under "Defects found by the golden tests".**
- [ ] **Report the Z3 `ConstructorList` finalizer bug upstream** (see above).
- [ ] **Dispose Z3 contexts deterministically.** `Solver.Dispose()` is never called; results keep
      their solver alive for `extract`. Disposing when a task or result is discarded would free
      native memory early. With the binding bug above, the context must outlive the pending
      `ConstructorList` finalizers.
- [ ] **Projects outside `CommandLine.sln`.** Debugger (Avalonia 11 previews) and
      InteractiveKernel (needs the `Src/Kernel/jupyter-core` submodule) still target net6.0 and
      were not updated or built.
- [ ] **macOS CI step `Copy to Liblibz3 MacOS`** and the `LD_LIBRARY_PATH` / `DYLD_LIBRARY_PATH`
      exports in `dotnet.yml` are probably no longer needed: the tests now find the Z3 natives
      without them. Remove after CI confirms.
- [ ] **NuGet tool packages.** `dotnet pack` was not re-tested; the pack items in
      `CommandLine.csproj` point at `net8.0` outputs.
- [ ] **xUnit v3.** Tests use xUnit 2.9.3 (latest v2); moving to `xunit.v3` needs test-code changes.
