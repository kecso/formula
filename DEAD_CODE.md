# Dead code in FORMULA

Snapshot of branch `test-coverage` at commit 3139ef2 (December 2026). It lists code in
`Src/Core` and `Src/CommandLine` that nothing executes, and sorts it by the most likely
reason, so each group can be checked as either *work that was never finished* or
*something that can be removed*.

## Summary

| Group | What it is | Size | Verdict |
|---|---|---:|---|
| [A](#a-old-parser-superseded) | Old GPPG parser, replaced by ANTLR in 2019 | about 7,100 lines | Leftover, remove |
| [B1](#b1-cardinality-system) | Cardinality system of the solver | 1,473 lines | **Unfinished work**, switched off with a TODO |
| [B2](#b2-search-strategies-and-shape-trie) | Search strategies, shape trie, solver state | 477 lines | **Unfinished work** |
| [B3](#b3-installing-a-solution-as-a-model) | Turning a solution into a model (`extract`) | 320 lines | **Unfinished work**, not wired to the new solver |
| [B4](#b4-machines) | Machine modules | not unreachable, see text | **Unfinished work**, parsed but never compiled |
| [B5](#b5-save-and-reload) | `Program.Save`, `Factory.Reload` | 13 lines | **Unfinished work**, stubs only |
| [B6](#b6-operators-without-a-symbolic-encoding) | Operators the solver cannot encode | missing code | **Unfinished work** |
| [C1](#c1-symbolic-execution-leftovers) | Earlier versions of symbolic-execution code | 470 lines | Leftover |
| [C2](#c2-unused-utility-code) | Collections and helpers nobody uses | 847 lines | Leftover |
| [C3](#c3-smaller-leftovers) | Old `solve` command, unused fields and helpers | 383 lines | Leftover |
| [D1](#d1-debug-aids) | `Debug_Print…` methods | 712 lines | By design |
| [D2](#d2-not-implemented-guards) | 237 `throw new NotImplementedException()` guards | 237 lines | By design |
| [D3](#d3-public-api-nobody-calls) | Public API that no code in this repository calls | 3,108 lines | By design, mostly |
| [E](#e-projects-outside-the-ci-build) | Projects CI does not build | about 9,200 lines | Decide per project |

For scale: the hand-written members of `Core` and `CommandLine` reachable from the
command-line program add up to 71,864 lines.

## How this was measured

A small Roslyn program compiled `Core`, `CommandLine`, `Tests` and the side projects in
memory and recorded which methods, accessors, constructors and fields each member refers
to. A member is then put in the first class that reaches it:

1. **live**: reachable from `CommandLineProgram.Main`.
2. **tests only**: reachable only from `Src/Tests`.
3. **consumers only**: reachable only from `Debugger`, `Kernel`, `Extensions`, `Examples`,
   `More` or `Utilities`.
4. **public, unused**: public (or reachable from something public), but called by nothing
   in the repository.
5. **dead**: not reachable from any of the above.

Overrides and interface implementations count as reachable when the member they implement
is. ANTLR-generated files are left out.

Limits to keep in mind:

- **Reflection is not followed.** Two findings were corrected by hand:
  `OATStrategy.Description`, `SuggestedSettings` and `CreateInstance` are called through
  reflection, and are not listed.
- **Reachable is not the same as used.** A member counts as live as soon as some path of
  calls leads to it, even if that path never runs. B4 and D2 are such cases and were found
  by reading the code.
- **Cross-check.** Line coverage from the 124 tests agrees with the result: no member
  classified as dead has a covered line.

The analyzer is not part of the repository.

## A. Old parser (superseded)

The GPPG/GPLEX parser was replaced by ANTLR ("Partial refactor of grammar to remove stack
overflow with large models", December 2019). `Core.csproj` defines `USE_ANTLR` and removes
the old files from the build, but they are still in the tree.

| File | Lines | State |
|---|---:|---|
| [Parser.cs](Src/Core/API/Parser/Parser.cs) | 1,391 | Excluded from the build |
| [parser.g.cs](Src/Core/API/Parser/parser.g.cs) | 1,529 | Excluded from the build (generated) |
| [lexer.g.cs](Src/Core/API/Parser/lexer.g.cs) | 1,833 | Excluded from the build (generated) |
| [parser.y](Src/Core/API/Parser/parser.y), [lexer.lex](Src/Core/API/Parser/lexer.lex) | 1,047 | Grammar sources of the above |
| [CanUnnDef.cs](Src/Core/Common/Terms/CanUnnDef.cs) | 310 | Excluded from the build; replaced by `AppFreeCanUnn` |
| [ShiftReduceParserCode.cs](Src/Core/API/Parser/ShiftReduceParserCode.cs) | 967 | **Still compiled**, nothing uses it (GPPG runtime) |
| [Factory.cs:1370](Src/Core/API/Base/Factory.cs#L1370) | 4 blocks | `#else` branches of `#if USE_ANTLR` that call the old parser |

**Verdict:** leftover. Nothing here is unfinished; the ANTLR parser is the only one in use.

Two grammar rules of the *new* parser are also unused: `unOp` and `binOp` in
[FormulaParser.g4:626](Src/Core/API/Parser/FormulaParser.g4#L626) are referenced by no other
rule, so `FormulaVisitor.VisitUnOp` and `VisitBinOp` never run.

## B. Unfinished or switched-off functionality

### B1. Cardinality system

[CardSystem.cs](Src/Core/Solver/CardSystem.cs), [Cardinality.cs](Src/Core/Solver/Cardinality.cs),
[CardRange.cs](Src/Core/Solver/CardRange.cs) and `Solver.ExtendPartialModel` compute lower and
upper bounds on how many terms of each type a model needs. They date from 2013 and were the
front end of the original model finder.

The constructor of `Solver` has the calls commented out
([Solver.cs:273](Src/Core/Solver/Solver.cs#L273)):

```csharp
// TODO: reintroduce cardinality system with search heuristics
//// Step 0. Create cardinality system.
//Cardinalities = new CardSystem(partialModel);
...
    // TODO: add this after temporary ConSymbs are supported in the TypeEmbedder
    //ExtendPartialModel();
```

`Solver.Cardinalities` is therefore always null and no `CardSystem` is ever created.
A related TODO is in [SymExecuter.cs:663](Src/Core/Solver/Execution/SymExecuter.cs#L663)
("handle cardinality terms properly").

**Verdict:** unfinished work. The authors intend to bring it back; it is blocked on type
embedder support for temporary constructors.

### B2. Search strategies and shape trie

- **Search strategies.** `Solver` creates an `ISearchStrategy` (default `OATStrategy`) and
  stores it, but nothing ever asks it for a decision. `Solver.GetModel` has no callers,
  and `Solver.GetState` and `OATStrategy.GetNextCmd` only throw `NotImplementedException`.
  The active-strategy setting and the strategy plugin loader work, but the loaded
  strategy has no effect.
- **[ShapeTrie.cs](Src/Core/Solver/Execution/ShapeTrie.cs)** (560 lines). Never
  instantiated. Its last commit is "Initial queries for ShapeTrie. Needs optimization."
  (January 2022).
- **`DecisionStack`, `SymFixpoint`, `SearchState`.** Empty classes of a few lines each,
  from "Towards a 2.0 model finder" (February 2014).

**Verdict:** unfinished work. These are the pieces of a guided search that the current
solver (a single symbolic execution followed by Z3) does not have.

### B3. Installing a solution as a model

`extract <solve_id> <n> <name>` prints a solution but does not add a model to the
environment. The code that would build the model exists in
[SolveResult.cs:110](Src/Core/API/Results/SolveResult.cs#L110)
(`GetOutputModel(int, string, ProgramName, string)`, `BuildFactBody`, `MkSolutionTerms`,
`Parse` and helpers, 320 lines), and the call is still in the command line behind an
undefined symbol ([CommandInterface.cs:843](Src/CommandLine/CommandInterface.cs#L843),
`#if SOLVER`). `BuildFactBody` reads `modelOutputs`, which nothing fills in any more.

**Verdict:** unfinished work. It was written for the old solver and was not connected to
the symbolic one. Already recorded as an open defect in `MAINTENANCE.md`.

### B4. Machines

The grammar, AST nodes (`Machine`, `Update`, `Property`), `Builder`, `Factory` and the
printer all support `machine` modules. The compiler skips them
([Compiler.cs:201](Src/Core/Compiler/Compiler.cs#L201)):

```csharp
if (d.Resource.AST.Node.NodeKind != NodeKind.Domain && ... != NodeKind.Model)
{
    continue; //// Others not implemented yet.
}
```

A machine can be parsed and printed, but it has no semantics: no symbol table, no rules,
no execution. The analyzer reports this code as live because the parser reaches it.

**Verdict:** unfinished work, core functionality that was never implemented.

### B5. Save and reload

[Program.Save and SaveAs](Src/Core/API/Nodes/Program.cs#L82) and
[Factory.Reload](Src/Core/API/Base/Factory.cs#L1511) only throw `NotImplementedException`.
`ReloadResult` is an empty class.

**Verdict:** unfinished work, a planned part of the public API.

### B6. Operators without a symbolic encoding

Not dead code, but the same kind of gap. Of the built-in functions, 37 have no symbolic
evaluator registered in `SymbolTable`: `GCD`, `GCDAll`, `Impl`, `LCM`, `LCMAll`, `Mod`,
`Neg`, `Not`, `Prod`, `Qtnt`, `Sign`, the 6 list functions (`Lst…`), the 4 reflection
functions (`Rfl…`), the 11 string functions, and `ToList`, `ToOrdinal`, `ToNatural`,
`ToString`, `ToSymbol`.
A `solve` whose rules apply one of these to a symbolic value fails. I did not check each
one; some may be handled directly in `TermEncIndex`.

**Verdict:** unfinished work.

## C. Leftovers

### C1. Symbolic-execution leftovers

Code from the 2020–2021 work on symbolic execution that the final version does not call
(28 members, 470 lines). The largest:

- [CoreRule.GetBindings(SymExecuter, …)](Src/Core/Common/Rules/CoreRule.cs#L1292), 134 lines.
  `SymExecuter.GetBindings` is the version in use.
- [Unifier.IsUnifiable(…, out Term, bool)](Src/Core/Common/Rules/Unifier.cs#L142) and `MkMGU`,
  166 lines. The only caller is the cardinality system (B1).
- `SymExecuter.MkSymbolicTerm`, `TermIndex.MkSymbolicConstant`, `FactSet.AddAlias`,
  `FactSet.AddSymbolicFact`: an earlier way of creating symbolic constants.
- `SymExecuter.HasSideConstraint(s)`, `SymElement.ContractSideConstraint`, two `Activation`
  constructors, four `OpLibrary.ValidateUse_Sym…All` validators.

**Verdict:** leftover from refactoring. `Unifier.IsUnifiable` should be kept if B1 is
revived.

### C2. Unused utility code

General-purpose code that nothing calls (103 members with 847 lines of bodies; the table
gives whole-file sizes where the whole file is unused).

| Code | Lines | Note |
|---|---:|---|
| [ByteMap.cs](Src/Core/Common/ByteMap.cs) | 156 | Whole file unused, since 2013 |
| [PartiallyOrderedCollection.cs](Src/Core/Common/PartiallyOrderedCollection.cs) | 279 | Whole file unused, since 2013 |
| [LiftedRational.cs](Src/Core/Common/LiftedRational.cs) | 197 | Whole file unused, since 2013 |
| [GenericMap.cs](Src/Core/Common/GenericMap.cs) | 162 | Whole file unused; added in the 2020 .NET port |
| [EnumerableMethods.cs](Src/Core/Common/Extras/EnumerableMethods.cs) | 121 | 10 unused extension methods |
| [FixedDomMap.cs](Src/Core/Common/FixedDomMap.cs) | 81 | 7 unused members; the class itself is used |
| [EquivalenceRelation.cs](Src/Core/Common/EquivalenceRelation.cs) | 34 | 5 unused members besides the debug printer |
| `Z3Utilities`, `BitMethods`, `MutableTuple`, `DependencyCollection`, `Map`, `Impossible` | 51 | Single unused helpers |

**Verdict:** leftover. None of it is tied to a missing feature.

### C3. Smaller leftovers

- **Old command-line code** (117 lines):
  [CommandInterface.DoSolveOld](Src/CommandLine/CommandInterface.cs#L1436) (an earlier
  `solve` syntax), `ExpandTypeTerm`, `LoadFromSameFolder`, and the constant `UnkSwitchMsg`.
- **Unused private fields and helpers** (47 members, 252 lines), for example `Builder.IsFind`,
  `IsParamType`, `IsUnnDecl`, `IsFolder`, `IsProperty`; `ASTSchema.IsParamType`, `IsAtom`,
  `IsDomOrTrans`; `Optimizer.ItemData(Term, ComprehensionData)`; `TermIndex.ParseGroundTerm`,
  `ToTypeConstant`, `ExpandConArgs`; `GenerateResult.AddFlags`, `Failed`;
  `ASTComputationUpDown.Resume`.
- **Unused parser-visitor helpers** (14 lines): `FormulaVisitor.StartMachine` and
  `AppendChoice`.
- **Commented-out code**: about 175 lines in blocks of four lines or more, mostly in
  [OldPrinter.cs:1104](Src/Core/Solver/OldPrinter.cs#L1104) (66 lines) and
  [Executer.cs:242](Src/Core/Common/Rules/Executer.cs#L242) (49 lines).

**Verdict:** leftover.

## D. Unused by design

### D1. Debug aids

38 members, 712 lines: the `Debug_Print…` methods (`Executer`, `RuleTable`, `Optimizer`,
`ConstraintSystem`, `SubtermMatcher`, `EquivalenceRelation`, `DependencyCollection`, every
type embedding), `CardSystem.DebugPrint…`, and `SymExecuter.PrintSymbolicConstants` and
`PrintRecursionConflict`. They are meant to be called from a debugger or added temporarily.

**Verdict:** by design. They could be wrapped in `#if DEBUG` to keep them out of release
builds and coverage figures.

### D2. Not-implemented guards

`Core` and `CommandLine` contain 262 `throw new NotImplementedException()`. Of these, 237
are the `default:` or final `else` branch of a switch over an enumeration, a house style
for "this case cannot happen". They are unreachable unless a new enumeration value is
added.

The other 25 are:

- 8 real stubs: the five listed under B2 and B5, `ExecuterStatistics.GetStatistics` and two
  unused `OpLibrary` placeholders.
- 6 virtual methods on `UserSymbol` that every subclass overrides (abstract in effect).
- 11 guards after an `if` chain or a failed check, same purpose as the 237.

**Verdict:** by design. A dedicated exception type (the code base already has `Impossible`)
would tell guards and stubs apart.

### D3. Public API nobody calls

Members that are public and work, but that nothing in the repository calls: 3,108 lines,
plus 528 lines that only the tests call.

| Type | Unused lines | Note |
|---|---:|---|
| `Builder` | 821 (+445 tests only) | AST construction API; internal code uses only part of it |
| `Factory` | 555 (+32 tests only) | `Mk…`/`Add…` for transforms, machines, contracts, configs |
| `GenericSet<T>`, `Set<T>`, `Map<S,T>` | 408 | Unused operations of collections that are in use |
| `Env` | 189 | `CreateObjectGraph`, `GetProgram`, an older `Solve` overload, `IsBusy` |
| `FactSet.MkObjectGraph` | 109 | Back end of `Env.CreateObjectGraph` |
| `NodePredFactory`, `ASTConcr<T>`, `Node` attribute getters | 147 | AST query API |
| `SourcePositioner`, `Z3Printer`, `ProofTree`, `ApplyResult.IsDerivable` | 135 | Single members |
| `LiftedBool`, `LiftedInt` | 75 | Unused operators |

**Verdict:** by design for `Builder`, `Factory` and the AST query API, which exist for
programs that embed FORMULA. Two cases look like leftovers instead:

- **Object graph API.** `Env.CreateObjectGraph` and `FactSet.MkObjectGraph` are called only
  by code generated by `CSharpDataModelGen`; the one consumer in the tree is the Sahvy
  sample (2014), which CI does not build.
- **Older `Env.Solve` overload** ([Env.cs:985](Src/Core/API/Base/Env.cs#L985)), superseded by
  the one below it.

## E. Projects outside the CI build

CI builds `CommandLine.sln` (CommandLine, Core, Tests, FormulaCodeGeneratorTaskDotNet).
The rest of `Src` is not built or tested:

| Project | C# lines | Last change upstream | Note |
|---|---:|---|---|
| `Src/Debugger` | 1,920 | April 2023 | Avalonia UI; in `Formula.sln` |
| `Src/Kernel/InteractiveKernel` | 471 | December 2022 | Jupyter kernel; in `Formula.sln` |
| `Src/Extensions/FormulaCodeGenerator` | 875 | November 2013 | Visual Studio extension, old project format |
| `Src/Extensions/FormulaCodeGeneratorTask` | 411 | December 2022 | MSBuild task; the DotNet variant is built by CI |
| `Src/More/Sahvy` | 4,980 | February 2014 | Sample verifier, old project format |
| `Src/Utilities/FormulaToTex` | 482 | February 2014 | Old project format |
| `Src/Examples/FormulaPluginTest` | 30 | August 2022 | Plugin example |

`Src/Extensions/Extensionsx64.sln` refers to `Src/Core/Corex64.csproj`, which no longer
exists.

**Verdict:** not checked beyond dates. The three projects last touched in 2013–2014 are
probably abandoned; Debugger and Kernel are recent but unverified since the upgrade.

## Appendix: every unreachable member

Members of groups A (compiled part), B1, B2, B3, B5, C and D1, with the group they belong to.

### A. Old GPPG parser runtime (the compiled part) (89 members, 509 lines)

| Location | Lines | Kind | Member |
|---|---:|---|---|
| [API/Parser/ShiftReduceParserCode.cs:45](Src/Core/API/Parser/ShiftReduceParserCode.cs#L45) | 1 | field | `ShiftReduceParser<TValue, TSpan>.CancelCheckFreq` |
| [API/Parser/ShiftReduceParserCode.cs:47](Src/Core/API/Parser/ShiftReduceParserCode.cs#L47) | 1 | field | `ShiftReduceParser<TValue, TSpan>.scanner` |
| [API/Parser/ShiftReduceParserCode.cs:52](Src/Core/API/Parser/ShiftReduceParserCode.cs#L52) | 1 | get | `ShiftReduceParser<TValue, TSpan>.Scanner.get` |
| [API/Parser/ShiftReduceParserCode.cs:53](Src/Core/API/Parser/ShiftReduceParserCode.cs#L53) | 1 | set | `ShiftReduceParser<TValue, TSpan>.Scanner.set` |
| [API/Parser/ShiftReduceParserCode.cs:60](Src/Core/API/Parser/ShiftReduceParserCode.cs#L60) | 4 | ctor | `ShiftReduceParser<TValue, TSpan>.ShiftReduceParser(AbstractScanner<TValue, TSpan>)` |
| [API/Parser/ShiftReduceParserCode.cs:87](Src/Core/API/Parser/ShiftReduceParserCode.cs#L87) | 1 | field | `ShiftReduceParser<TValue, TSpan>.CurrentSemanticValue` |
| [API/Parser/ShiftReduceParserCode.cs:93](Src/Core/API/Parser/ShiftReduceParserCode.cs#L93) | 1 | field | `ShiftReduceParser<TValue, TSpan>.CurrentLocationSpan` |
| [API/Parser/ShiftReduceParserCode.cs:94](Src/Core/API/Parser/ShiftReduceParserCode.cs#L94) | 1 | field | `ShiftReduceParser<TValue, TSpan>.NextToken` |
| [API/Parser/ShiftReduceParserCode.cs:96](Src/Core/API/Parser/ShiftReduceParserCode.cs#L96) | 1 | field | `ShiftReduceParser<TValue, TSpan>.LastSpan` |
| [API/Parser/ShiftReduceParserCode.cs:97](Src/Core/API/Parser/ShiftReduceParserCode.cs#L97) | 1 | field | `ShiftReduceParser<TValue, TSpan>.FsaState` |
| [API/Parser/ShiftReduceParserCode.cs:98](Src/Core/API/Parser/ShiftReduceParserCode.cs#L98) | 1 | field | `ShiftReduceParser<TValue, TSpan>.recovering` |
| [API/Parser/ShiftReduceParserCode.cs:99](Src/Core/API/Parser/ShiftReduceParserCode.cs#L99) | 1 | field | `ShiftReduceParser<TValue, TSpan>.tokensSinceLastError` |
| [API/Parser/ShiftReduceParserCode.cs:101](Src/Core/API/Parser/ShiftReduceParserCode.cs#L101) | 1 | field | `ShiftReduceParser<TValue, TSpan>.StateStack` |
| [API/Parser/ShiftReduceParserCode.cs:102](Src/Core/API/Parser/ShiftReduceParserCode.cs#L102) | 1 | field | `ShiftReduceParser<TValue, TSpan>.valueStack` |
| [API/Parser/ShiftReduceParserCode.cs:103](Src/Core/API/Parser/ShiftReduceParserCode.cs#L103) | 1 | field | `ShiftReduceParser<TValue, TSpan>.locationStack` |
| [API/Parser/ShiftReduceParserCode.cs:108](Src/Core/API/Parser/ShiftReduceParserCode.cs#L108) | 1 | get | `ShiftReduceParser<TValue, TSpan>.ValueStack.get` |
| [API/Parser/ShiftReduceParserCode.cs:113](Src/Core/API/Parser/ShiftReduceParserCode.cs#L113) | 1 | get | `ShiftReduceParser<TValue, TSpan>.LocationStack.get` |
| [API/Parser/ShiftReduceParserCode.cs:115](Src/Core/API/Parser/ShiftReduceParserCode.cs#L115) | 1 | field | `ShiftReduceParser<TValue, TSpan>.errorToken` |
| [API/Parser/ShiftReduceParserCode.cs:116](Src/Core/API/Parser/ShiftReduceParserCode.cs#L116) | 1 | field | `ShiftReduceParser<TValue, TSpan>.endOfFileToken` |
| [API/Parser/ShiftReduceParserCode.cs:117](Src/Core/API/Parser/ShiftReduceParserCode.cs#L117) | 1 | field | `ShiftReduceParser<TValue, TSpan>.nonTerminals` |
| [API/Parser/ShiftReduceParserCode.cs:118](Src/Core/API/Parser/ShiftReduceParserCode.cs#L118) | 1 | field | `ShiftReduceParser<TValue, TSpan>.states` |
| [API/Parser/ShiftReduceParserCode.cs:119](Src/Core/API/Parser/ShiftReduceParserCode.cs#L119) | 1 | field | `ShiftReduceParser<TValue, TSpan>.rules` |
| [API/Parser/ShiftReduceParserCode.cs:126](Src/Core/API/Parser/ShiftReduceParserCode.cs#L126) | 1 | method | `ShiftReduceParser<TValue, TSpan>.InitRules(Rule[])` |
| [API/Parser/ShiftReduceParserCode.cs:133](Src/Core/API/Parser/ShiftReduceParserCode.cs#L133) | 1 | method | `ShiftReduceParser<TValue, TSpan>.InitStates(State[])` |
| [API/Parser/ShiftReduceParserCode.cs:139](Src/Core/API/Parser/ShiftReduceParserCode.cs#L139) | 1 | method | `ShiftReduceParser<TValue, TSpan>.InitStateTable(int)` |
| [API/Parser/ShiftReduceParserCode.cs:147](Src/Core/API/Parser/ShiftReduceParserCode.cs#L147) | 5 | method | `ShiftReduceParser<TValue, TSpan>.InitSpecialTokens(int, int)` |
| [API/Parser/ShiftReduceParserCode.cs:158](Src/Core/API/Parser/ShiftReduceParserCode.cs#L158) | 1 | method | `ShiftReduceParser<TValue, TSpan>.InitNonTerminals(string[])` |
| [API/Parser/ShiftReduceParserCode.cs:167](Src/Core/API/Parser/ShiftReduceParserCode.cs#L167) | 1 | ctor | `ShiftReduceParser<TValue, TSpan>.AcceptException.AcceptException()` |
| [API/Parser/ShiftReduceParserCode.cs:175](Src/Core/API/Parser/ShiftReduceParserCode.cs#L175) | 1 | ctor | `ShiftReduceParser<TValue, TSpan>.AbortException.AbortException()` |
| [API/Parser/ShiftReduceParserCode.cs:183](Src/Core/API/Parser/ShiftReduceParserCode.cs#L183) | 1 | ctor | `ShiftReduceParser<TValue, TSpan>.ErrorException.ErrorException()` |
| [API/Parser/ShiftReduceParserCode.cs:194](Src/Core/API/Parser/ShiftReduceParserCode.cs#L194) | 1 | method | `ShiftReduceParser<TValue, TSpan>.YYAccept()` |
| [API/Parser/ShiftReduceParserCode.cs:199](Src/Core/API/Parser/ShiftReduceParserCode.cs#L199) | 1 | method | `ShiftReduceParser<TValue, TSpan>.YYAbort()` |
| [API/Parser/ShiftReduceParserCode.cs:205](Src/Core/API/Parser/ShiftReduceParserCode.cs#L205) | 1 | method | `ShiftReduceParser<TValue, TSpan>.YYError()` |
| [API/Parser/ShiftReduceParserCode.cs:210](Src/Core/API/Parser/ShiftReduceParserCode.cs#L210) | 1 | get | `ShiftReduceParser<TValue, TSpan>.YYRecovering.get` |
| [API/Parser/ShiftReduceParserCode.cs:218](Src/Core/API/Parser/ShiftReduceParserCode.cs#L218) | 1 | method | `ShiftReduceParser<TValue, TSpan>.Initialize()` |
| [API/Parser/ShiftReduceParserCode.cs:225](Src/Core/API/Parser/ShiftReduceParserCode.cs#L225) | 84 | method | `ShiftReduceParser<TValue, TSpan>.Parse(CancellationToken)` |
| [API/Parser/ShiftReduceParserCode.cs:310](Src/Core/API/Parser/ShiftReduceParserCode.cs#L310) | 23 | method | `ShiftReduceParser<TValue, TSpan>.Shift(int)` |
| [API/Parser/ShiftReduceParserCode.cs:334](Src/Core/API/Parser/ShiftReduceParserCode.cs#L334) | 62 | method | `ShiftReduceParser<TValue, TSpan>.Reduce(int)` |
| [API/Parser/ShiftReduceParserCode.cs:402](Src/Core/API/Parser/ShiftReduceParserCode.cs#L402) | 1 | method | `ShiftReduceParser<TValue, TSpan>.DoAction(int)` |
| [API/Parser/ShiftReduceParserCode.cs:404](Src/Core/API/Parser/ShiftReduceParserCode.cs#L404) | 20 | method | `ShiftReduceParser<TValue, TSpan>.ErrorRecovery()` |
| [API/Parser/ShiftReduceParserCode.cs:425](Src/Core/API/Parser/ShiftReduceParserCode.cs#L425) | 21 | method | `ShiftReduceParser<TValue, TSpan>.ReportError()` |
| [API/Parser/ShiftReduceParserCode.cs:447](Src/Core/API/Parser/ShiftReduceParserCode.cs#L447) | 12 | method | `ShiftReduceParser<TValue, TSpan>.ShiftErrorToken()` |
| [API/Parser/ShiftReduceParserCode.cs:460](Src/Core/API/Parser/ShiftReduceParserCode.cs#L460) | 30 | method | `ShiftReduceParser<TValue, TSpan>.FindErrorRecoveryState()` |
| [API/Parser/ShiftReduceParserCode.cs:491](Src/Core/API/Parser/ShiftReduceParserCode.cs#L491) | 66 | method | `ShiftReduceParser<TValue, TSpan>.DiscardInvalidTokens()` |
| [API/Parser/ShiftReduceParserCode.cs:561](Src/Core/API/Parser/ShiftReduceParserCode.cs#L561) | 5 | method | `ShiftReduceParser<TValue, TSpan>.yyclearin()` |
| [API/Parser/ShiftReduceParserCode.cs:570](Src/Core/API/Parser/ShiftReduceParserCode.cs#L570) | 8 | method | `ShiftReduceParser<TValue, TSpan>.yyerrok()` |
| [API/Parser/ShiftReduceParserCode.cs:586](Src/Core/API/Parser/ShiftReduceParserCode.cs#L586) | 5 | method | `ShiftReduceParser<TValue, TSpan>.AddState(int, State)` |
| [API/Parser/ShiftReduceParserCode.cs:592](Src/Core/API/Parser/ShiftReduceParserCode.cs#L592) | 7 | method | `ShiftReduceParser<TValue, TSpan>.DisplayStack()` |
| [API/Parser/ShiftReduceParserCode.cs:600](Src/Core/API/Parser/ShiftReduceParserCode.cs#L600) | 5 | method | `ShiftReduceParser<TValue, TSpan>.DisplayRule(int)` |
| [API/Parser/ShiftReduceParserCode.cs:606](Src/Core/API/Parser/ShiftReduceParserCode.cs#L606) | 10 | method | `ShiftReduceParser<TValue, TSpan>.DisplayProduction(Rule)` |
| [API/Parser/ShiftReduceParserCode.cs:624](Src/Core/API/Parser/ShiftReduceParserCode.cs#L624) | 1 | method | `ShiftReduceParser<TValue, TSpan>.TerminalToString(int)` |
| [API/Parser/ShiftReduceParserCode.cs:626](Src/Core/API/Parser/ShiftReduceParserCode.cs#L626) | 7 | method | `ShiftReduceParser<TValue, TSpan>.SymbolToString(int)` |
| [API/Parser/ShiftReduceParserCode.cs:639](Src/Core/API/Parser/ShiftReduceParserCode.cs#L639) | 15 | method | `ShiftReduceParser<TValue, TSpan>.CharToString(char)` |
| [API/Parser/ShiftReduceParserCode.cs:679](Src/Core/API/Parser/ShiftReduceParserCode.cs#L679) | 1 | method | `IMerge<TSpan>.Merge(TSpan)` |
| [API/Parser/ShiftReduceParserCode.cs:695](Src/Core/API/Parser/ShiftReduceParserCode.cs#L695) | 1 | field | `LexLocation.startLine` |
| [API/Parser/ShiftReduceParserCode.cs:696](Src/Core/API/Parser/ShiftReduceParserCode.cs#L696) | 1 | field | `LexLocation.startColumn` |
| [API/Parser/ShiftReduceParserCode.cs:697](Src/Core/API/Parser/ShiftReduceParserCode.cs#L697) | 1 | field | `LexLocation.endLine` |
| [API/Parser/ShiftReduceParserCode.cs:698](Src/Core/API/Parser/ShiftReduceParserCode.cs#L698) | 1 | field | `LexLocation.endColumn` |
| [API/Parser/ShiftReduceParserCode.cs:703](Src/Core/API/Parser/ShiftReduceParserCode.cs#L703) | 1 | get | `LexLocation.StartLine.get` |
| [API/Parser/ShiftReduceParserCode.cs:708](Src/Core/API/Parser/ShiftReduceParserCode.cs#L708) | 1 | get | `LexLocation.StartColumn.get` |
| [API/Parser/ShiftReduceParserCode.cs:713](Src/Core/API/Parser/ShiftReduceParserCode.cs#L713) | 1 | get | `LexLocation.EndLine.get` |
| [API/Parser/ShiftReduceParserCode.cs:719](Src/Core/API/Parser/ShiftReduceParserCode.cs#L719) | 1 | get | `LexLocation.EndColumn.get` |
| [API/Parser/ShiftReduceParserCode.cs:724](Src/Core/API/Parser/ShiftReduceParserCode.cs#L724) | 2 | ctor | `LexLocation.LexLocation()` |
| [API/Parser/ShiftReduceParserCode.cs:734](Src/Core/API/Parser/ShiftReduceParserCode.cs#L734) | 2 | ctor | `LexLocation.LexLocation(int, int, int, int)` |
| [API/Parser/ShiftReduceParserCode.cs:743](Src/Core/API/Parser/ShiftReduceParserCode.cs#L743) | 2 | method | `LexLocation.Merge(LexLocation)` |
| [API/Parser/ShiftReduceParserCode.cs:773](Src/Core/API/Parser/ShiftReduceParserCode.cs#L773) | 1 | field | `AbstractScanner<TValue, TSpan>.yylval` |
| [API/Parser/ShiftReduceParserCode.cs:785](Src/Core/API/Parser/ShiftReduceParserCode.cs#L785) | 1 | get | `AbstractScanner<TValue, TSpan>.yylloc.get` |
| [API/Parser/ShiftReduceParserCode.cs:786](Src/Core/API/Parser/ShiftReduceParserCode.cs#L786) | 1 | set | `AbstractScanner<TValue, TSpan>.yylloc.set` |
| [API/Parser/ShiftReduceParserCode.cs:794](Src/Core/API/Parser/ShiftReduceParserCode.cs#L794) | 5 | method | `AbstractScanner<TValue, TSpan>.yylex()` |
| [API/Parser/ShiftReduceParserCode.cs:806](Src/Core/API/Parser/ShiftReduceParserCode.cs#L806) | 5 | method | `AbstractScanner<TValue, TSpan>.yyerror(string, params object[])` |
| [API/Parser/ShiftReduceParserCode.cs:830](Src/Core/API/Parser/ShiftReduceParserCode.cs#L830) | 1 | field | `State.number` |
| [API/Parser/ShiftReduceParserCode.cs:832](Src/Core/API/Parser/ShiftReduceParserCode.cs#L832) | 1 | field | `State.ParserTable` |
| [API/Parser/ShiftReduceParserCode.cs:833](Src/Core/API/Parser/ShiftReduceParserCode.cs#L833) | 1 | field | `State.Goto` |
| [API/Parser/ShiftReduceParserCode.cs:834](Src/Core/API/Parser/ShiftReduceParserCode.cs#L834) | 1 | field | `State.defaultAction` |
| [API/Parser/ShiftReduceParserCode.cs:843](Src/Core/API/Parser/ShiftReduceParserCode.cs#L843) | 7 | ctor | `State.State(int[], int[])` |
| [API/Parser/ShiftReduceParserCode.cs:857](Src/Core/API/Parser/ShiftReduceParserCode.cs#L857) | 6 | ctor | `State.State(int[])` |
| [API/Parser/ShiftReduceParserCode.cs:868](Src/Core/API/Parser/ShiftReduceParserCode.cs#L868) | 4 | ctor | `State.State(int)` |
| [API/Parser/ShiftReduceParserCode.cs:878](Src/Core/API/Parser/ShiftReduceParserCode.cs#L878) | 7 | ctor | `State.State(int, int[])` |
| [API/Parser/ShiftReduceParserCode.cs:896](Src/Core/API/Parser/ShiftReduceParserCode.cs#L896) | 1 | field | `Rule.LeftHandSide` |
| [API/Parser/ShiftReduceParserCode.cs:897](Src/Core/API/Parser/ShiftReduceParserCode.cs#L897) | 1 | field | `Rule.RightHandSide` |
| [API/Parser/ShiftReduceParserCode.cs:906](Src/Core/API/Parser/ShiftReduceParserCode.cs#L906) | 5 | ctor | `Rule.Rule(int, int[])` |
| [API/Parser/ShiftReduceParserCode.cs:930](Src/Core/API/Parser/ShiftReduceParserCode.cs#L930) | 1 | field | `PushdownPrefixState<T>.array` |
| [API/Parser/ShiftReduceParserCode.cs:931](Src/Core/API/Parser/ShiftReduceParserCode.cs#L931) | 1 | field | `PushdownPrefixState<T>.tos` |
| [API/Parser/ShiftReduceParserCode.cs:938](Src/Core/API/Parser/ShiftReduceParserCode.cs#L938) | 1 | get | `PushdownPrefixState<T>.this[int].get` |
| [API/Parser/ShiftReduceParserCode.cs:943](Src/Core/API/Parser/ShiftReduceParserCode.cs#L943) | 1 | get | `PushdownPrefixState<T>.Depth.get` |
| [API/Parser/ShiftReduceParserCode.cs:945](Src/Core/API/Parser/ShiftReduceParserCode.cs#L945) | 10 | method | `PushdownPrefixState<T>.Push(T)` |
| [API/Parser/ShiftReduceParserCode.cs:956](Src/Core/API/Parser/ShiftReduceParserCode.cs#L956) | 6 | method | `PushdownPrefixState<T>.Pop()` |
| [API/Parser/ShiftReduceParserCode.cs:963](Src/Core/API/Parser/ShiftReduceParserCode.cs#L963) | 1 | method | `PushdownPrefixState<T>.TopElement()` |
| [API/Parser/ShiftReduceParserCode.cs:965](Src/Core/API/Parser/ShiftReduceParserCode.cs#L965) | 1 | method | `PushdownPrefixState<T>.IsEmpty()` |

### B1. Cardinality system (127 members, 1473 lines)

| Location | Lines | Kind | Member |
|---|---:|---|---|
| [Solver/CardRange.cs:9](Src/Core/Solver/CardRange.cs#L9) | 2 | field | `CardRange.all` |
| [Solver/CardRange.cs:12](Src/Core/Solver/CardRange.cs#L12) | 2 | field | `CardRange.none` |
| [Solver/CardRange.cs:23](Src/Core/Solver/CardRange.cs#L23) | 1 | get | `CardRange.All.get` |
| [Solver/CardRange.cs:31](Src/Core/Solver/CardRange.cs#L31) | 1 | get | `CardRange.None.get` |
| [Solver/CardRange.cs:36](Src/Core/Solver/CardRange.cs#L36) | 1 | get | `CardRange.Lower.get` |
| [Solver/CardRange.cs:41](Src/Core/Solver/CardRange.cs#L41) | 1 | get | `CardRange.Upper.get` |
| [Solver/CardRange.cs:51](Src/Core/Solver/CardRange.cs#L51) | 16 | method | `CardRange.TryIntersect(CardRange, out CardRange)` |
| [Solver/CardRange.cs:73](Src/Core/Solver/CardRange.cs#L73) | 13 | method | `CardRange.Bisect(bool)` |
| [Solver/CardRange.cs:87](Src/Core/Solver/CardRange.cs#L87) | 4 | operator | `CardRange.operator ==(CardRange, CardRange)` |
| [Solver/CardRange.cs:92](Src/Core/Solver/CardRange.cs#L92) | 4 | operator | `CardRange.operator !=(CardRange, CardRange)` |
| [Solver/CardRange.cs:97](Src/Core/Solver/CardRange.cs#L97) | 4 | operator | `CardRange.operator *(CardRange, CardRange)` |
| [Solver/CardRange.cs:102](Src/Core/Solver/CardRange.cs#L102) | 4 | operator | `CardRange.operator +(CardRange, CardRange)` |
| [Solver/CardSystem.cs:29](Src/Core/Solver/CardSystem.cs#L29) | 2 | field | `CardSystem.varMap` |
| [Solver/CardSystem.cs:35](Src/Core/Solver/CardSystem.cs#L35) | 2 | field | `CardSystem.forcedDoFs` |
| [Solver/CardSystem.cs:41](Src/Core/Solver/CardSystem.cs#L41) | 2 | field | `CardSystem.useLists` |
| [Solver/CardSystem.cs:44](Src/Core/Solver/CardSystem.cs#L44) | 2 | field | `CardSystem.solverState` |
| [Solver/CardSystem.cs:47](Src/Core/Solver/CardSystem.cs#L47) | 1 | field | `CardSystem.constraints` |
| [Solver/CardSystem.cs:51](Src/Core/Solver/CardSystem.cs#L51) | 1 | get | `CardSystem.SolverState.get` |
| [Solver/CardSystem.cs:60](Src/Core/Solver/CardSystem.cs#L60) | 1 | get | `CardSystem.ForcedDoFs.get` |
| [Solver/CardSystem.cs:65](Src/Core/Solver/CardSystem.cs#L65) | 1 | get | `CardSystem.Constraints.get` |
| [Solver/CardSystem.cs:80](Src/Core/Solver/CardSystem.cs#L80) | 1 | get | `CardSystem.Facts.get` |
| [Solver/CardSystem.cs:81](Src/Core/Solver/CardSystem.cs#L81) | 1 | set | `CardSystem.Facts.set` |
| [Solver/CardSystem.cs:84](Src/Core/Solver/CardSystem.cs#L84) | 20 | ctor | `CardSystem.CardSystem(FactSet)` |
| [Solver/CardSystem.cs:105](Src/Core/Solver/CardSystem.cs#L105) | 8 | method | `CardSystem.DebugPrintSolverState()` |
| [Solver/CardSystem.cs:114](Src/Core/Solver/CardSystem.cs#L114) | 7 | method | `CardSystem.DebugPrintConstraints()` |
| [Solver/CardSystem.cs:122](Src/Core/Solver/CardSystem.cs#L122) | 13 | method | `CardSystem.GetRange(CardSystem.CardVar)` |
| [Solver/CardSystem.cs:136](Src/Core/Solver/CardSystem.cs#L136) | 14 | method | `CardSystem.UpdateRange(CardSystem.CardVar, CardRange)` |
| [Solver/CardSystem.cs:151](Src/Core/Solver/CardSystem.cs#L151) | 148 | method | `CardSystem.Propagate(CardSystem.CardVar)` |
| [Solver/CardSystem.cs:300](Src/Core/Solver/CardSystem.cs#L300) | 15 | method | `CardSystem.EnqueueConstraints(CardSystem.CardVar, Stack<CardSystem.CardConstraint>)` |
| [Solver/CardSystem.cs:316](Src/Core/Solver/CardSystem.cs#L316) | 9 | method | `CardSystem.AddConstraint(CardSystem.CardConstraint)` |
| [Solver/CardSystem.cs:326](Src/Core/Solver/CardSystem.cs#L326) | 11 | method | `CardSystem.GetUseList(CardSystem.CardVar)` |
| [Solver/CardSystem.cs:338](Src/Core/Solver/CardSystem.cs#L338) | 16 | method | `CardSystem.Eval(CardSystem.CardExpr)` |
| [Solver/CardSystem.cs:355](Src/Core/Solver/CardSystem.cs#L355) | 27 | method | `CardSystem.Eval(CardSystem.CardExpr, CardSystem.CardVar, Cardinality, bool)` |
| [Solver/CardSystem.cs:383](Src/Core/Solver/CardSystem.cs#L383) | 59 | method | `CardSystem.BuildTypeSystemConstraints()` |
| [Solver/CardSystem.cs:443](Src/Core/Solver/CardSystem.cs#L443) | 31 | method | `CardSystem.MkExpr(UserSymbol, Tuple<DependencyCollection<UserSymbol, Unit>.IDependencyNode, CardSyste...` |
| [Solver/CardSystem.cs:475](Src/Core/Solver/CardSystem.cs#L475) | 28 | method | `CardSystem.MkAnyUnion(DependencyCollection<UserSymbol, Unit>.IDependencyNode, AppFreeCanUnn)` |
| [Solver/CardSystem.cs:504](Src/Core/Solver/CardSystem.cs#L504) | 22 | method | `CardSystem.MkRelationalUnion(DependencyCollection<UserSymbol, Unit>.IDependencyNode, AppFreeCanUnn)` |
| [Solver/CardSystem.cs:530](Src/Core/Solver/CardSystem.cs#L530) | 22 | method | `CardSystem.MkConstantCount(AppFreeCanUnn)` |
| [Solver/CardSystem.cs:553](Src/Core/Solver/CardSystem.cs#L553) | 33 | method | `CardSystem.BuildDependencies(Namespace, DependencyCollection<UserSymbol, Unit>)` |
| [Solver/CardSystem.cs:587](Src/Core/Solver/CardSystem.cs#L587) | 60 | method | `CardSystem.BuildCardinalityRequires(ImmutableCollection<ModRef>, Namespace)` |
| [Solver/CardSystem.cs:652](Src/Core/Solver/CardSystem.cs#L652) | 186 | method | `CardSystem.BuildPartialModelLowerBounds()` |
| [Solver/CardSystem.cs:839](Src/Core/Solver/CardSystem.cs#L839) | 31 | method | `CardSystem.EnumerateNewConstructors(UserSymbol)` |
| [Solver/CardSystem.cs:871](Src/Core/Solver/CardSystem.cs#L871) | 31 | method | `CardSystem.PruneBin(Map<Term, MutableTuple<bool>>, IEnumerable<Term>)` |
| [Solver/CardSystem.cs:903](Src/Core/Solver/CardSystem.cs#L903) | 5 | method | `CardSystem.MkNormalizedVar(TermIndex, int)` |
| [Solver/CardSystem.cs:909](Src/Core/Solver/CardSystem.cs#L909) | 56 | method | `CardSystem.MkPattern(Term)` |
| [Solver/CardSystem.cs:970](Src/Core/Solver/CardSystem.cs#L970) | 1 | field | `CardSystem.CardConstraint.rhsVars` |
| [Solver/CardSystem.cs:995](Src/Core/Solver/CardSystem.cs#L995) | 1 | get | `CardSystem.CardConstraint.IsQueued.get` |
| [Solver/CardSystem.cs:996](Src/Core/Solver/CardSystem.cs#L996) | 1 | set | `CardSystem.CardConstraint.IsQueued.set` |
| [Solver/CardSystem.cs:1001](Src/Core/Solver/CardSystem.cs#L1001) | 1 | get | `CardSystem.CardConstraint.RhsVars.get` |
| [Solver/CardSystem.cs:1004](Src/Core/Solver/CardSystem.cs#L1004) | 8 | ctor | `CardSystem.CardConstraint.CardConstraint(CardSystem.CardConstraint.OpKind, CardSystem.CardVar, CardSystem.C...` |
| [Solver/CardSystem.cs:1026](Src/Core/Solver/CardSystem.cs#L1026) | 14 | method | `CardSystem.CardConstraint.GetRHSVars(CardSystem.CardExpr)` |
| [Solver/CardSystem.cs:1048](Src/Core/Solver/CardSystem.cs#L1048) | 1 | get | `CardSystem.CardExpr.Kind.get` |
| [Solver/CardSystem.cs:1053](Src/Core/Solver/CardSystem.cs#L1053) | 1 | get | `CardSystem.CardExpr.Arity.get` |
| [Solver/CardSystem.cs:1058](Src/Core/Solver/CardSystem.cs#L1058) | 1 | get | `CardSystem.CardExpr.this[int].get` |
| [Solver/CardSystem.cs:1063](Src/Core/Solver/CardSystem.cs#L1063) | 1 | get | `CardSystem.CardExpr.IsInfinity.get` |
| [Solver/CardSystem.cs:1068](Src/Core/Solver/CardSystem.cs#L1068) | 1 | get | `CardSystem.CardExpr.IsOne.get` |
| [Solver/CardSystem.cs:1073](Src/Core/Solver/CardSystem.cs#L1073) | 1 | get | `CardSystem.CardExpr.IsZero.get` |
| [Solver/CardSystem.cs:1076](Src/Core/Solver/CardSystem.cs#L1076) | 4 | operator | `CardSystem.CardExpr.operator <=(CardSystem.CardVar, CardSystem.CardExpr)` |
| [Solver/CardSystem.cs:1081](Src/Core/Solver/CardSystem.cs#L1081) | 4 | operator | `CardSystem.CardExpr.operator >=(CardSystem.CardVar, CardSystem.CardExpr)` |
| [Solver/CardSystem.cs:1086](Src/Core/Solver/CardSystem.cs#L1086) | 31 | operator | `CardSystem.CardExpr.operator +(CardSystem.CardExpr, CardSystem.CardExpr)` |
| [Solver/CardSystem.cs:1118](Src/Core/Solver/CardSystem.cs#L1118) | 31 | operator | `CardSystem.CardExpr.operator *(CardSystem.CardExpr, CardSystem.CardExpr)` |
| [Solver/CardSystem.cs:1152](Src/Core/Solver/CardSystem.cs#L1152) | 1 | ctor | `CardSystem.CardVarComparer.CardVarComparer()` |
| [Solver/CardSystem.cs:1154](Src/Core/Solver/CardSystem.cs#L1154) | 1 | field | `CardSystem.CardVarComparer.cardVarComparer` |
| [Solver/CardSystem.cs:1156](Src/Core/Solver/CardSystem.cs#L1156) | 4 | method | `CardSystem.CardVarComparer.GetCardVarComparer()` |
| [Solver/CardSystem.cs:1161](Src/Core/Solver/CardSystem.cs#L1161) | 26 | method | `CardSystem.CardVarComparer.Compare(CardSystem.CardVar, CardSystem.CardVar)` |
| [Solver/CardSystem.cs:1193](Src/Core/Solver/CardSystem.cs#L1193) | 1 | get | `CardSystem.CardVar.Kind.get` |
| [Solver/CardSystem.cs:1198](Src/Core/Solver/CardSystem.cs#L1198) | 1 | get | `CardSystem.CardVar.Arity.get` |
| [Solver/CardSystem.cs:1203](Src/Core/Solver/CardSystem.cs#L1203) | 1 | get | `CardSystem.CardVar.this[int].get` |
| [Solver/CardSystem.cs:1208](Src/Core/Solver/CardSystem.cs#L1208) | 1 | get | `CardSystem.CardVar.Range.get` |
| [Solver/CardSystem.cs:1209](Src/Core/Solver/CardSystem.cs#L1209) | 1 | set | `CardSystem.CardVar.Range.set` |
| [Solver/CardSystem.cs:1228](Src/Core/Solver/CardSystem.cs#L1228) | 7 | ctor | `CardSystem.CardVar.CardVar(UserSymbol, bool)` |
| [Solver/CardSystem.cs:1278](Src/Core/Solver/CardSystem.cs#L1278) | 1 | field | `CardSystem.CardCnst.cardVal` |
| [Solver/CardSystem.cs:1279](Src/Core/Solver/CardSystem.cs#L1279) | 1 | field | `CardSystem.CardCnst.cardValAsRange` |
| [Solver/CardSystem.cs:1283](Src/Core/Solver/CardSystem.cs#L1283) | 1 | get | `CardSystem.CardCnst.Kind.get` |
| [Solver/CardSystem.cs:1288](Src/Core/Solver/CardSystem.cs#L1288) | 1 | get | `CardSystem.CardCnst.Arity.get` |
| [Solver/CardSystem.cs:1293](Src/Core/Solver/CardSystem.cs#L1293) | 1 | get | `CardSystem.CardCnst.this[int].get` |
| [Solver/CardSystem.cs:1298](Src/Core/Solver/CardSystem.cs#L1298) | 1 | get | `CardSystem.CardCnst.IsInfinity.get` |
| [Solver/CardSystem.cs:1303](Src/Core/Solver/CardSystem.cs#L1303) | 1 | get | `CardSystem.CardCnst.IsOne.get` |
| [Solver/CardSystem.cs:1308](Src/Core/Solver/CardSystem.cs#L1308) | 1 | get | `CardSystem.CardCnst.IsZero.get` |
| [Solver/CardSystem.cs:1313](Src/Core/Solver/CardSystem.cs#L1313) | 4 | get | `CardSystem.CardCnst.Value.get` |
| [Solver/CardSystem.cs:1318](Src/Core/Solver/CardSystem.cs#L1318) | 5 | set | `CardSystem.CardCnst.Value.set` |
| [Solver/CardSystem.cs:1327](Src/Core/Solver/CardSystem.cs#L1327) | 1 | get | `CardSystem.CardCnst.ValueAsRange.get` |
| [Solver/CardSystem.cs:1330](Src/Core/Solver/CardSystem.cs#L1330) | 4 | ctor | `CardSystem.CardCnst.CardCnst(Cardinality)` |
| [Solver/CardSystem.cs:1335](Src/Core/Solver/CardSystem.cs#L1335) | 4 | method | `CardSystem.CardCnst.ToString()` |
| [Solver/CardSystem.cs:1345](Src/Core/Solver/CardSystem.cs#L1345) | 1 | get | `CardSystem.CardDisjUnion.Kind.get` |
| [Solver/CardSystem.cs:1350](Src/Core/Solver/CardSystem.cs#L1350) | 1 | get | `CardSystem.CardDisjUnion.Arity.get` |
| [Solver/CardSystem.cs:1355](Src/Core/Solver/CardSystem.cs#L1355) | 12 | get | `CardSystem.CardDisjUnion.this[int].get` |
| [Solver/CardSystem.cs:1371](Src/Core/Solver/CardSystem.cs#L1371) | 1 | get | `CardSystem.CardDisjUnion.Expr1.get` |
| [Solver/CardSystem.cs:1372](Src/Core/Solver/CardSystem.cs#L1372) | 1 | set | `CardSystem.CardDisjUnion.Expr1.set` |
| [Solver/CardSystem.cs:1377](Src/Core/Solver/CardSystem.cs#L1377) | 1 | get | `CardSystem.CardDisjUnion.Expr2.get` |
| [Solver/CardSystem.cs:1378](Src/Core/Solver/CardSystem.cs#L1378) | 1 | set | `CardSystem.CardDisjUnion.Expr2.set` |
| [Solver/CardSystem.cs:1381](Src/Core/Solver/CardSystem.cs#L1381) | 6 | ctor | `CardSystem.CardDisjUnion.CardDisjUnion(CardSystem.CardExpr, CardSystem.CardExpr)` |
| [Solver/CardSystem.cs:1388](Src/Core/Solver/CardSystem.cs#L1388) | 4 | method | `CardSystem.CardDisjUnion.ToString()` |
| [Solver/CardSystem.cs:1398](Src/Core/Solver/CardSystem.cs#L1398) | 1 | get | `CardSystem.CardCartProd.Kind.get` |
| [Solver/CardSystem.cs:1403](Src/Core/Solver/CardSystem.cs#L1403) | 1 | get | `CardSystem.CardCartProd.Arity.get` |
| [Solver/CardSystem.cs:1408](Src/Core/Solver/CardSystem.cs#L1408) | 12 | get | `CardSystem.CardCartProd.this[int].get` |
| [Solver/CardSystem.cs:1424](Src/Core/Solver/CardSystem.cs#L1424) | 1 | get | `CardSystem.CardCartProd.Expr1.get` |
| [Solver/CardSystem.cs:1425](Src/Core/Solver/CardSystem.cs#L1425) | 1 | set | `CardSystem.CardCartProd.Expr1.set` |
| [Solver/CardSystem.cs:1430](Src/Core/Solver/CardSystem.cs#L1430) | 1 | get | `CardSystem.CardCartProd.Expr2.get` |
| [Solver/CardSystem.cs:1431](Src/Core/Solver/CardSystem.cs#L1431) | 1 | set | `CardSystem.CardCartProd.Expr2.set` |
| [Solver/CardSystem.cs:1434](Src/Core/Solver/CardSystem.cs#L1434) | 6 | ctor | `CardSystem.CardCartProd.CardCartProd(CardSystem.CardExpr, CardSystem.CardExpr)` |
| [Solver/CardSystem.cs:1441](Src/Core/Solver/CardSystem.cs#L1441) | 19 | method | `CardSystem.CardCartProd.ToString()` |
| [Solver/Cardinality.cs:15](Src/Core/Solver/Cardinality.cs#L15) | 1 | field | `Cardinality.one` |
| [Solver/Cardinality.cs:28](Src/Core/Solver/Cardinality.cs#L28) | 1 | get | `Cardinality.One.get` |
| [Solver/Cardinality.cs:52](Src/Core/Solver/Cardinality.cs#L52) | 4 | operator | `Cardinality.operator !=(Cardinality, Cardinality)` |
| [Solver/Cardinality.cs:57](Src/Core/Solver/Cardinality.cs#L57) | 15 | operator | `Cardinality.operator <(Cardinality, Cardinality)` |
| [Solver/Cardinality.cs:73](Src/Core/Solver/Cardinality.cs#L73) | 11 | operator | `Cardinality.operator <(Cardinality, int)` |
| [Solver/Cardinality.cs:101](Src/Core/Solver/Cardinality.cs#L101) | 11 | operator | `Cardinality.operator <=(Cardinality, int)` |
| [Solver/Cardinality.cs:113](Src/Core/Solver/Cardinality.cs#L113) | 15 | operator | `Cardinality.operator >(Cardinality, Cardinality)` |
| [Solver/Cardinality.cs:129](Src/Core/Solver/Cardinality.cs#L129) | 11 | operator | `Cardinality.operator >(Cardinality, int)` |
| [Solver/Cardinality.cs:141](Src/Core/Solver/Cardinality.cs#L141) | 15 | operator | `Cardinality.operator >=(Cardinality, Cardinality)` |
| [Solver/Cardinality.cs:157](Src/Core/Solver/Cardinality.cs#L157) | 11 | operator | `Cardinality.operator >=(Cardinality, int)` |
| [Solver/Cardinality.cs:187](Src/Core/Solver/Cardinality.cs#L187) | 13 | operator | `Cardinality.operator +(Cardinality, int)` |
| [Solver/Cardinality.cs:204](Src/Core/Solver/Cardinality.cs#L204) | 5 | operator | `Cardinality.operator -(Cardinality, Cardinality)` |
| [Solver/Cardinality.cs:213](Src/Core/Solver/Cardinality.cs#L213) | 5 | operator | `Cardinality.operator -(Cardinality, int)` |
| [Solver/Cardinality.cs:222](Src/Core/Solver/Cardinality.cs#L222) | 5 | operator | `Cardinality.operator /(Cardinality, Cardinality)` |
| [Solver/Cardinality.cs:231](Src/Core/Solver/Cardinality.cs#L231) | 5 | operator | `Cardinality.operator /(Cardinality, int)` |
| [Solver/Cardinality.cs:240](Src/Core/Solver/Cardinality.cs#L240) | 15 | operator | `Cardinality.operator *(Cardinality, Cardinality)` |
| [Solver/Cardinality.cs:259](Src/Core/Solver/Cardinality.cs#L259) | 13 | operator | `Cardinality.operator *(Cardinality, int)` |
| [Solver/Cardinality.cs:273](Src/Core/Solver/Cardinality.cs#L273) | 4 | method | `Cardinality.Min(Cardinality, Cardinality)` |
| [Solver/Cardinality.cs:278](Src/Core/Solver/Cardinality.cs#L278) | 4 | method | `Cardinality.Max(Cardinality, Cardinality)` |
| [Solver/Cardinality.cs:283](Src/Core/Solver/Cardinality.cs#L283) | 11 | operator | `Cardinality.explicit operator BigInteger(Cardinality)` |
| [Solver/Solver.cs:36](Src/Core/Solver/Solver.cs#L36) | 1 | field | `Solver.cardInequalities` |
| [Solver/Solver.cs:43](Src/Core/Solver/Solver.cs#L43) | 1 | get | `Solver.CardInequalities.get` |
| [Solver/Solver.cs:114](Src/Core/Solver/Solver.cs#L114) | 1 | field | `Solver.symbCnstId` |
| [Solver/Solver.cs:126](Src/Core/Solver/Solver.cs#L126) | 20 | method | `Solver.MkModelDecl(string, string, string, Builder)` |
| [Solver/Solver.cs:148](Src/Core/Solver/Solver.cs#L148) | 113 | method | `Solver.ExtendPartialModel()` |

### B2. Search strategies and shape trie (49 members, 477 lines)

| Location | Lines | Kind | Member |
|---|---:|---|---|
| [Common/Rules/Executer.cs:565](Src/Core/Common/Rules/Executer.cs#L565) | 12 | method | `Executer.IsUnboundPatternVariable(Term)` |
| [Solver/Execution/ShapeTrie.cs:26](Src/Core/Solver/Execution/ShapeTrie.cs#L26) | 1 | field | `ShapeTrie.root` |
| [Solver/Execution/ShapeTrie.cs:31](Src/Core/Solver/Execution/ShapeTrie.cs#L31) | 1 | field | `ShapeTrie.entryMap` |
| [Solver/Execution/ShapeTrie.cs:36](Src/Core/Solver/Execution/ShapeTrie.cs#L36) | 2 | field | `ShapeTrie.triggers` |
| [Solver/Execution/ShapeTrie.cs:44](Src/Core/Solver/Execution/ShapeTrie.cs#L44) | 1 | get | `ShapeTrie.Pattern.get` |
| [Solver/Execution/ShapeTrie.cs:45](Src/Core/Solver/Execution/ShapeTrie.cs#L45) | 1 | set | `ShapeTrie.Pattern.set` |
| [Solver/Execution/ShapeTrie.cs:48](Src/Core/Solver/Execution/ShapeTrie.cs#L48) | 12 | ctor | `ShapeTrie.ShapeTrie(Term)` |
| [Solver/Execution/ShapeTrie.cs:61](Src/Core/Solver/Execution/ShapeTrie.cs#L61) | 8 | method | `ShapeTrie.Query(Term[])` |
| [Solver/Execution/ShapeTrie.cs:70](Src/Core/Solver/Execution/ShapeTrie.cs#L70) | 14 | method | `ShapeTrie.Query(Term[], out int)` |
| [Solver/Execution/ShapeTrie.cs:85](Src/Core/Solver/Execution/ShapeTrie.cs#L85) | 6 | method | `ShapeTrie.Debug_Print()` |
| [Solver/Execution/ShapeTrie.cs:96](Src/Core/Solver/Execution/ShapeTrie.cs#L96) | 58 | method | `ShapeTrie.TryAdd(SymElement, Set<Activation>, int)` |
| [Solver/Execution/ShapeTrie.cs:155](Src/Core/Solver/Execution/ShapeTrie.cs#L155) | 16 | method | `ShapeTrie.PendAll(Set<Activation>, int)` |
| [Solver/Execution/ShapeTrie.cs:172](Src/Core/Solver/Execution/ShapeTrie.cs#L172) | 11 | method | `ShapeTrie.AddTrigger(CoreRule, int)` |
| [Solver/Execution/ShapeTrie.cs:184](Src/Core/Solver/Execution/ShapeTrie.cs#L184) | 13 | method | `ShapeTrie.Unfold(Term, ShapeTrie.ShapeNode[], Stack<ShapeTrie.ShapeNode>)` |
| [Solver/Execution/ShapeTrie.cs:201](Src/Core/Solver/Execution/ShapeTrie.cs#L201) | 50 | method | `ShapeTrie.CreateDontCareNodes()` |
| [Solver/Execution/ShapeTrie.cs:252](Src/Core/Solver/Execution/ShapeTrie.cs#L252) | 11 | method | `ShapeTrie.GetEntry(SymElement)` |
| [Solver/Execution/ShapeTrie.cs:271](Src/Core/Solver/Execution/ShapeTrie.cs#L271) | 1 | field | `ShapeTrie.ShapeNode.varAndDCEntries` |
| [Solver/Execution/ShapeTrie.cs:277](Src/Core/Solver/Execution/ShapeTrie.cs#L277) | 1 | field | `ShapeTrie.ShapeNode.projections` |
| [Solver/Execution/ShapeTrie.cs:283](Src/Core/Solver/Execution/ShapeTrie.cs#L283) | 1 | field | `ShapeTrie.ShapeNode.refinements` |
| [Solver/Execution/ShapeTrie.cs:290](Src/Core/Solver/Execution/ShapeTrie.cs#L290) | 1 | get | `ShapeTrie.ShapeNode.NEntries.get` |
| [Solver/Execution/ShapeTrie.cs:291](Src/Core/Solver/Execution/ShapeTrie.cs#L291) | 1 | set | `ShapeTrie.ShapeNode.NEntries.set` |
| [Solver/Execution/ShapeTrie.cs:296](Src/Core/Solver/Execution/ShapeTrie.cs#L296) | 1 | get | `ShapeTrie.ShapeNode.IsDontCareNode.get` |
| [Solver/Execution/ShapeTrie.cs:297](Src/Core/Solver/Execution/ShapeTrie.cs#L297) | 1 | set | `ShapeTrie.ShapeNode.IsDontCareNode.set` |
| [Solver/Execution/ShapeTrie.cs:300](Src/Core/Solver/Execution/ShapeTrie.cs#L300) | 4 | ctor | `ShapeTrie.ShapeNode.ShapeNode(bool)` |
| [Solver/Execution/ShapeTrie.cs:305](Src/Core/Solver/Execution/ShapeTrie.cs#L305) | 11 | method | `ShapeTrie.ShapeNode.AddRefinement(UserSymbol, ShapeTrie.ShapeNode[])` |
| [Solver/Execution/ShapeTrie.cs:317](Src/Core/Solver/Execution/ShapeTrie.cs#L317) | 4 | method | `ShapeTrie.ShapeNode.IncrementEntryCount()` |
| [Solver/Execution/ShapeTrie.cs:322](Src/Core/Solver/Execution/ShapeTrie.cs#L322) | 62 | method | `ShapeTrie.ShapeNode.Debug_Print(int)` |
| [Solver/Execution/ShapeTrie.cs:389](Src/Core/Solver/Execution/ShapeTrie.cs#L389) | 32 | method | `ShapeTrie.ShapeNode.Insert(ShapeTrie.Entry, Term)` |
| [Solver/Execution/ShapeTrie.cs:425](Src/Core/Solver/Execution/ShapeTrie.cs#L425) | 15 | method | `ShapeTrie.ShapeNode.IsVariableLike(Term)` |
| [Solver/Execution/ShapeTrie.cs:445](Src/Core/Solver/Execution/ShapeTrie.cs#L445) | 29 | method | `ShapeTrie.ShapeNode.RefectorComplexProjections()` |
| [Solver/Execution/ShapeTrie.cs:480](Src/Core/Solver/Execution/ShapeTrie.cs#L480) | 17 | method | `ShapeTrie.ShapeNode.CanCreateComplexProjection(Term)` |
| [Solver/Execution/ShapeTrie.cs:498](Src/Core/Solver/Execution/ShapeTrie.cs#L498) | 16 | method | `ShapeTrie.ShapeNode.AddProjection(Term, ShapeTrie.Entry)` |
| [Solver/Execution/ShapeTrie.cs:515](Src/Core/Solver/Execution/ShapeTrie.cs#L515) | 26 | method | `ShapeTrie.ShapeNode.AddRefinement(UserSymbol)` |
| [Solver/Execution/ShapeTrie.cs:547](Src/Core/Solver/Execution/ShapeTrie.cs#L547) | 1 | get | `ShapeTrie.Entry.Element.get` |
| [Solver/Execution/ShapeTrie.cs:548](Src/Core/Solver/Execution/ShapeTrie.cs#L548) | 1 | set | `ShapeTrie.Entry.Element.set` |
| [Solver/Execution/ShapeTrie.cs:553](Src/Core/Solver/Execution/ShapeTrie.cs#L553) | 1 | get | `ShapeTrie.Entry.Mark.get` |
| [Solver/Execution/ShapeTrie.cs:554](Src/Core/Solver/Execution/ShapeTrie.cs#L554) | 1 | set | `ShapeTrie.Entry.Mark.set` |
| [Solver/Execution/ShapeTrie.cs:559](Src/Core/Solver/Execution/ShapeTrie.cs#L559) | 1 | get | `ShapeTrie.Entry.PreviousMatch.get` |
| [Solver/Execution/ShapeTrie.cs:560](Src/Core/Solver/Execution/ShapeTrie.cs#L560) | 1 | set | `ShapeTrie.Entry.PreviousMatch.set` |
| [Solver/Execution/ShapeTrie.cs:565](Src/Core/Solver/Execution/ShapeTrie.cs#L565) | 1 | get | `ShapeTrie.Entry.NextMatch.get` |
| [Solver/Execution/ShapeTrie.cs:566](Src/Core/Solver/Execution/ShapeTrie.cs#L566) | 1 | set | `ShapeTrie.Entry.NextMatch.set` |
| [Solver/Execution/ShapeTrie.cs:569](Src/Core/Solver/Execution/ShapeTrie.cs#L569) | 5 | ctor | `ShapeTrie.Entry.Entry(SymElement)` |
| [Solver/Execution/ShapeTrie.cs:575](Src/Core/Solver/Execution/ShapeTrie.cs#L575) | 4 | method | `ShapeTrie.Entry.Compare(ShapeTrie.Entry, ShapeTrie.Entry)` |
| [Solver/ISolver.cs:34](Src/Core/Solver/ISolver.cs#L34) | 1 | get | `ISolver.Cardinalities.get` |
| [Solver/ISolver.cs:40](Src/Core/Solver/ISolver.cs#L40) | 1 | method | `ISolver.GetState(IEnumerable<KeyValuePair<UserSymbol, int>>)` |
| [Solver/Solver.cs:76](Src/Core/Solver/Solver.cs#L76) | 1 | get | `Solver.Flags.get` |
| [Solver/Solver.cs:334](Src/Core/Solver/Solver.cs#L334) | 4 | method | `Solver.GetState(IEnumerable<KeyValuePair<UserSymbol, int>>)` |
| [Solver/Solver.cs:342](Src/Core/Solver/Solver.cs#L342) | 9 | method | `Solver.GetModel()` |
| [Solver/Strategies/OATStrategy.cs:128](Src/Core/Solver/Strategies/OATStrategy.cs#L128) | 4 | method | `OATStrategy.GetNextCmd()` |

### B3. Solution extraction (12 members, 320 lines)

| Location | Lines | Kind | Member |
|---|---:|---|---|
| [API/Results/SolveResult.cs:24](Src/Core/API/Results/SolveResult.cs#L24) | 1 | field | `SolveResult.modelOutputs` |
| [API/Results/SolveResult.cs:42](Src/Core/API/Results/SolveResult.cs#L42) | 1 | get | `SolveResult.NumSolutions.get` |
| [API/Results/SolveResult.cs:43](Src/Core/API/Results/SolveResult.cs#L43) | 1 | set | `SolveResult.NumSolutions.set` |
| [API/Results/SolveResult.cs:110](Src/Core/API/Results/SolveResult.cs#L110) | 40 | method | `SolveResult.GetOutputModel(int, string, ProgramName, string, CancellationToken)` |
| [API/Results/SolveResult.cs:151](Src/Core/API/Results/SolveResult.cs#L151) | 12 | method | `SolveResult.MkSolutionTerms(int, TermIndex)` |
| [API/Results/SolveResult.cs:164](Src/Core/API/Results/SolveResult.cs#L164) | 95 | method | `SolveResult.BuildFactBody(Set<Term>, Term, Builder, BuilderRef, string, Map<Term, string>, bool)` |
| [API/Results/SolveResult.cs:260](Src/Core/API/Results/SolveResult.cs#L260) | 9 | method | `SolveResult.MkModelDecl(string, Builder)` |
| [API/Results/SolveResult.cs:270](Src/Core/API/Results/SolveResult.cs#L270) | 10 | method | `SolveResult.ToEscapedName(string)` |
| [API/Results/SolveResult.cs:281](Src/Core/API/Results/SolveResult.cs#L281) | 12 | method | `SolveResult.ToAliasName(UserSymbol, bool, string, int)` |
| [API/Results/SolveResult.cs:294](Src/Core/API/Results/SolveResult.cs#L294) | 19 | method | `SolveResult.ToIdString(UserSymbol, bool)` |
| [API/Results/SolveResult.cs:314](Src/Core/API/Results/SolveResult.cs#L314) | 19 | method | `SolveResult.ToIdString(UserSymbol, Namespace)` |
| [API/Results/SolveResult.cs:334](Src/Core/API/Results/SolveResult.cs#L334) | 101 | method | `SolveResult.Parse(string, int, TermIndex, out int)` |

### B5. Save / reload API stubs (3 members, 13 lines)

| Location | Lines | Kind | Member |
|---|---:|---|---|
| [API/Base/Factory.cs:1511](Src/Core/API/Base/Factory.cs#L1511) | 5 | method | `Factory.Reload(AST<Folder>, CancellationToken)` |
| [API/Nodes/Program.cs:82](Src/Core/API/Nodes/Program.cs#L82) | 4 | method | `Program.Save()` |
| [API/Nodes/Program.cs:87](Src/Core/API/Nodes/Program.cs#L87) | 4 | method | `Program.SaveAs(string)` |

### C1. Symbolic-execution leftovers (28 members, 470 lines)

| Location | Lines | Kind | Member |
|---|---:|---|---|
| [Common/Rules/CoreRule.cs:1292](Src/Core/Common/Rules/CoreRule.cs#L1292) | 134 | method | `CoreRule.GetBindings(SymExecuter, Term, Term, Map<Term, Set<Term>>)` |
| [Common/Rules/CoreRule.cs:2347](Src/Core/Common/Rules/CoreRule.cs#L2347) | 4 | method | `CoreRule.ConstraintNode.SetSymbolicBinding()` |
| [Common/Rules/Unifier.cs:142](Src/Core/Common/Rules/Unifier.cs#L142) | 88 | method | `Unifier.IsUnifiable(Term, Term, Func<int, Term>, out Term, bool)` |
| [Common/Rules/Unifier.cs:231](Src/Core/Common/Rules/Unifier.cs#L231) | 78 | method | `Unifier.MkMGU(Unifier.StdTerm, EquivalenceRelation<Unifier.StdTerm>, Func<int, Term>)` |
| [Common/Symbols/OpLibrary.cs:165](Src/Core/Common/Symbols/OpLibrary.cs#L165) | 7 | method | `OpLibrary.ValidateUse_SymAndAll(Node, List<Flag>)` |
| [Common/Symbols/OpLibrary.cs:173](Src/Core/Common/Symbols/OpLibrary.cs#L173) | 7 | method | `OpLibrary.ValidateUse_SymOrAll(Node, List<Flag>)` |
| [Common/Symbols/OpLibrary.cs:349](Src/Core/Common/Symbols/OpLibrary.cs#L349) | 7 | method | `OpLibrary.ValidateUse_SymMaxAll(Node, List<Flag>)` |
| [Common/Symbols/OpLibrary.cs:357](Src/Core/Common/Symbols/OpLibrary.cs#L357) | 7 | method | `OpLibrary.ValidateUse_SymMinAll(Node, List<Flag>)` |
| [Common/Terms/TermIndex.cs:46](Src/Core/Common/Terms/TermIndex.cs#L46) | 2 | field | `TermIndex.symbConstValues` |
| [Common/Terms/TermIndex.cs:386](Src/Core/Common/Terms/TermIndex.cs#L386) | 10 | method | `TermIndex.VarToSymbCnst(Term)` |
| [Common/Terms/TermIndex.cs:484](Src/Core/Common/Terms/TermIndex.cs#L484) | 6 | method | `TermIndex.MkSymbolicConstant(string, out UserCnstSymb, out AST<Id>)` |
| [Compiler/FactSet.cs:1231](Src/Core/Compiler/FactSet.cs#L1231) | 17 | method | `FactSet.AddAlias(UserSymbol, Node)` |
| [Compiler/FactSet.cs:1491](Src/Core/Compiler/FactSet.cs#L1491) | 4 | method | `FactSet.AddSymbolicFact()` |
| [Solver/Execution/Activation.cs:46](Src/Core/Solver/Execution/Activation.cs#L46) | 6 | ctor | `Activation.Activation(CoreRule, int)` |
| [Solver/Execution/Activation.cs:61](Src/Core/Solver/Execution/Activation.cs#L61) | 7 | ctor | `Activation.Activation(CoreRule, int, SymElement, SymElement)` |
| [Solver/Execution/SymElement.cs:93](Src/Core/Solver/Execution/SymElement.cs#L93) | 4 | method | `SymElement.ContainsConstraint(BoolExpr)` |
| [Solver/Execution/SymElement.cs:259](Src/Core/Solver/Execution/SymElement.cs#L259) | 1 | get | `SymElement.TautologyNumber.get` |
| [Solver/Execution/SymElement.cs:260](Src/Core/Solver/Execution/SymElement.cs#L260) | 1 | set | `SymElement.TautologyNumber.set` |
| [Solver/Execution/SymElement.cs:276](Src/Core/Solver/Execution/SymElement.cs#L276) | 13 | method | `SymElement.ContractSideConstraint(int)` |
| [Solver/Execution/SymExecuter.cs:477](Src/Core/Solver/Execution/SymExecuter.cs#L477) | 13 | method | `SymExecuter.HasSideConstraint(Term)` |
| [Solver/Execution/SymExecuter.cs:491](Src/Core/Solver/Execution/SymExecuter.cs#L491) | 16 | method | `SymExecuter.HasSideConstraints(IEnumerable<Term>)` |
| [Solver/Execution/SymExecuter.cs:1070](Src/Core/Solver/Execution/SymExecuter.cs#L1070) | 13 | method | `SymExecuter.GetDerivationElements(Term)` |
| [Solver/Execution/SymExecuter.cs:1807](Src/Core/Solver/Execution/SymExecuter.cs#L1807) | 1 | field | `SymExecuter.symbCnstId` |
| [Solver/Execution/SymExecuter.cs:1809](Src/Core/Solver/Execution/SymExecuter.cs#L1809) | 16 | method | `SymExecuter.MkSymbolicTerm(Symbol)` |
| [Solver/TypeEmbedding/EnumEmbedding.cs:237](Src/Core/Solver/TypeEmbedding/EnumEmbedding.cs#L237) | 5 | method | `EnumEmbedding.IsMember(Symbol)` |
| [Solver/TypeEmbedding/ITypeEmbedding.cs:38](Src/Core/Solver/TypeEmbedding/ITypeEmbedding.cs#L38) | 1 | get | `ITypeEmbedding.Owner.get` |
| [Solver/TypeEmbedding/TypeEmbedder.cs:1073](Src/Core/Solver/TypeEmbedding/TypeEmbedder.cs#L1073) | 1 | get | `TypeEmbedder.TypePair.T1.get` |
| [Solver/TypeEmbedding/TypeEmbedder.cs:1078](Src/Core/Solver/TypeEmbedding/TypeEmbedder.cs#L1078) | 1 | get | `TypeEmbedder.TypePair.T2.get` |

### C2. Unused utility code (103 members, 847 lines)

| Location | Lines | Kind | Member |
|---|---:|---|---|
| [Common/ByteMap.cs:14](Src/Core/Common/ByteMap.cs#L14) | 1 | const | `ByteMap<S, T>.MaxBucketSize` |
| [Common/ByteMap.cs:16](Src/Core/Common/ByteMap.cs#L16) | 1 | field | `ByteMap<S, T>.keySlicer` |
| [Common/ByteMap.cs:20](Src/Core/Common/ByteMap.cs#L20) | 1 | get | `ByteMap<S, T>.KeySize.get` |
| [Common/ByteMap.cs:21](Src/Core/Common/ByteMap.cs#L21) | 1 | set | `ByteMap<S, T>.KeySize.set` |
| [Common/ByteMap.cs:24](Src/Core/Common/ByteMap.cs#L24) | 6 | ctor | `ByteMap<S, T>.ByteMap(int, Func<S, int, byte>)` |
| [Common/ByteMap.cs:31](Src/Core/Common/ByteMap.cs#L31) | 44 | method | `ByteMap<S, T>.GetNextBinSize(int)` |
| [Common/ByteMap.cs:80](Src/Core/Common/ByteMap.cs#L80) | 1 | get | `ByteMap<S, T>.Node.Chunk.get` |
| [Common/ByteMap.cs:81](Src/Core/Common/ByteMap.cs#L81) | 1 | set | `ByteMap<S, T>.Node.Chunk.set` |
| [Common/ByteMap.cs:84](Src/Core/Common/ByteMap.cs#L84) | 4 | ctor | `ByteMap<S, T>.Node.Node(byte)` |
| [Common/ByteMap.cs:92](Src/Core/Common/ByteMap.cs#L92) | 1 | field | `ByteMap<S, T>.InternalNode.buckets` |
| [Common/ByteMap.cs:94](Src/Core/Common/ByteMap.cs#L94) | 5 | ctor | `ByteMap<S, T>.InternalNode.InternalNode(byte)` |
| [Common/ByteMap.cs:100](Src/Core/Common/ByteMap.cs#L100) | 18 | method | `ByteMap<S, T>.InternalNode.Find(byte)` |
| [Common/ByteMap.cs:119](Src/Core/Common/ByteMap.cs#L119) | 32 | method | `ByteMap<S, T>.InternalNode.Add(ByteMap<S, T>.Node)` |
| [Common/ByteMap.cs:157](Src/Core/Common/ByteMap.cs#L157) | 1 | get | `ByteMap<S, T>.LeafNode.Value.get` |
| [Common/ByteMap.cs:158](Src/Core/Common/ByteMap.cs#L158) | 1 | set | `ByteMap<S, T>.LeafNode.Value.set` |
| [Common/ByteMap.cs:161](Src/Core/Common/ByteMap.cs#L161) | 5 | ctor | `ByteMap<S, T>.LeafNode.LeafNode(byte, T)` |
| [Common/DependencyCollection.cs:30](Src/Core/Common/DependencyCollection.cs#L30) | 1 | get | `DependencyCollection<S, T>.ResourceComparer.get` |
| [Common/DependencyCollection.cs:35](Src/Core/Common/DependencyCollection.cs#L35) | 1 | get | `DependencyCollection<S, T>.RoleComparer.get` |
| [Common/EquivalenceRelation.cs:64](Src/Core/Common/EquivalenceRelation.cs#L64) | 7 | get | `EquivalenceRelation<T>.Representatives.get` |
| [Common/EquivalenceRelation.cs:75](Src/Core/Common/EquivalenceRelation.cs#L75) | 4 | get | `EquivalenceRelation<T>.Elements.get` |
| [Common/EquivalenceRelation.cs:84](Src/Core/Common/EquivalenceRelation.cs#L84) | 4 | method | `EquivalenceRelation<T>.Contains(T)` |
| [Common/EquivalenceRelation.cs:174](Src/Core/Common/EquivalenceRelation.cs#L174) | 18 | method | `EquivalenceRelation<T>.IsInTrackSet(T, int, T)` |
| [Common/EquivalenceRelation.cs:353](Src/Core/Common/EquivalenceRelation.cs#L353) | 1 | get | `EquivalenceRelation<T>.Node.Rank.get` |
| [Common/Extras/BitMethods.cs:12](Src/Core/Common/Extras/BitMethods.cs#L12) | 1 | field | `BitMethods.CHUNKSIZE` |
| [Common/Extras/BitMethods.cs:34](Src/Core/Common/Extras/BitMethods.cs#L34) | 9 | method | `BitMethods.LeadingZeroCount(uint)` |
| [Common/Extras/EnumerableMethods.cs:11](Src/Core/Common/Extras/EnumerableMethods.cs#L11) | 4 | method | `EnumerableMethods.None<T>()` |
| [Common/Extras/EnumerableMethods.cs:27](Src/Core/Common/Extras/EnumerableMethods.cs#L27) | 6 | method | `EnumerableMethods.GetEnumerable<T>(T, T, T)` |
| [Common/Extras/EnumerableMethods.cs:34](Src/Core/Common/Extras/EnumerableMethods.cs#L34) | 7 | method | `EnumerableMethods.GetEnumerable<T>(T, T, T, T)` |
| [Common/Extras/EnumerableMethods.cs:42](Src/Core/Common/Extras/EnumerableMethods.cs#L42) | 12 | method | `EnumerableMethods.GetEnumerable<T>(T[])` |
| [Common/Extras/EnumerableMethods.cs:89](Src/Core/Common/Extras/EnumerableMethods.cs#L89) | 12 | method | `EnumerableMethods.IsSeveral<T>(IEnumerable<T>)` |
| [Common/Extras/EnumerableMethods.cs:102](Src/Core/Common/Extras/EnumerableMethods.cs#L102) | 12 | method | `EnumerableMethods.IsOne<T>(IEnumerable<T>)` |
| [Common/Extras/EnumerableMethods.cs:133](Src/Core/Common/Extras/EnumerableMethods.cs#L133) | 9 | method | `EnumerableMethods.Append<T>(IEnumerable<T>, T)` |
| [Common/Extras/EnumerableMethods.cs:191](Src/Core/Common/Extras/EnumerableMethods.cs#L191) | 15 | method | `EnumerableMethods.ReverseArray<T>(T[])` |
| [Common/Extras/EnumerableMethods.cs:207](Src/Core/Common/Extras/EnumerableMethods.cs#L207) | 17 | method | `EnumerableMethods.ReverseArray<T>(T[], int)` |
| [Common/Extras/EnumerableMethods.cs:228](Src/Core/Common/Extras/EnumerableMethods.cs#L228) | 27 | method | `EnumerableMethods.ToString<T>(IEnumerable<T>, string, Func<T, string>)` |
| [Common/Extras/Z3Utilities.cs:30](Src/Core/Common/Extras/Z3Utilities.cs#L30) | 5 | method | `Z3Utilities.Implies(BoolExpr, Context, BoolExpr)` |
| [Common/Extras/Z3Utilities.cs:36](Src/Core/Common/Extras/Z3Utilities.cs#L36) | 5 | method | `Z3Utilities.Iff(BoolExpr, Context, BoolExpr)` |
| [Common/Extras/Z3Utilities.cs:104](Src/Core/Common/Extras/Z3Utilities.cs#L104) | 5 | method | `Z3Utilities.UGt(BitVecExpr, Context, BitVecExpr)` |
| [Common/Extras/Z3Utilities.cs:128](Src/Core/Common/Extras/Z3Utilities.cs#L128) | 5 | method | `Z3Utilities.ULt(BitVecExpr, Context, BitVecExpr)` |
| [Common/Extras/Z3Utilities.cs:140](Src/Core/Common/Extras/Z3Utilities.cs#L140) | 5 | method | `Z3Utilities.Mod(IntExpr, Context, IntExpr)` |
| [Common/FixedDomMap.cs:34](Src/Core/Common/FixedDomMap.cs#L34) | 7 | get | `FixedDomMap<S, T>.Keys.get` |
| [Common/FixedDomMap.cs:66](Src/Core/Common/FixedDomMap.cs#L66) | 17 | get | `FixedDomMap<S, T>.Reverse.get` |
| [Common/FixedDomMap.cs:87](Src/Core/Common/FixedDomMap.cs#L87) | 4 | get | `FixedDomMap<S, T>.Comparer.get` |
| [Common/FixedDomMap.cs:187](Src/Core/Common/FixedDomMap.cs#L187) | 4 | method | `FixedDomMap<S, T>.ContainsKey(S)` |
| [Common/FixedDomMap.cs:192](Src/Core/Common/FixedDomMap.cs#L192) | 22 | method | `FixedDomMap<S, T>.TryFindValue(S, out T)` |
| [Common/FixedDomMap.cs:221](Src/Core/Common/FixedDomMap.cs#L221) | 4 | method | `FixedDomMap<S, T>.GetSomeKey()` |
| [Common/FixedDomMap.cs:231](Src/Core/Common/FixedDomMap.cs#L231) | 23 | method | `FixedDomMap<S, T>.GetEnumerable(S)` |
| [Common/GenericMap.cs:10](Src/Core/Common/GenericMap.cs#L10) | 3 | ctor | `GenericMap<TKey, TValue>.GenericMap()` |
| [Common/GenericMap.cs:14](Src/Core/Common/GenericMap.cs#L14) | 3 | ctor | `GenericMap<TKey, TValue>.GenericMap(GenericMap<TKey, TValue>)` |
| [Common/GenericMap.cs:36](Src/Core/Common/GenericMap.cs#L36) | 11 | method | `GenericMap<TKey, TValue>.SetExistingKey(TKey, TValue)` |
| [Common/GenericMap.cs:76](Src/Core/Common/GenericMap.cs#L76) | 26 | method | `GenericMap<TKey, TValue>.GetEnumerable(TKey)` |
| [Common/GenericMap.cs:147](Src/Core/Common/GenericMap.cs#L147) | 31 | method | `GenericMap<TKey, TValue>.GetGLB(TKey, out TKey, out TValue)` |
| [Common/GenericMap.cs:183](Src/Core/Common/GenericMap.cs#L183) | 28 | method | `GenericMap<TKey, TValue>.GetLUB(TKey, out TKey, out TValue)` |
| [Common/Impossible.cs:14](Src/Core/Common/Impossible.cs#L14) | 3 | ctor | `Impossible.Impossible(string)` |
| [Common/LiftedRational.cs:12](Src/Core/Common/LiftedRational.cs#L12) | 1 | field | `LiftedRational.kind` |
| [Common/LiftedRational.cs:13](Src/Core/Common/LiftedRational.cs#L13) | 1 | field | `LiftedRational.value` |
| [Common/LiftedRational.cs:17](Src/Core/Common/LiftedRational.cs#L17) | 1 | get | `LiftedRational.MinusInfty.get` |
| [Common/LiftedRational.cs:22](Src/Core/Common/LiftedRational.cs#L22) | 1 | get | `LiftedRational.PlusInfty.get` |
| [Common/LiftedRational.cs:27](Src/Core/Common/LiftedRational.cs#L27) | 1 | get | `LiftedRational.Zero.get` |
| [Common/LiftedRational.cs:32](Src/Core/Common/LiftedRational.cs#L32) | 1 | get | `LiftedRational.One.get` |
| [Common/LiftedRational.cs:37](Src/Core/Common/LiftedRational.cs#L37) | 1 | get | `LiftedRational.MinusOne.get` |
| [Common/LiftedRational.cs:42](Src/Core/Common/LiftedRational.cs#L42) | 1 | get | `LiftedRational.Value.get` |
| [Common/LiftedRational.cs:47](Src/Core/Common/LiftedRational.cs#L47) | 1 | get | `LiftedRational.Kind.get` |
| [Common/LiftedRational.cs:50](Src/Core/Common/LiftedRational.cs#L50) | 5 | ctor | `LiftedRational.LiftedRational(Rational)` |
| [Common/LiftedRational.cs:56](Src/Core/Common/LiftedRational.cs#L56) | 5 | ctor | `LiftedRational.LiftedRational(bool)` |
| [Common/LiftedRational.cs:63](Src/Core/Common/LiftedRational.cs#L63) | 17 | operator | `LiftedRational.operator <(LiftedRational, LiftedRational)` |
| [Common/LiftedRational.cs:81](Src/Core/Common/LiftedRational.cs#L81) | 17 | operator | `LiftedRational.operator >(LiftedRational, LiftedRational)` |
| [Common/LiftedRational.cs:99](Src/Core/Common/LiftedRational.cs#L99) | 17 | operator | `LiftedRational.operator <=(LiftedRational, LiftedRational)` |
| [Common/LiftedRational.cs:117](Src/Core/Common/LiftedRational.cs#L117) | 17 | operator | `LiftedRational.operator >=(LiftedRational, LiftedRational)` |
| [Common/LiftedRational.cs:135](Src/Core/Common/LiftedRational.cs#L135) | 15 | operator | `LiftedRational.operator ==(LiftedRational, LiftedRational)` |
| [Common/LiftedRational.cs:151](Src/Core/Common/LiftedRational.cs#L151) | 15 | operator | `LiftedRational.operator !=(LiftedRational, LiftedRational)` |
| [Common/LiftedRational.cs:167](Src/Core/Common/LiftedRational.cs#L167) | 4 | method | `LiftedRational.Max(LiftedRational, LiftedRational)` |
| [Common/LiftedRational.cs:172](Src/Core/Common/LiftedRational.cs#L172) | 4 | method | `LiftedRational.Min(LiftedRational, LiftedRational)` |
| [Common/LiftedRational.cs:177](Src/Core/Common/LiftedRational.cs#L177) | 9 | method | `LiftedRational.Equals(object)` |
| [Common/LiftedRational.cs:187](Src/Core/Common/LiftedRational.cs#L187) | 4 | method | `LiftedRational.GetHashCode()` |
| [Common/LiftedRational.cs:192](Src/Core/Common/LiftedRational.cs#L192) | 14 | method | `LiftedRational.ToString()` |
| [Common/Map.cs:1195](Src/Core/Common/Map.cs#L1195) | 3 | method | `Map<S, T>.Node.ClearPhantomNode(Map<S, T>)` |
| [Common/MutableTuple.cs:38](Src/Core/Common/MutableTuple.cs#L38) | 4 | ctor | `MutableTuple<T1, T2>.MutableTuple()` |
| [Common/MutableTuple.cs:70](Src/Core/Common/MutableTuple.cs#L70) | 4 | ctor | `MutableTuple<T1, T2, T3>.MutableTuple()` |
| [Common/PartiallyOrderedCollection.cs:17](Src/Core/Common/PartiallyOrderedCollection.cs#L17) | 1 | field | `PartiallyOrderedCollection<T>.comparison` |
| [Common/PartiallyOrderedCollection.cs:18](Src/Core/Common/PartiallyOrderedCollection.cs#L18) | 1 | field | `PartiallyOrderedCollection<T>.elements` |
| [Common/PartiallyOrderedCollection.cs:23](Src/Core/Common/PartiallyOrderedCollection.cs#L23) | 1 | field | `PartiallyOrderedCollection<T>.minima` |
| [Common/PartiallyOrderedCollection.cs:27](Src/Core/Common/PartiallyOrderedCollection.cs#L27) | 1 | get | `PartiallyOrderedCollection<T>.Order.get` |
| [Common/PartiallyOrderedCollection.cs:28](Src/Core/Common/PartiallyOrderedCollection.cs#L28) | 1 | set | `PartiallyOrderedCollection<T>.Order.set` |
| [Common/PartiallyOrderedCollection.cs:33](Src/Core/Common/PartiallyOrderedCollection.cs#L33) | 1 | get | `PartiallyOrderedCollection<T>.Count.get` |
| [Common/PartiallyOrderedCollection.cs:38](Src/Core/Common/PartiallyOrderedCollection.cs#L38) | 7 | get | `PartiallyOrderedCollection<T>.Elements.get` |
| [Common/PartiallyOrderedCollection.cs:51](Src/Core/Common/PartiallyOrderedCollection.cs#L51) | 8 | ctor | `PartiallyOrderedCollection<T>.PartiallyOrderedCollection(PartialOrder<T>, Comparison<T>)` |
| [Common/PartiallyOrderedCollection.cs:60](Src/Core/Common/PartiallyOrderedCollection.cs#L60) | 21 | method | `PartiallyOrderedCollection<T>.Verify()` |
| [Common/PartiallyOrderedCollection.cs:82](Src/Core/Common/PartiallyOrderedCollection.cs#L82) | 94 | method | `PartiallyOrderedCollection<T>.Add(T)` |
| [Common/PartiallyOrderedCollection.cs:215](Src/Core/Common/PartiallyOrderedCollection.cs#L215) | 1 | field | `PartiallyOrderedCollection<T>.Node.downMark` |
| [Common/PartiallyOrderedCollection.cs:219](Src/Core/Common/PartiallyOrderedCollection.cs#L219) | 1 | get | `PartiallyOrderedCollection<T>.Node.GLBs.get` |
| [Common/PartiallyOrderedCollection.cs:220](Src/Core/Common/PartiallyOrderedCollection.cs#L220) | 1 | set | `PartiallyOrderedCollection<T>.Node.GLBs.set` |
| [Common/PartiallyOrderedCollection.cs:225](Src/Core/Common/PartiallyOrderedCollection.cs#L225) | 1 | get | `PartiallyOrderedCollection<T>.Node.LUBs.get` |
| [Common/PartiallyOrderedCollection.cs:226](Src/Core/Common/PartiallyOrderedCollection.cs#L226) | 1 | set | `PartiallyOrderedCollection<T>.Node.LUBs.set` |
| [Common/PartiallyOrderedCollection.cs:231](Src/Core/Common/PartiallyOrderedCollection.cs#L231) | 1 | get | `PartiallyOrderedCollection<T>.Node.Owner.get` |
| [Common/PartiallyOrderedCollection.cs:232](Src/Core/Common/PartiallyOrderedCollection.cs#L232) | 1 | set | `PartiallyOrderedCollection<T>.Node.Owner.set` |
| [Common/PartiallyOrderedCollection.cs:237](Src/Core/Common/PartiallyOrderedCollection.cs#L237) | 1 | get | `PartiallyOrderedCollection<T>.Node.Value.get` |
| [Common/PartiallyOrderedCollection.cs:238](Src/Core/Common/PartiallyOrderedCollection.cs#L238) | 1 | set | `PartiallyOrderedCollection<T>.Node.Value.set` |
| [Common/PartiallyOrderedCollection.cs:243](Src/Core/Common/PartiallyOrderedCollection.cs#L243) | 4 | get | `PartiallyOrderedCollection<T>.Node.IsDownMarked.get` |
| [Common/PartiallyOrderedCollection.cs:249](Src/Core/Common/PartiallyOrderedCollection.cs#L249) | 7 | ctor | `PartiallyOrderedCollection<T>.Node.Node(T, Set<PartiallyOrderedCollection<T>.Node>, Set<Partial...` |
| [Common/PartiallyOrderedCollection.cs:263](Src/Core/Common/PartiallyOrderedCollection.cs#L263) | 9 | method | `PartiallyOrderedCollection<T>.Node.MarkDownCone(Set<PartiallyOrderedCollection<T>.Node>)` |
| [Common/PartiallyOrderedCollection.cs:273](Src/Core/Common/PartiallyOrderedCollection.cs#L273) | 4 | method | `PartiallyOrderedCollection<T>.Node.Compare(PartiallyOrderedCollection<T>.Node, PartiallyOrderedCollec...` |
| [Common/PartiallyOrderedCollection.cs:278](Src/Core/Common/PartiallyOrderedCollection.cs#L278) | 14 | method | `PartiallyOrderedCollection<T>.Node.MarkDownCone(PartiallyOrderedCollection<T>.Node, Set<PartiallyO...` |

### C3. Old command-line code (4 members, 117 lines)

| Location | Lines | Kind | Member |
|---|---:|---|---|
| [CommandLine/CommandInterface.cs:35](Src/CommandLine/CommandInterface.cs#L35) | 1 | const | `CommandInterface.UnkSwitchMsg` |
| [CommandLine/CommandInterface.cs:1436](Src/CommandLine/CommandInterface.cs#L1436) | 46 | method | `CommandInterface.DoSolveOld(string)` |
| [CommandLine/CommandInterface.cs:2787](Src/CommandLine/CommandInterface.cs#L2787) | 43 | method | `CommandInterface.ExpandTypeTerm(Term, Stack<string>)` |
| [CommandLine/CommandInterface.cs:2831](Src/CommandLine/CommandInterface.cs#L2831) | 27 | method | `CommandInterface.LoadFromSameFolder(object, ResolveEventArgs)` |

### C3. Unused parser-visitor code (2 members, 14 lines)

| Location | Lines | Kind | Member |
|---|---:|---|---|
| [API/Parser/FormulaVisitor.cs:872](Src/Core/API/Parser/FormulaVisitor.cs#L872) | 8 | method | `FormulaVisitor.StartMachine(string, Span)` |
| [API/Parser/FormulaVisitor.cs:1020](Src/Core/API/Parser/FormulaVisitor.cs#L1020) | 6 | method | `FormulaVisitor.AppendChoice()` |

### C3. Small leftovers (47 members, 252 lines)

| Location | Lines | Kind | Member |
|---|---:|---|---|
| [API/ASTQueries/ASTSchema.cs:49](Src/Core/API/ASTQueries/ASTSchema.cs#L49) | 1 | field | `ASTSchema.IsParamType` |
| [API/ASTQueries/ASTSchema.cs:57](Src/Core/API/ASTQueries/ASTSchema.cs#L57) | 1 | field | `ASTSchema.IsAtom` |
| [API/ASTQueries/ASTSchema.cs:59](Src/Core/API/ASTQueries/ASTSchema.cs#L59) | 1 | field | `ASTSchema.IsDomOrTrans` |
| [API/Base/ASTComputationBase.cs:56](Src/Core/API/Base/ASTComputationBase.cs#L56) | 4 | method | `ASTComputationBase.ControlToken.Resume()` |
| [API/Base/ASTComputationUpDown.cs:34](Src/Core/API/Base/ASTComputationUpDown.cs#L34) | 36 | method | `ASTComputationUpDown<S, T>.Resume()` |
| [API/Base/Builder.cs:2324](Src/Core/API/Base/Builder.cs#L2324) | 4 | method | `Builder.IsFind(Node)` |
| [API/Base/Builder.cs:2387](Src/Core/API/Base/Builder.cs#L2387) | 4 | method | `Builder.IsParamType(Node)` |
| [API/Base/Builder.cs:2407](Src/Core/API/Base/Builder.cs#L2407) | 4 | method | `Builder.IsUnnDecl(Node)` |
| [API/Base/Builder.cs:2477](Src/Core/API/Base/Builder.cs#L2477) | 4 | method | `Builder.IsFolder(Node)` |
| [API/Base/Builder.cs:2492](Src/Core/API/Base/Builder.cs#L2492) | 4 | method | `Builder.IsProperty(Node)` |
| [API/Base/BuilderRef.cs:23](Src/Core/API/Base/BuilderRef.cs#L23) | 1 | get | `BuilderRef.RefId.get` |
| [API/Base/Locator.cs:20](Src/Core/API/Base/Locator.cs#L20) | 1 | field | `Locator.EmptyArgs` |
| [API/Base/Locator.cs:22](Src/Core/API/Base/Locator.cs#L22) | 2 | field | `Locator.unknownProgram` |
| [API/Base/Locator.cs:27](Src/Core/API/Base/Locator.cs#L27) | 1 | get | `Locator.UnknownProgram.get` |
| [API/Generators/CSharpDataModelGen.cs:36](Src/Core/API/Generators/CSharpDataModelGen.cs#L36) | 1 | const | `CSharpDataModelGen.StringCnstClassName` |
| [API/Nodes/Node.cs:16](Src/Core/API/Nodes/Node.cs#L16) | 1 | field | `Node.noNodes` |
| [API/Nodes/Property.cs:39](Src/Core/API/Nodes/Property.cs#L39) | 10 | ctor | `Property.Property(Span, string, Node)` |
| [API/Parser/FormulaVisitor.cs:2586](Src/Core/API/Parser/FormulaVisitor.cs#L2586) | 1 | get | `FormulaVisitor.ApplyInfo.Arity.get` |
| [API/Parser/FormulaVisitor.cs:2641](Src/Core/API/Parser/FormulaVisitor.cs#L2641) | 1 | get | `FormulaVisitor.RelApplyInfo.Arity.get` |
| [API/Results/GenerateResult.cs:23](Src/Core/API/Results/GenerateResult.cs#L23) | 1 | set | `GenerateResult.Module.set` |
| [API/Results/GenerateResult.cs:42](Src/Core/API/Results/GenerateResult.cs#L42) | 12 | method | `GenerateResult.AddFlags(IEnumerable<Flag>)` |
| [API/Results/GenerateResult.cs:55](Src/Core/API/Results/GenerateResult.cs#L55) | 4 | method | `GenerateResult.Failed()` |
| [API/Results/ObjectGraphResult.cs:49](Src/Core/API/Results/ObjectGraphResult.cs#L49) | 12 | method | `ObjectGraphResult.AddFlags(IEnumerable<Flag>)` |
| [API/Results/ObjectGraphResult.cs:62](Src/Core/API/Results/ObjectGraphResult.cs#L62) | 4 | method | `ObjectGraphResult.Failed()` |
| [Common/Rules/Executer.cs:934](Src/Core/Common/Rules/Executer.cs#L934) | 10 | method | `Executer.Compare(Tuple<CoreRule, int>, Tuple<CoreRule, int>)` |
| [Common/Rules/RuleTable.cs:40](Src/Core/Common/Rules/RuleTable.cs#L40) | 6 | field | `RuleTable.IdQuery` |
| [Common/Symbols/OpLibrary.cs:39](Src/Core/Common/Symbols/OpLibrary.cs#L39) | 1 | field | `OpLibrary.FiveNoCompr` |
| [Common/Symbols/OpLibrary.cs:596](Src/Core/Common/Symbols/OpLibrary.cs#L596) | 4 | method | `OpLibrary.Evaluator_NotImplemented(Executer, Bindable[])` |
| [Common/Symbols/OpLibrary.cs:3389](Src/Core/Common/Symbols/OpLibrary.cs#L3389) | 1 | get | `OpLibrary.TypeApprox_NotImplemented_Down.get` |
| [Common/Symbols/OpLibrary.cs:3394](Src/Core/Common/Symbols/OpLibrary.cs#L3394) | 1 | get | `OpLibrary.TypeApprox_NotImplemented_Up.get` |
| [Common/Symbols/OpLibrary.cs:3397](Src/Core/Common/Symbols/OpLibrary.cs#L3397) | 4 | method | `OpLibrary.NotImplementedApprox(TermIndex, Term[])` |
| [Common/Symbols/SymbolTable.cs:35](Src/Core/Common/Symbols/SymbolTable.cs#L35) | 1 | const | `SymbolTable.SubPrefixName` |
| [Common/Symbols/SymbolTable.cs:4363](Src/Core/Common/Symbols/SymbolTable.cs#L4363) | 9 | method | `SymbolTable.ProductivityGraph.ProductivityNode.Compare(SymbolTable.ProductivityGraph.ProductivityNode, Symb...` |
| [Common/Symbols/SymbolTypes/UserSymbol.cs:145](Src/Core/Common/Symbols/SymbolTypes/UserSymbol.cs#L145) | 5 | method | `UserSymbol.CopyCanonicalForm(Span, string)` |
| [Common/Terms/AppFreeCanUnn.cs:93](Src/Core/Common/Terms/AppFreeCanUnn.cs#L93) | 1 | get | `AppFreeCanUnn.CanonicalSize.get` |
| [Common/Terms/TermIndex.cs:69](Src/Core/Common/Terms/TermIndex.cs#L69) | 1 | field | `TermIndex.typeConstants` |
| [Common/Terms/TermIndex.cs:96](Src/Core/Common/Terms/TermIndex.cs#L96) | 4 | get | `TermIndex.Count.get` |
| [Common/Terms/TermIndex.cs:702](Src/Core/Common/Terms/TermIndex.cs#L702) | 13 | method | `TermIndex.ParseGroundTerm(string, Configuration, List<Flag>, out Term)` |
| [Common/Terms/TermIndex.cs:1460](Src/Core/Common/Terms/TermIndex.cs#L1460) | 19 | method | `TermIndex.ToTypeConstant(UserSymbol)` |
| [Common/Terms/TermIndex.cs:1497](Src/Core/Common/Terms/TermIndex.cs#L1497) | 18 | method | `TermIndex.ExpandConArgs(Term)` |
| [Compiler/ActionSet.cs:32](Src/Core/Compiler/ActionSet.cs#L32) | 1 | field | `ActionSet.EmptyHeadVars` |
| [Compiler/ActionSet.cs:33](Src/Core/Compiler/ActionSet.cs#L33) | 6 | field | `ActionSet.IdQueryRule` |
| [Compiler/FactSet.cs:53](Src/Core/Compiler/FactSet.cs#L53) | 4 | get | `FactSet.SourceProgram.get` |
| [Compiler/Location.cs:50](Src/Core/Compiler/Location.cs#L50) | 6 | method | `Location.MkLocation(Node, IEnumerable<ChildInfo>)` |
| [Compiler/Optimizer.cs:20](Src/Core/Compiler/Optimizer.cs#L20) | 1 | field | `Optimizer.EmptySet` |
| [Compiler/Optimizer.cs:445](Src/Core/Compiler/Optimizer.cs#L445) | 1 | field | `Optimizer.ItemData.EmptySet` |
| [Compiler/Optimizer.cs:556](Src/Core/Compiler/Optimizer.cs#L556) | 20 | ctor | `Optimizer.ItemData.ItemData(Term, ComprehensionData)` |

### D1. Debug aids (38 members, 712 lines)

| Location | Lines | Kind | Member |
|---|---:|---|---|
| [API/Plugins/SourcePositioner.cs:212](Src/Core/API/Plugins/SourcePositioner.cs#L212) | 24 | method | `SourcePositioner.LineColTransform.Debug_Print()` |
| [Common/Composites/CoreTSystem.cs:319](Src/Core/Common/Composites/CoreTSystem.cs#L319) | 12 | method | `CoreTSystem.Print(Namespace)` |
| [Common/DependencyCollection.cs:93](Src/Core/Common/DependencyCollection.cs#L93) | 95 | method | `DependencyCollection<S, T>.Debug_PrintCollection(Func<S, string>, Func<T, string>, bool)` |
| [Common/EquivalenceRelation.cs:263](Src/Core/Common/EquivalenceRelation.cs#L263) | 52 | method | `EquivalenceRelation<T>.Debug_PrintRelation(Func<T, string>)` |
| [Common/Extras/MessageHelpers.cs:73](Src/Core/Common/Extras/MessageHelpers.cs#L73) | 16 | method | `MessageHelpers.Debug_GetSmallTermString(IEnumerable<Term>)` |
| [Common/PartiallyOrderedCollection.cs:177](Src/Core/Common/PartiallyOrderedCollection.cs#L177) | 29 | method | `PartiallyOrderedCollection<T>.Debug_Print()` |
| [Common/Rules/CoreRule.cs:709](Src/Core/Common/Rules/CoreRule.cs#L709) | 11 | method | `CoreRule.Debug_Print(Map<Term, Set<Term>>)` |
| [Common/Rules/Executer.cs:533](Src/Core/Common/Rules/Executer.cs#L533) | 31 | method | `Executer.Debug_PrintIndex()` |
| [Common/Rules/Executer.cs:663](Src/Core/Common/Rules/Executer.cs#L663) | 12 | method | `Executer.PrintSymbToIndexMap()` |
| [Common/Rules/Executer.cs:1143](Src/Core/Common/Rules/Executer.cs#L1143) | 8 | method | `Executer.ProofState.Debug_VerifyProofConsistency()` |
| [Common/Rules/Executer.cs:1523](Src/Core/Common/Rules/Executer.cs#L1523) | 33 | method | `Executer.SubIndex.Debug_PrintSubindex()` |
| [Common/Rules/ExecuterStatistics.cs:138](Src/Core/Common/Rules/ExecuterStatistics.cs#L138) | 4 | method | `ExecuterStatistics.GetStatistics(CoreRule)` |
| [Common/Rules/RuleTable.cs:1260](Src/Core/Common/Rules/RuleTable.cs#L1260) | 29 | method | `RuleTable.Debug_PrintRuleTable()` |
| [Common/Symbols/SizeExpr.cs:163](Src/Core/Common/Symbols/SizeExpr.cs#L163) | 34 | method | `SizeExpr.Debug_ToString()` |
| [Common/Terms/SubtermMatcher.cs:360](Src/Core/Common/Terms/SubtermMatcher.cs#L360) | 41 | method | `SubtermMatcher.Debug_Print()` |
| [Compiler/ComprehensionData.cs:148](Src/Core/Compiler/ComprehensionData.cs#L148) | 12 | method | `ComprehensionData.Debug_Print()` |
| [Compiler/ConstraintSystem.cs:344](Src/Core/Compiler/ConstraintSystem.cs#L344) | 30 | method | `ConstraintSystem.Debug_ClassPrintTypes()` |
| [Compiler/ConstraintSystem.cs:4101](Src/Core/Compiler/ConstraintSystem.cs#L4101) | 25 | method | `ConstraintSystem.ConstraintCompiler.Definition.Debug_PrintDefinition()` |
| [Compiler/Optimizer.cs:390](Src/Core/Compiler/Optimizer.cs#L390) | 27 | method | `Optimizer.Debug_PrintOrderData(int, LinkedList<Tuple<Optimizer.ItemData, LinkedList<Optimizer.Item...` |
| [Compiler/Optimizer.cs:418](Src/Core/Compiler/Optimizer.cs#L418) | 19 | method | `Optimizer.Debug_PrintItems(IEnumerable<Optimizer.ItemData>)` |
| [Compiler/Optimizer.cs:780](Src/Core/Compiler/Optimizer.cs#L780) | 25 | method | `Optimizer.OrientationData.Debug_Print()` |
| [Solver/Execution/SymElement.cs:313](Src/Core/Solver/Execution/SymElement.cs#L313) | 4 | method | `SymElement.Debug_Print()` |
| [Solver/Execution/SymExecuter.cs:611](Src/Core/Solver/Execution/SymExecuter.cs#L611) | 4 | method | `SymExecuter.PrintRecursionConflict(BoolExpr)` |
| [Solver/Execution/SymExecuter.cs:1035](Src/Core/Solver/Execution/SymExecuter.cs#L1035) | 9 | method | `SymExecuter.PrintSymbolicConstants(Model)` |
| [Solver/Execution/TermEncIndex.cs:507](Src/Core/Solver/Execution/TermEncIndex.cs#L507) | 9 | method | `TermEncIndex.Debug_Print()` |
| [Solver/TypeEmbedding/ConstructorEmbedding.cs:236](Src/Core/Solver/TypeEmbedding/ConstructorEmbedding.cs#L236) | 13 | method | `ConstructorEmbedding.Debug_Print()` |
| [Solver/TypeEmbedding/EnumEmbedding.cs:261](Src/Core/Solver/TypeEmbedding/EnumEmbedding.cs#L261) | 16 | method | `EnumEmbedding.Debug_Print()` |
| [Solver/TypeEmbedding/ITypeEmbedding.cs:101](Src/Core/Solver/TypeEmbedding/ITypeEmbedding.cs#L101) | 1 | method | `ITypeEmbedding.Debug_Print()` |
| [Solver/TypeEmbedding/IntRangeEmbedding.cs:276](Src/Core/Solver/TypeEmbedding/IntRangeEmbedding.cs#L276) | 16 | method | `IntRangeEmbedding.Debug_Print()` |
| [Solver/TypeEmbedding/IntegerEmbedding.cs:191](Src/Core/Solver/TypeEmbedding/IntegerEmbedding.cs#L191) | 5 | method | `IntegerEmbedding.Debug_Print()` |
| [Solver/TypeEmbedding/NaturalEmbedding.cs:290](Src/Core/Solver/TypeEmbedding/NaturalEmbedding.cs#L290) | 9 | method | `NaturalEmbedding.Debug_Print()` |
| [Solver/TypeEmbedding/NegIntegerEmbedding.cs:282](Src/Core/Solver/TypeEmbedding/NegIntegerEmbedding.cs#L282) | 9 | method | `NegIntegerEmbedding.Debug_Print()` |
| [Solver/TypeEmbedding/PosIntegerEmbedding.cs:282](Src/Core/Solver/TypeEmbedding/PosIntegerEmbedding.cs#L282) | 9 | method | `PosIntegerEmbedding.Debug_Print()` |
| [Solver/TypeEmbedding/RealEmbedding.cs:225](Src/Core/Solver/TypeEmbedding/RealEmbedding.cs#L225) | 5 | method | `RealEmbedding.Debug_Print()` |
| [Solver/TypeEmbedding/SingletonEmbedding.cs:218](Src/Core/Solver/TypeEmbedding/SingletonEmbedding.cs#L218) | 8 | method | `SingletonEmbedding.Debug_Print()` |
| [Solver/TypeEmbedding/StringEmbedding.cs:336](Src/Core/Solver/TypeEmbedding/StringEmbedding.cs#L336) | 5 | method | `StringEmbedding.Debug_Print()` |
| [Solver/TypeEmbedding/TypeEmbedder.cs:519](Src/Core/Solver/TypeEmbedding/TypeEmbedder.cs#L519) | 7 | method | `TypeEmbedder.Debug_PrintEmbeddings()` |
| [Solver/TypeEmbedding/UnionEmbedding.cs:409](Src/Core/Solver/TypeEmbedding/UnionEmbedding.cs#L409) | 14 | method | `UnionEmbedding.Debug_Print()` |
