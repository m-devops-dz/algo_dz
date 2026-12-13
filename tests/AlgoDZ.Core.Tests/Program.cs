using System;
using System.Collections.Generic;
using System.Linq;
using AlgoDZ.Core.Ast;
using AlgoDZ.Core.Diagnostics;
using AlgoDZ.Core.Runtime;
using AlgoDZ.Core.Serialization;
using AlgoDZ.Core.Syntax;
using AlgoDZ.Core.TypeChecking;

namespace AlgoDZ.Core.Tests
{
    internal static class Program
    {
        private static int _passed;
        private static int _failed;

        private static int Main()
        {
            RunTest("FormatSampleTextual_EN_and_FR", TestFormatSampleTextual);
            RunTest("ParseRoundTrip_EN_and_FR", TestParseRoundTrip);
            RunTest("TypeChecker_StrictRejectsTypeMismatch", TestStrictTypeChecker);
            RunTest("FlowchartVariableInference", TestFlowchartInference);
            RunTest("Interpreter_SampleSquare_StepByStep", TestInterpreterSquare);
            RunTest("Interpreter_ForWhileIf_SumEven", TestInterpreterLoopsAndIf);
            RunTest("Interpreter_InfiniteLoopGuard", TestInfiniteLoopGuard);
            RunTest("Serialization_RoundTrip", TestSerializationRoundTrip);

            Console.WriteLine($"\nSummary: {_passed} passed, {_failed} failed.");
            return _failed == 0 ? 0 : 1;
        }

        private static void RunTest(string name, Action test)
        {
            try
            {
                test();
                _passed++;
                Console.WriteLine($"[PASS] {name}");
            }
            catch (Exception ex)
            {
                _failed++;
                Console.WriteLine($"[FAIL] {name}: {ex.Message}");
            }
        }

        private static void Assert(bool cond, string message)
        {
            if (!cond) throw new Exception(message);
        }

        private static void TestFormatSampleTextual()
        {
            var doc = AlgorithmDocument.CreateSampleTextual();
            string en = AlgorithmFormatter.FormatDocument(doc, KeywordLanguage.English, AssignmentOperator.Equals);
            Assert(en.Contains("Algorithm test1"), "Missing Algorithm header");
            Assert(en.Contains("var a, b: integer;"), "Missing grouped var declaration");
            Assert(en.Contains("Read(a);"), "Missing Read(a);");
            Assert(en.Contains("b = a * a;"), "Missing b = a * a;");
            Assert(en.Contains("Write(b);"), "Missing Write(b);");

            string fr = AlgorithmFormatter.FormatDocument(doc, KeywordLanguage.French, AssignmentOperator.Arrow);
            Assert(fr.Contains("Algorithme test1"), "Missing French header");
            Assert(fr.Contains("var a, b: entier;"), "Missing French type");
            Assert(fr.Contains("Début"), "Missing Début");
            Assert(fr.Contains("Lire(a);"), "Missing Lire(a);");
            Assert(fr.Contains("b ← a * a;"), "Missing arrow assign");
            Assert(fr.Contains("Écrire(b);"), "Missing Écrire(b);");
        }

        private static void TestParseRoundTrip()
        {
            string src = @"Algorithm test1
    const pi = 3.14;
    var a, b: integer;
start
    Read(a);
    If (a > 0) then
        b = a * a;
    else
        b = 0;
    EndIf
    Write(""Res="", b);
end";
            var res = AlgorithmParser.Parse(src);
            Assert(res.Success, "Parse failed: " + string.Join("; ", res.Diagnostics));
            Assert(res.Document.Name == "test1", "Name mismatch");
            Assert(res.Document.Constants.Count == 1, "Const count mismatch");
            Assert(res.Document.Variables.Count == 2, "Var count mismatch");
            Assert(res.Document.Statements.Count == 3, "Statement count mismatch");
            Assert(res.Document.Statements[1] is IfStatement ifs && ifs.HasElse, "If-else missing");

            // French parse
            string frSrc = AlgorithmFormatter.FormatDocument(res.Document, KeywordLanguage.French, AssignmentOperator.Arrow);
            var frRes = AlgorithmParser.Parse(frSrc);
            Assert(frRes.Success, "French parse failed: " + string.Join("; ", frRes.Diagnostics));
            Assert(frRes.Document.Statements.Count == 3, "French statement count mismatch");
        }

