using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using AlgoDZ.Core.Ast;

namespace AlgoDZ.Core.Syntax
{
    public enum LineRole
    {
        Header,
        Declaration,
        Start,
        End,
        Statement,
        BlockElse,
        BlockEnd,
        Comment
    }

    public sealed class FormattedLine
    {
        public int LineNumber { get; set; }
        public int IndentLevel { get; set; }
        public string Text { get; set; }
        public string StatementId { get; set; }
        public LineRole Role { get; set; }
    }

    public static class AlgorithmFormatter
    {
        public static string FormatDocument(AlgorithmDocument doc, KeywordLanguage lang, AssignmentOperator assignOp)
        {
            var lines = FormatLines(doc, lang, assignOp);
            var sb = new StringBuilder();
            for (int i = 0; i < lines.Count; i++)
            {
                if (i > 0) sb.AppendLine();
                sb.Append(new string(' ', lines[i].IndentLevel * 4));
                sb.Append(lines[i].Text);
            }
            return sb.ToString();
        }

        public static List<FormattedLine> FormatLines(AlgorithmDocument doc, KeywordLanguage lang, AssignmentOperator assignOp)
        {
            var kw = KeywordSet.Get(lang);
            var lines = new List<FormattedLine>();
            int lineNum = 1;

            void AddLine(int indent, string text, LineRole role, string stmtId = null)
            {
                lines.Add(new FormattedLine
                {
                    LineNumber = lineNum++,
                    IndentLevel = indent,
                    Text = text,
                    Role = role,
                    StatementId = stmtId
                });
            }

            string algoName = string.IsNullOrWhiteSpace(doc.Name) ? "test1" : doc.Name.Trim();
            AddLine(0, $"{kw.Algorithm} {algoName}", LineRole.Header);

            foreach (var c in doc.Constants)
            {
                AddLine(1, $"{kw.Const} {c.Name} = {c.RawValue};", LineRole.Declaration);
            }

            // Group consecutive variables of the same type: var a, b: integer;
            var groupedVars = GroupVariablesByType(doc.Variables);
            foreach (var grp in groupedVars)
            {
                string names = string.Join(", ", grp.Names);
                AddLine(1, $"{kw.Var} {names}: {kw.FormatType(grp.Type)};", LineRole.Declaration);
            }

            AddLine(0, kw.Start, LineRole.Start);

            FormatStatementList(doc.Statements, 1, kw, assignOp, AddLine);

            AddLine(0, kw.End, LineRole.End);
            return lines;
        }

        public static string FormatSingleLine(StatementNode stmt, KeywordLanguage lang, AssignmentOperator assignOp)
        {
            var kw = KeywordSet.Get(lang);
            string opStr = KeywordSet.FormatAssignOperator(assignOp);

            switch (stmt)
            {
                case ReadStatement r:
                    return $"{kw.Read}({r.VariableName});";
                case WriteStatement w:
                    return $"{kw.Write}({string.Join(", ", w.Expressions)});";
                case AssignStatement a:
                    return $"{a.VariableName} {opStr} {a.Expression};";
                case IfStatement ifs:
                    return $"{kw.If} ({ifs.Condition}) {kw.Then}";
                case ForStatement fors:
                    string stepPart = !string.IsNullOrWhiteSpace(fors.StepExpression) && fors.StepExpression.Trim() != "1"
                        ? $" {kw.Step} {fors.StepExpression}"
                        : string.Empty;
                    return $"{kw.For} {fors.VariableName} {kw.From} {fors.StartExpression} {kw.To} {fors.EndExpression}{stepPart} {kw.Do}";
                case WhileStatement whiles:
                    return $"{kw.While} ({whiles.Condition}) {kw.Do}";
                case CommentStatement c:
                    return $"// {c.Text}";
                default:
                    return string.Empty;
            }
        }

