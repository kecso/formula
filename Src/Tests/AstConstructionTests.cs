using System;
using System.Linq;
using System.Reflection;
using Microsoft.Formula.API;
using Microsoft.Formula.API.Nodes;
using Microsoft.Formula.Common;
using Xunit;

namespace Tests
{
    /// <summary>
    /// Builds programs with the Builder and with the Factory and compares them with the parsed source text.
    /// </summary>
    [Collection("FormulaCollection")]
    public class AstConstructionTests
    {
        private const string Source = @"
domain D
{
  Color ::= { RED, 1 }.
  P ::= new (x: Integer, c: any Color).
  U ::= P + Color.
  F ::= fun (a: P -> b: Integer).
  q :- p is P(x, _), x > 1 + 2.
  conforms q.
}

model M of D
{
  P(1, RED).
  a is P(2, 1).
}";

        private static string PrintParsed(string source)
        {
            var result = RoundTripTests.ParseText(source, "built.4ml");
            Assert.True(result.Succeeded, "The expected source does not parse");
            return RoundTripTests.Print(result.Program);
        }

        private static string PrintProgram(params AST<Node>[] modules)
        {
            var prog = Factory.Instance.MkProgram(new ProgramName("built.4ml"));
            foreach (var m in modules)
            {
                prog = Factory.Instance.AddModule(prog, m);
            }

            return RoundTripTests.Print(prog);
        }

        private static void Ok(BuilderResultKind result)
        {
            Assert.Equal(BuilderResultKind.Success, result);
        }

        /// <summary>
        /// Adds the item on top of the stack to a stored container, using one of the builder's Add operations.
        /// </summary>
        private static void AddTo(Builder b, BuilderRef container, Func<bool, BuilderResultKind> add)
        {
            Ok(b.Load(container));
            Ok(add(true));
            Ok(b.Pop());
        }

        private static BuilderRef StoreTop(Builder b)
        {
            BuilderRef r;
            Ok(b.Store(out r));
            return r;
        }

        private static BuilderRef MkApp(Builder b, string function, params Action[] pushArgs)
        {
            Ok(b.PushId(function));
            Ok(b.PushFuncTerm());
            var app = StoreTop(b);
            foreach (var push in pushArgs)
            {
                push();
                AddTo(b, app, b.AddFuncTermArg);
            }

            return app;
        }

