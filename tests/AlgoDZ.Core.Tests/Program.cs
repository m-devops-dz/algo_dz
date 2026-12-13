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
            RunTest("Curriculum_01_LinearEquation_ax_plus_b", TestLinearEquation);
            RunTest("Curriculum_02_Max3Numbers_And_ShortCircuit", TestMax3AndShortCircuit);
            RunTest("Curriculum_03_InfoSubjectAverage_FrenchComma", TestInfoAverage);
            RunTest("Curriculum_04_ClassAverage_PassFailResit", TestClassAveragePassFailResit);
            RunTest("Curriculum_05_PositiveNegativeZero", TestPositiveNegativeZero);
            RunTest("Curriculum_06_RectanglePerimeter_And_CaseInsensitive", TestRectanglePerimeterCaseInsensitive);
            RunTest("Curriculum_07_Max2Numbers", TestMax2Numbers);
            RunTest("Curriculum_08_EvenOrOdd", TestEvenOrOdd);
            RunTest("Curriculum_09_AbsoluteValue", TestAbsoluteValue);
            RunTest("Curriculum_10_MultiplicationTable_CleanCounter", TestMultiplicationTable);
            RunTest("Curriculum_11_SquareRoot_And_IntPower", TestSquareRootAndIntPower);
            RunTest("Curriculum_12_EvenNumbersUnder50_Step2", TestEvenNumbersUnder50);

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

        private static List<string> RunTextualAlgo(string source, params string[] inputs)
        {
            var res = AlgorithmParser.Parse(source);
            Assert(res.Success, "Parse failed: " + string.Join("; ", res.Diagnostics));
            var diags = TypeChecker.Validate(res.Document);
            var errors = diags.Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
            Assert(errors.Count == 0, "Type errors: " + string.Join("; ", errors));

            var interp = new StepInterpreter(res.Document);
            int idx = 0;
            while (true)
            {
                var st = interp.RunUntilPauseOrInput();
                if (st == ExecutionState.WaitingForInput)
                {
                    Assert(idx < inputs.Length, $"Not enough test inputs for {interp.PendingInputVariable}");
                    Assert(interp.ProvideInput(inputs[idx++], out var err), $"Input rejected: {err}");
                }
                else
                {
                    Assert(st == ExecutionState.Completed, $"Expected Completed, got {st} ({interp.LastError})");
                    return interp.OutputLines;
                }
            }
        }

        private static void TestLinearEquation()
        {
            string src = @"Algorithm eq1
    var a, b, x: real;
start
    Read(a);
    Read(b);
    If (a = 0) then
        If (b = 0) then
            Write(""Infini"");
        else
            Write(""Impossible"");
        EndIf
    else
        x = -b / a;
        Write(x);
    EndIf
end";
            Assert(RunTextualAlgo(src, "2", "-6")[0] == "3", "2x - 6 = 0 should give 3");
            Assert(RunTextualAlgo(src, "0", "0")[0] == "Infini", "0x + 0 = 0 should give Infini");
            Assert(RunTextualAlgo(src, "0", "5")[0] == "Impossible", "0x + 5 = 0 should give Impossible");
        }

        private static void TestMax3AndShortCircuit()
        {
            string src = @"Algorithm max3
    var a, b, c, m: real;
start
    Read(a);
    Read(b);
    Read(c);
    If (a >= b AND a >= c) then
        m = a;
    else
        If (b >= c) then
            m = b;
        else
            m = c;
        EndIf
    EndIf
    If (a <> 0 AND b / a > 0) then
        Write(m);
    else
        Write(m);
    EndIf
end";
            Assert(RunTextualAlgo(src, "0", "15", "9")[0] == "15", "Max of 0, 15, 9 should be 15 without div-by-zero");
        }

        private static void TestInfoAverage()
        {
            string src = @"Algorithme moyenne_info
    var eval, td, exam, résultat: réel;
Début
    Lire(eval);
    Lire(td);
    Lire(exam);
    résultat ← (eval + td + 2 * exam) / 4;
    Écrire(résultat);
Fin";
            // Test French comma decimal input "14,5"
            Assert(RunTextualAlgo(src, "14,5", "15,5", "15")[0] == "15", "Average should be 15");
        }

        private static void TestClassAveragePassFailResit()
        {
            string src = @"Algorithm class_avg
    var i, n: integer;
    var note, s, moy: real;
start
    Read(n);
    s = 0;
    For i from 1 to n do
        Read(note);
        s = s + note;
    EndFor
    moy = s / n;
    If (moy >= 10) then
        Write(""ناجح"");
    else
        If (moy >= 9 AND moy < 10) then
            Write(""استدراك"");
        else
            Write(""راسب"");
        EndIf
    EndIf
end";
            Assert(RunTextualAlgo(src, "2", "12", "14")[0] == "ناجح", "13 should pass");
            Assert(RunTextualAlgo(src, "2", "9", "10")[0] == "استدراك", "9.5 should resit");
            Assert(RunTextualAlgo(src, "2", "7", "8")[0] == "راسب", "7.5 should fail");
        }

        private static void TestPositiveNegativeZero()
        {
            string src = @"Algorithm sign
    var x: real;
start
    Read(x);
    If (x > 0) then
        Write(""موجب"");
    else
        If (x < 0) then
            Write(""سالب"");
        else
            Write(""معدوم"");
        EndIf
    EndIf
end";
            Assert(RunTextualAlgo(src, "5")[0] == "موجب", "5 is positive");
            Assert(RunTextualAlgo(src, "-3")[0] == "سالب", "-3 is negative");
            Assert(RunTextualAlgo(src, "0")[0] == "معدوم", "0 is zero");
        }

        private static void TestRectanglePerimeterCaseInsensitive()
        {
            string src = @"Algorithm rect_perim
    var Longueur, largeur, P: real;
start
    Read(longueur);
    Read(Largeur);
    p = (LONGUEUR + largeur) * 2;
    Write(P);
end";
            Assert(RunTextualAlgo(src, "10", "4")[0] == "28", "Perimeter of 10 and 4 should be 28 (case-insensitive vars)");
        }

        private static void TestMax2Numbers()
        {
            string src = @"Algorithm max2
    var a, b: real;
start
    Read(a);
    Read(b);
    If (a > b) then
        Write(a);
    else
        Write(b);
    EndIf
end";
            Assert(RunTextualAlgo(src, "8", "12")[0] == "12", "Max of 8, 12 should be 12");
        }

        private static void TestEvenOrOdd()
        {
            string src = @"Algorithm parity
    var n: integer;
start
    Read(n);
    If (n mod 2 = 0) then
        Write(""زوجي"");
    else
        Write(""فردي"");
    EndIf
end";
            Assert(RunTextualAlgo(src, "8")[0] == "زوجي", "8 is even");
            Assert(RunTextualAlgo(src, "-3")[0] == "فردي", "-3 is odd");
        }

        private static void TestAbsoluteValue()
        {
            string src = @"Algorithm abs_val
    var x, a: real;
start
    Read(x);
    If (x >= 0) then
        a = x;
    else
        a = -1 * x;
    EndIf
    Write(a);
end";
            Assert(RunTextualAlgo(src, "-45")[0] == "45", "abs(-45) = 45");
            Assert(RunTextualAlgo(src, "12")[0] == "12", "abs(12) = 12");
        }

        private static void TestMultiplicationTable()
        {
            string src = @"Algorithm mult_table
    var n, i: integer;
start
    Read(n);
    For i from 1 to 10 do
        Write(n, "" x "", i, "" = "", n * i);
    EndFor
end";
            var outLines = RunTextualAlgo(src, "5");
            Assert(outLines.Count == 10, "Should print 10 lines");
            Assert(outLines[0] == "5 x 1 = 5" && outLines[9] == "5 x 10 = 50", "Multiplication table output mismatch");
        }

        private static void TestSquareRootAndIntPower()
        {
            string src = @"Algorithm sqrt_and_pow
    var x, r: real;
    var n, p: integer;
start
    Read(x);
    If (x >= 0) then
        r = sqrt(x);
        Write(r);
    else
        Write(""Error"");
    EndIf
    n = 3;
    p = n ^ 2;
    Write(p);
end";
            var outPos = RunTextualAlgo(src, "16");
            Assert(outPos[0] == "4" && outPos[1] == "9", "sqrt(16)=4 and 3^2=9");
            var outNeg = RunTextualAlgo(src, "-9");
            Assert(outNeg[0] == "Error", "Negative sqrt should take else branch");
        }

        private static void TestEvenNumbersUnder50()
        {
            string src = @"Algorithm even_under_50
    var i: integer;
start
    For i from 0 to 48 step 2 do
        Write(i);
    EndFor
end";
            var outLines = RunTextualAlgo(src);
            Assert(outLines.Count == 25 && outLines[0] == "0" && outLines[24] == "48", "Even numbers 0..48 should have 25 items");
        }
    }
}