        private static void TestStrictTypeChecker()
        {
            var doc = new AlgorithmDocument { Name = "bad", Mode = ProjectMode.Textual };
            doc.Variables.Add(new VariableDeclaration { Name = "x", Type = DataType.Integer });
            doc.Statements.Add(new AssignStatement { VariableName = "x", Expression = "\"hello\"" });
            doc.Statements.Add(new AssignStatement { VariableName = "y", Expression = "5" });

            var diags = TypeChecker.Validate(doc);
            Assert(diags.Any(d => d.Code == "TC_TYPE_MISMATCH"), "Expected TC_TYPE_MISMATCH");
            Assert(diags.Any(d => d.Code == "TC_UNDECLARED"), "Expected TC_UNDECLARED");
        }

        private static void TestFlowchartInference()
        {
            var fc = AlgorithmDocument.CreateSampleFlowchart();
            var inferred = TypeChecker.InferVariablesFromFlowchart(fc);
            Assert(inferred.Any(v => v.Name.Equals("x", StringComparison.OrdinalIgnoreCase)), "Expected x inferred");
            Assert(inferred.Any(v => v.Name.Equals("a", StringComparison.OrdinalIgnoreCase)), "Expected a inferred");
        }

        private static void TestInterpreterSquare()
        {
            var doc = AlgorithmDocument.CreateSampleTextual();
            var interp = new StepInterpreter(doc);
            Assert(interp.RunUntilPauseOrInput() == ExecutionState.WaitingForInput, "Expected WaitingForInput");
            Assert(interp.PendingInputVariable == "a", "Expected pending input 'a'");

            // Reject non-integer input in strict Textual mode
            Assert(!interp.ProvideInput("abc", out var err), "Should reject string for integer");
            Assert(err != null && err.Code == "ERR_INVALID_INPUT", "Expected ERR_INVALID_INPUT");

            Assert(interp.ProvideInput("7", out err), "Should accept 7");
            Assert(interp.RunUntilPauseOrInput() == ExecutionState.Completed, "Expected Completed");
            Assert(interp.OutputLines.Count == 1 && interp.OutputLines[0] == "49", $"Expected 49, got {string.Join(",", interp.OutputLines)}");
        }

        private static void TestInterpreterLoopsAndIf()
        {
            string src = @"Algorithm sum_even
    var i, s, n: integer;
start
    s = 0;
    n = 6;
    For i from 1 to n do
        If (i mod 2 = 0) then
            s = s + i;
        EndIf
    EndFor
    While (s > 10) do
        s = s - 1;
    EndWhile
    Write(s);
end";
            var res = AlgorithmParser.Parse(src);
            Assert(res.Success, "Parse failed");
            var diags = TypeChecker.Validate(res.Document);
            Assert(diags.Count == 0, "Unexpected type errors: " + string.Join("; ", diags));

            var interp = new StepInterpreter(res.Document);
            Assert(interp.RunUntilPauseOrInput() == ExecutionState.Completed, "Expected Completed");
            // Even numbers 1..6: 2+4+6 = 12, then While (s > 10) decrements to 10
            Assert(interp.OutputLines.Count == 1 && interp.OutputLines[0] == "10", $"Expected 10, got {string.Join(",", interp.OutputLines)}");
        }

        private static void TestInfiniteLoopGuard()
        {
            var doc = new AlgorithmDocument { Name = "inf", Mode = ProjectMode.Flowchart };
            doc.Statements.Add(new WhileStatement
            {
                Condition = "true",
                Body = new List<StatementNode> { new AssignStatement { VariableName = "x", Expression = "1" } }
            });
            var interp = new StepInterpreter(doc) { MaxSteps = 500 };
            Assert(interp.RunUntilPauseOrInput() == ExecutionState.Error, "Expected Error on infinite loop");
            Assert(interp.LastError.Code == "ERR_INFINITE_LOOP", "Expected ERR_INFINITE_LOOP");
        }

        private static void TestSerializationRoundTrip()
        {
            var fc = AlgorithmDocument.CreateSampleFlowchart();
            string json = ProjectSerializer.Serialize(fc);
            var restored = ProjectSerializer.Deserialize(json);
            Assert(restored.Name == fc.Name, "Name mismatch");
            Assert(restored.Mode == ProjectMode.Flowchart, "Mode mismatch");
            Assert(restored.Statements.Count == 2, "Statement count mismatch");
            Assert(restored.Statements[1] is IfStatement ifs && ifs.ThenBranch.Count == 2 && ifs.ElseBranch.Count == 2, "Branches mismatch");
        }
    }
}