        [Fact]
        public void BuilderBuildsTheParsedProgram()
        {
            var b = new Builder();
            Ok(b.PushDomain("D", ComposeKind.None));
            var dom = StoreTop(b);

            //// Color ::= { RED, 1 }.
            Ok(b.PushEnum());
            var enm = StoreTop(b);
            Ok(b.PushId("RED"));
            AddTo(b, enm, b.AddEnumElement);
            Ok(b.PushCnst(1));
            AddTo(b, enm, b.AddEnumElement);
            Ok(b.Load(enm));
            Ok(b.PushUnnDecl("Color"));
            AddTo(b, dom, b.AddDomainTypeDecl);

            //// P ::= new (x: Integer, c: any Color).
            Ok(b.PushConDecl("P", true));
            var con = StoreTop(b);
            Ok(b.PushId("Integer"));
            Ok(b.PushField("x", false));
            AddTo(b, con, b.AddField);
            Ok(b.PushId("Color"));
            Ok(b.PushField("c", true));
            AddTo(b, con, b.AddField);
            Ok(b.Load(con));
            AddTo(b, dom, b.AddDomainTypeDecl);

            //// U ::= P + Color.
            Ok(b.PushUnion());
            var unn = StoreTop(b);
            Ok(b.PushId("P"));
            AddTo(b, unn, b.AddUnnCmp);
            Ok(b.PushId("Color"));
            AddTo(b, unn, b.AddUnnCmp);
            Ok(b.Load(unn));
            Ok(b.PushUnnDecl("U"));
            AddTo(b, dom, b.AddDomainTypeDecl);

            //// F ::= fun (a: P -> b: Integer).
            Ok(b.PushMapDecl("F", MapKind.Fun, true));
            var map = StoreTop(b);
            Ok(b.PushId("P"));
            Ok(b.PushField("a", false));
            AddTo(b, map, b.AddMapDom);
            Ok(b.PushId("Integer"));
            Ok(b.PushField("b", false));
            AddTo(b, map, b.AddMapCod);
            Ok(b.Load(map));
            AddTo(b, dom, b.AddDomainTypeDecl);

            //// q :- p is P(x, _), x > 1 + 2.
            Ok(b.PushRule());
            var rule = StoreTop(b);
            Ok(b.PushId("q"));
            AddTo(b, rule, b.AddRuleHead);
            Ok(b.PushBody());
            var body = StoreTop(b);

            Ok(b.PushId("p"));
            var match = MkApp(b, "P", () => Ok(b.PushId("x")), () => Ok(b.PushId("_")));
            Ok(b.Load(match));
            Ok(b.PushFind());
            AddTo(b, body, b.AddConjunct);

            Ok(b.PushFuncTerm(OpKind.Add));
            var sum = StoreTop(b);
            Ok(b.PushCnst(1));
            AddTo(b, sum, b.AddFuncTermArg);
            Ok(b.PushCnst(2));
            AddTo(b, sum, b.AddFuncTermArg);
            //// The left operand is pushed first.
            Ok(b.PushId("x"));
            Ok(b.Load(sum));
            Ok(b.PushRelConstr(RelKind.Gt));
            AddTo(b, body, b.AddConjunct);

            Ok(b.Load(body));
            AddTo(b, rule, b.AddRuleBody);
            Ok(b.Load(rule));
            AddTo(b, dom, b.AddDomainRule);

            //// conforms q.
            Ok(b.PushContract(ContractKind.ConformsProp));
            var contract = StoreTop(b);
            Ok(b.PushBody());
            var spec = StoreTop(b);
            Ok(b.PushId("q"));
            Ok(b.PushAnonFind());
            AddTo(b, spec, b.AddConjunct);
            Ok(b.Load(spec));
            AddTo(b, contract, b.AddContractSpec);
            Ok(b.Load(contract));
            AddTo(b, dom, b.AddDomainContract);

            //// model M of D { P(1, RED). a is P(2, 1). }
            Ok(b.PushModRef("D", null, null));
            Ok(b.PushModel("M", false, ComposeKind.None));
            var model = StoreTop(b);
            var fact1 = MkApp(b, "P", () => Ok(b.PushCnst(1)), () => Ok(b.PushId("RED")));
            Ok(b.Load(fact1));
            Ok(b.PushModelFactNoBinding());
            AddTo(b, model, b.AddModelFact);

            Ok(b.PushId("a"));
            var fact2 = MkApp(b, "P", () => Ok(b.PushCnst(2)), () => Ok(b.PushCnst(1)));
            Ok(b.Load(fact2));
            Ok(b.PushModelFact());
            AddTo(b, model, b.AddModelFact);

            int count;
            Ok(b.GetStackCount(out count));
            Assert.Equal(0, count);

            NodeKind kind;
            int children;
            string name;
            Ok(b.Load(dom));
            Ok(b.PeekNodeKind(out kind));
            Assert.Equal(NodeKind.Domain, kind);
            Ok(b.PeekChildCount(out children));
            Assert.True(children > 0);
            Ok(b.PeekStringAttribute(AttributeKind.Name, out name));
            Assert.Equal("D", name);
            Ok(b.Load(model));

            ImmutableArray<AST<Node>> asts;
            Assert.False(b.GetASTs(out asts));
            Assert.Equal(2, b.Close());
            Assert.True(b.GetASTs(out asts));

            //// The stack is listed from its top: the model, then the domain.
            Assert.Equal(PrintParsed(Source), PrintProgram(asts[1], asts[0]));
            Assert.Equal(BuilderResultKind.Fail_Closed, b.PushBody());
        }

