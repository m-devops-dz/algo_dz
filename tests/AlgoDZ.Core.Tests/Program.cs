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
            RunTest("FlowchartPathTracking_IfElseAndLoops", TestFlowchartPathTracking);
            RunTest("IdentifierValidation_CurriculumRules", TestIdentifierValidation);
            RunTest("WriteStatement_AddNewLine_RuntimeAndSerialization", TestWriteAddNewLine);
            RunTest("TraceTable_LineNumbersAndSnapshots", TestTraceTableSnapshots);
            RunTest("SpacedComparisonOperator_Error", TestSpacedComparisonOperator);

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

        private static void TestFlowchartPathTracking()
        {
            var fc = AlgorithmDocument.CreateSampleFlowchart();
            var ifStmt = (IfStatement)fc.Statements[1];

            // Test True branch (x = 5 >= 0)
            var interpTrue = new StepInterpreter(fc);
            var p0 = interpTrue.GetExecutionPathSnapshot();
            Assert(p0.VisitedEdges.Contains(FlowPathKeys.Connector(FlowPathKeys.RootListKey, 0)), "Initial connector should be tracked");

            Assert(interpTrue.Step() == ExecutionState.WaitingForInput, "Expected WaitingForInput");
            Assert(interpTrue.ProvideInput("5", out _), "ProvideInput 5 failed");
            Assert(interpTrue.ActiveStatementId == ifStmt.Id, "Should pause at If diamond");

            // Step into If True branch
            Assert(interpTrue.Step() == ExecutionState.Paused, "Expected Paused inside ThenBranch");
            var pIf = interpTrue.GetExecutionPathSnapshot();
            Assert(pIf.LastStepEdges.Contains(FlowPathKeys.IfTrueEnter(ifStmt.Id)), "IfTrueEnter should be in LastStepEdges");
            Assert(!pIf.VisitedEdges.Contains(FlowPathKeys.IfFalseEnter(ifStmt.Id)), "IfFalseEnter must NOT be visited");

            // Complete execution
            Assert(interpTrue.RunUntilPauseOrInput() == ExecutionState.Completed, "Expected Completed");
            var pEnd = interpTrue.GetExecutionPathSnapshot();
            Assert(pEnd.IsCompleted, "Expected IsCompleted");
            Assert(pEnd.VisitedEdges.Contains(FlowPathKeys.IfTrueExit(ifStmt.Id)), "IfTrueExit should be visited");
            Assert(!pEnd.VisitedEdges.Contains(FlowPathKeys.IfFalseExit(ifStmt.Id)), "IfFalseExit must NOT be visited");
            Assert(pEnd.VisitedEdges.Contains(FlowPathKeys.Connector(FlowPathKeys.RootListKey, 2)), "Final connector to END should be visited");

            // Test False branch (x = -3 < 0)
            var interpFalse = new StepInterpreter(fc);
            interpFalse.Step();
            interpFalse.ProvideInput("-3", out _);
            interpFalse.Step();
            var pFalse = interpFalse.GetExecutionPathSnapshot();
            Assert(pFalse.LastStepEdges.Contains(FlowPathKeys.IfFalseEnter(ifStmt.Id)), "IfFalseEnter should be in LastStepEdges");
            Assert(!pFalse.VisitedEdges.Contains(FlowPathKeys.IfTrueEnter(ifStmt.Id)), "IfTrueEnter must NOT be visited");

            // Test While loop enter, loop-back, and exit
            var loopDoc = new AlgorithmDocument { Name = "loop_path", Mode = ProjectMode.Flowchart };
            var assignInit = new AssignStatement { VariableName = "i", Expression = "0" };
            var whileStmt = new WhileStatement
            {
                Condition = "i < 1",
                Body = new List<StatementNode> { new AssignStatement { VariableName = "i", Expression = "i + 1" } }
            };
            loopDoc.Statements.Add(assignInit);
            loopDoc.Statements.Add(whileStmt);

            var loopInterp = new StepInterpreter(loopDoc);
            loopInterp.Step(); // i = 0
            loopInterp.Step(); // While true -> enter body
            var pLoopEnter = loopInterp.GetExecutionPathSnapshot();
            Assert(pLoopEnter.LastStepEdges.Contains(FlowPathKeys.LoopEnter(whileStmt.Id)), "LoopEnter should be in LastStepEdges");
            loopInterp.Step(); // i = i + 1 -> loop back
            var pLoopBack = loopInterp.GetExecutionPathSnapshot();
            Assert(pLoopBack.LastStepEdges.Contains(FlowPathKeys.LoopBack(whileStmt.Id)), "LoopBack should be in LastStepEdges");
            Assert(loopInterp.ActiveStatementId == whileStmt.Id, "Should be back at While header");
            Assert(loopInterp.Step() == ExecutionState.Completed, "While false should exit and complete");
            var pLoopExit = loopInterp.GetExecutionPathSnapshot();
            Assert(pLoopExit.LastStepEdges.Contains(FlowPathKeys.LoopExit(whileStmt.Id)), "LoopExit should be in LastStepEdges");
        }

        private static void TestIdentifierValidation()
        {
            // Valid identifiers
            foreach (var valid in new[] { "a", "X", "x1", "note_1", "Moyenne_Info", "résultat", "a1_b2" })
            {
                var r = IdentifierValidator.Validate(valid);
                Assert(r.IsValid, $"Expected '{valid}' to be valid, got {r.Error}");
            }

            // Empty
            Assert(IdentifierValidator.Validate("").Error == IdentifierValidationError.Empty, "Empty should fail");
            Assert(IdentifierValidator.Validate("   ").Error == IdentifierValidationError.Empty, "Whitespace should fail");

            // Must start with letter (digits or underscore rejected)
            foreach (var badStart in new[] { "10", "1a", "0_test", "_x", "_" })
            {
                var r = IdentifierValidator.Validate(badStart);
                Assert(r.Error == IdentifierValidationError.MustStartWithLetter, $"Expected '{badStart}' to fail MustStartWithLetter, got {r.Error}");
            }

            // Contains space
            foreach (var withSpace in new[] { "my var", "note 1", "a b" })
            {
                var r = IdentifierValidator.Validate(withSpace);
                Assert(r.Error == IdentifierValidationError.ContainsSpace, $"Expected '{withSpace}' to fail ContainsSpace, got {r.Error}");
            }

            // Invalid characters
            foreach (var badChars in new[] { "a-b", "x$", "note@1", "a.b", "x+1", "a!" })
            {
                var r = IdentifierValidator.Validate(badChars);
                Assert(r.Error == IdentifierValidationError.InvalidCharacter, $"Expected '{badChars}' to fail InvalidCharacter, got {r.Error}");
            }

            // Reserved keywords
            foreach (var kw in new[] { "var", "IF", "Si", "for", "Pour", "while", "TantQue", "integer", "entier", "true", "vrai", "and", "ET", "div", "mod", "start", "Début", "end", "Fin", "read", "Lire" })
            {
                var r = IdentifierValidator.Validate(kw);
                Assert(r.Error == IdentifierValidationError.ReservedKeyword, $"Expected '{kw}' to fail ReservedKeyword, got {r.Error}");
            }

            // Parser rejects invalid variable/const/algorithm names
            var parseNumVar = AlgorithmParser.Parse("Algorithm test1\n    var 10: integer;\nstart\nend");
            Assert(!parseNumVar.Success && parseNumVar.Diagnostics.Any(d => d.Code == "PARSE_INVALID_NAME"), "Parser should reject var 10");

            var parseSpaceVar = AlgorithmParser.Parse("Algorithm test1\n    var my var: integer;\nstart\nend");
            Assert(!parseSpaceVar.Success && parseSpaceVar.Diagnostics.Any(d => d.Code == "PARSE_INVALID_NAME"), "Parser should reject var with space");

            var parseKwVar = AlgorithmParser.Parse("Algorithm test1\n    var if: integer;\nstart\nend");
            Assert(!parseKwVar.Success && parseKwVar.Diagnostics.Any(d => d.Code == "PARSE_INVALID_NAME"), "Parser should reject keyword var");

            var parseBadAlgo = AlgorithmParser.Parse("Algorithm 10\nstart\nend");
            Assert(!parseBadAlgo.Success && parseBadAlgo.Diagnostics.Any(d => d.Code == "PARSE_INVALID_NAME"), "Parser should reject Algorithm 10");

            // TypeChecker rejects invalid names in both Textual and Flowchart modes
            var badDoc = new AlgorithmDocument { Name = "10", Mode = ProjectMode.Textual };
            badDoc.Variables.Add(new VariableDeclaration { Name = "10", Type = DataType.Integer });
            badDoc.Constants.Add(new ConstantDeclaration { Name = "for", Type = DataType.Integer, RawValue = "1" });
            var diags = TypeChecker.Validate(badDoc);
            Assert(diags.Count(d => d.Code == "TC_INVALID_NAME") >= 3, "TypeChecker should reject invalid algo, var, and const names");

            var badFlow = new AlgorithmDocument { Name = "ok_flow", Mode = ProjectMode.Flowchart };
            badFlow.Statements.Add(new ReadStatement { VariableName = "10" });
            badFlow.Statements.Add(new AssignStatement { VariableName = "my var", Expression = "5" });
            var flowDiags = TypeChecker.Validate(badFlow);
            Assert(flowDiags.Count(d => d.Code == "TC_INVALID_NAME") == 2, "TypeChecker should reject invalid variable names in Flowchart mode");
        }

        private static void TestWriteAddNewLine()
        {
            var doc = new AlgorithmDocument { Name = "write_nl", Mode = ProjectMode.Textual };
            doc.Variables.Add(new VariableDeclaration { Name = "x", Type = DataType.Integer });
            doc.Statements.Add(new AssignStatement { VariableName = "x", Expression = "42" });
            doc.Statements.Add(new WriteStatement { Expressions = new List<string> { "\"x = \"" }, AddNewLine = false });
            doc.Statements.Add(new WriteStatement { Expressions = new List<string> { "x" }, AddNewLine = true });
            doc.Statements.Add(new WriteStatement { Expressions = new List<string> { "\"done\"" }, AddNewLine = true });

            var interp = new StepInterpreter(doc);
            var events = new List<(string Text, bool NewLine)>();
            interp.OutputWritten += (t, nl) => events.Add((t, nl));
            Assert(interp.RunUntilPauseOrInput() == ExecutionState.Completed, "Expected Completed");
            Assert(interp.OutputLines.Count == 2, $"Expected 2 output lines, got {interp.OutputLines.Count}");
            Assert(interp.OutputLines[0] == "x = 42", $"Expected 'x = 42', got '{interp.OutputLines[0]}'");
            Assert(interp.OutputLines[1] == "done", $"Expected 'done', got '{interp.OutputLines[1]}'");
            Assert(events.Count == 3 && !events[0].NewLine && events[1].NewLine && events[2].NewLine, "OutputWritten AddNewLine flags mismatch");

            // Serialization round-trip preserves AddNewLine = false
            string json = ProjectSerializer.Serialize(doc);
            var restored = ProjectSerializer.Deserialize(json);
            var w1 = (WriteStatement)restored.Statements[1];
            var w2 = (WriteStatement)restored.Statements[2];
            Assert(!w1.AddNewLine, "Restored first Write should have AddNewLine = false");
            Assert(w2.AddNewLine, "Restored second Write should have AddNewLine = true");
        }

        private static void TestTraceTableSnapshots()
        {
            string src = @"Algorithm gcd_sub
    var a, b: integer;
start
    Read(a);
    Read(b);
    While (a <> b) do
        If (a > b) then
            a = a - b;
        else
            b = b - a;
        EndIf
    EndWhile
    Write(a);
end";
            var res = AlgorithmParser.Parse(src);
            Assert(res.Success, "Parse failed");
            var interp = new StepInterpreter(res.Document);
            Assert(interp.RunUntilPauseOrInput() == ExecutionState.WaitingForInput, "Wait for a");
            Assert(interp.ProvideInput("15", out _), "Provide a=15");
            Assert(interp.RunUntilPauseOrInput() == ExecutionState.WaitingForInput, "Wait for b");
            Assert(interp.ProvideInput("10", out _), "Provide b=10");
            Assert(interp.RunUntilPauseOrInput() == ExecutionState.Completed, "Expected Completed");
            Assert(interp.OutputLines[0] == "5", "GCD(15, 10) should be 5");

            var vars = interp.GetTrackedVariableNames();
            Assert(vars.Count == 2 && vars[0] == "a" && vars[1] == "b", "Tracked variables should be [a, b]");
            Assert(interp.Trace.All(t => t.LineNumber.HasValue), "Every textual trace row should have a LineNumber");
            // After first Read(a): a=15, b not initialized yet
            Assert(interp.Trace[0].VariableSnapshot["a"] == "15" && !interp.Trace[0].VariableSnapshot.ContainsKey("b"), "After Read(a), only a should be set");
            // After second Read(b): a=15, b=10
            Assert(interp.Trace[1].VariableSnapshot["a"] == "15" && interp.Trace[1].VariableSnapshot["b"] == "10", "After Read(b), both a and b should be set");
            // Final row (Write(a)): a=5, b=5
            var last = interp.Trace.Last();
            Assert(last.VariableSnapshot["a"] == "5" && last.VariableSnapshot["b"] == "5", "Final snapshot should have a=5, b=5");
        }

        private static void TestSpacedComparisonOperator()
        {
            var doc = new AlgorithmDocument { Name = "spaced_op", Mode = ProjectMode.Textual };
            doc.Variables.Add(new VariableDeclaration { Name = "a", Type = DataType.Integer });
            doc.Variables.Add(new VariableDeclaration { Name = "b", Type = DataType.Integer });
            var w = new WhileStatement { Condition = "a < > b" };
            doc.Statements.Add(w);

            var diags = TypeChecker.Validate(doc);
            Assert(diags.Any(d => d.Code == "ERR_SPACED_OPERATOR" && d.StatementId == w.Id), "Expected ERR_SPACED_OPERATOR with statement ID for 'a < > b'");
        }
    }
}