        public static string FormatFlowchartLabel(StatementNode stmt, KeywordLanguage lang, AssignmentOperator assignOp)
        {
            var kw = KeywordSet.Get(lang);
            string opStr = KeywordSet.FormatAssignOperator(assignOp);
            switch (stmt)
            {
                case ReadStatement r:
                    return $"{kw.Read.ToUpperInvariant()} {r.VariableName}";
                case WriteStatement w:
                    return $"{kw.Write.ToUpperInvariant()} {string.Join(", ", w.Expressions)}";
                case AssignStatement a:
                    return $"{a.VariableName} {opStr} {a.Expression}";
                case IfStatement ifs:
                    return ifs.Condition;
                case ForStatement fors:
                    string stepPart = !string.IsNullOrWhiteSpace(fors.StepExpression) && fors.StepExpression.Trim() != "1"
                        ? $" {kw.Step} {fors.StepExpression}"
                        : string.Empty;
                    return $"{kw.For} {fors.VariableName} = {fors.StartExpression}..{fors.EndExpression}{stepPart}";
                case WhileStatement whiles:
                    return $"{kw.While} {whiles.Condition}";
                case CommentStatement c:
                    return $"// {c.Text}";
                default:
                    return string.Empty;
            }
        }

        private static void FormatStatementList(
            List<StatementNode> list,
            int indent,
            KeywordSet kw,
            AssignmentOperator assignOp,
            Action<int, string, LineRole, string> addLine)
        {
            foreach (var stmt in list)
            {
                switch (stmt)
                {
                    case ReadStatement _:
                    case WriteStatement _:
                    case AssignStatement _:
                        addLine(indent, FormatSingleLine(stmt, kw == KeywordSet.French ? KeywordLanguage.French : KeywordLanguage.English, assignOp), LineRole.Statement, stmt.Id);
                        break;
                    case CommentStatement _:
                        addLine(indent, FormatSingleLine(stmt, kw == KeywordSet.French ? KeywordLanguage.French : KeywordLanguage.English, assignOp), LineRole.Comment, stmt.Id);
                        break;
                    case IfStatement ifs:
                        addLine(indent, $"{kw.If} ({ifs.Condition}) {kw.Then}", LineRole.Statement, ifs.Id);
                        FormatStatementList(ifs.ThenBranch, indent + 1, kw, assignOp, addLine);
                        if (ifs.HasElse || ifs.ElseBranch.Count > 0)
                        {
                            addLine(indent, kw.Else, LineRole.BlockElse, ifs.Id);
                            FormatStatementList(ifs.ElseBranch, indent + 1, kw, assignOp, addLine);
                        }
                        addLine(indent, kw.EndIf, LineRole.BlockEnd, ifs.Id);
                        break;
                    case ForStatement fors:
                        string stepPart = !string.IsNullOrWhiteSpace(fors.StepExpression) && fors.StepExpression.Trim() != "1"
                            ? $" {kw.Step} {fors.StepExpression}"
                            : string.Empty;
                        addLine(indent, $"{kw.For} {fors.VariableName} {kw.From} {fors.StartExpression} {kw.To} {fors.EndExpression}{stepPart} {kw.Do}", LineRole.Statement, fors.Id);
                        FormatStatementList(fors.Body, indent + 1, kw, assignOp, addLine);
                        addLine(indent, kw.EndFor, LineRole.BlockEnd, fors.Id);
                        break;
                    case WhileStatement whiles:
                        addLine(indent, $"{kw.While} ({whiles.Condition}) {kw.Do}", LineRole.Statement, whiles.Id);
                        FormatStatementList(whiles.Body, indent + 1, kw, assignOp, addLine);
                        addLine(indent, kw.EndWhile, LineRole.BlockEnd, whiles.Id);
                        break;
                }
            }
        }

        private sealed class VarGroup
        {
            public DataType Type { get; set; }
            public List<string> Names { get; set; } = new List<string>();
        }

        private static List<VarGroup> GroupVariablesByType(List<VariableDeclaration> variables)
        {
            var result = new List<VarGroup>();
            foreach (var v in variables)
            {
                if (string.IsNullOrWhiteSpace(v.Name)) continue;
                var last = result.LastOrDefault();
                if (last != null && last.Type == v.Type)
                {
                    last.Names.Add(v.Name.Trim());
                }
                else
                {
                    result.Add(new VarGroup { Type = v.Type, Names = new List<string> { v.Name.Trim() } });
                }
            }
            return result;
        }
    }
}