        [Fact]
        public void BuilderRejectsOperationsOnAnEmptyStack()
        {
            //// Every Add operation needs a container and an item on the stack.
            var adds = typeof(Builder).GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Where(m => m.Name.StartsWith("Add") && m.ReturnType == typeof(BuilderResultKind))
                .ToArray();
            Assert.NotEmpty(adds);
            foreach (var add in adds)
            {
                var b = new Builder();
                var args = add.GetParameters().Select(p => p.HasDefaultValue ? p.DefaultValue : Activator.CreateInstance(p.ParameterType)).ToArray();
                Assert.True(BuilderResultKind.Fail_BadArgs == (BuilderResultKind)add.Invoke(b, args), add.Name + " accepted an empty stack");

                //// A wrong container is rejected as well.
                Ok(b.PushCnst(1));
                Ok(b.PushCnst(2));
                Assert.True(BuilderResultKind.Fail_BadArgs == (BuilderResultKind)add.Invoke(b, args), add.Name + " accepted two constants");

                b.Close();
                Assert.True(BuilderResultKind.Fail_Closed == (BuilderResultKind)add.Invoke(b, args), add.Name + " ran on a closed builder");
            }

            var empty = new Builder();
            BuilderRef unused;
            Assert.Equal(BuilderResultKind.Fail_BadArgs, empty.Pop());
            Assert.Equal(BuilderResultKind.Fail_BadArgs, empty.Store(out unused));
            Assert.Equal(BuilderResultKind.Fail_BadArgs, empty.Load(unused));
            Assert.Equal(BuilderResultKind.Fail_BadArgs, empty.PushFuncTerm());
            Assert.Equal(BuilderResultKind.Fail_BadArgs, empty.PushFind());
            Assert.Equal(BuilderResultKind.Fail_BadArgs, empty.PushRelConstr(RelKind.Eq));
            Assert.Equal(BuilderResultKind.Fail_BadArgs, empty.PushModel("M", false, ComposeKind.None));
            Assert.Equal(BuilderResultKind.Fail_BadArgs, empty.PushUnnDecl("U"));
            Assert.Equal(BuilderResultKind.Fail_BadArgs, empty.PushField("f", false));
            Assert.Equal(BuilderResultKind.Fail_BadArgs, empty.PushConDecl(null, true));
        }

        [Fact]
        public void FactoryBuildsTheParsedProgram()
        {
            const string source = @"
domain D
{
  P ::= new (x: Integer, c: any U).
  U ::= P + Integer.
  F ::= fun (a: P -> b: Integer).
  q :- p is P(x, _), x > 1 + 2.
  conforms q.
}

model M of D
{
  P(1, 2).
  a is P(2, 1).
}";
            var f = Factory.Instance;
            var dom = f.MkDomain("D", ComposeKind.None);

            var con = f.MkConDecl("P", true);
            con = f.AddField(con, f.MkField("x", f.MkId("Integer"), false));
            con = f.AddField(con, f.MkField("c", f.MkId("U"), true));
            dom = f.AddTypeDecl(dom, con);

            var unn = f.MkUnion();
            unn = f.AddUnnCmp(unn, f.MkId("P"));
            unn = f.AddUnnCmp(unn, f.MkId("Integer"));
            dom = f.AddTypeDecl(dom, f.MkUnnDecl("U", unn));

            var map = f.MkMapDecl("F", MapKind.Fun, true);
            map = f.AddMapDom(map, f.MkField("a", f.MkId("P"), false));
            map = f.AddMapCod(map, f.MkField("b", f.MkId("Integer"), false));
            dom = f.AddTypeDecl(dom, map);

            var body = f.MkBody();
            body = f.AddConjunct(body, f.MkFind(f.MkId("p"), f.MkFuncTerm(f.MkId("P"), default(Span), f.MkId("x"), f.MkId("_"))));
            body = f.AddConjunct(body, f.MkRelConstr(RelKind.Gt, f.MkId("x"), f.MkFuncTerm(OpKind.Add, default(Span), f.MkCnst(1), f.MkCnst(2))));
            var rule = f.MkRule();
            rule = f.AddHead(rule, f.MkId("q"));
            rule = f.AddBody(rule, body);
            dom = f.AddRule(dom, rule);

            var spec = f.AddConjunct(f.MkBody(), f.MkFind(null, f.MkId("q")));
            var contract = f.AddContractSpec(f.MkContract(ContractKind.ConformsProp), spec);
            dom = (AST<Domain>)f.AddContract(dom, contract);

            var model = f.MkModel("M", false, f.MkModRef("D", null, null), ComposeKind.None);
            model = f.AddFact(model, f.MkModelFact(null, f.MkFuncTerm(f.MkId("P"), default(Span), f.MkCnst(1), f.MkCnst(2))));
            model = f.AddFact(model, f.MkModelFact(f.MkId("a"), f.MkFuncTerm(f.MkId("P"), default(Span), f.MkCnst(2), f.MkCnst(1))));

            Assert.Equal(PrintParsed(source), PrintProgram(dom, model));
        }
    }
}
