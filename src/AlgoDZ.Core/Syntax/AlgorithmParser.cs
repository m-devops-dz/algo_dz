using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using AlgoDZ.Core.Ast;
using AlgoDZ.Core.Diagnostics;
using AlgoDZ.Core.Expressions;

namespace AlgoDZ.Core.Syntax
{
    public sealed class ParseResult
    {
        public AlgorithmDocument Document { get; set; }
        public List<DiagnosticMessage> Diagnostics { get; set; } = new List<DiagnosticMessage>();
        public bool Success => !Diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error);
    }

    public static class AlgorithmParser
    {
        private static readonly Regex HeaderRegex = new Regex(@"^(?:algorithm|algorithme)\s+(.+?)\s*;?$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex ConstRegex = new Regex(@"^const\s+([^\s:=←]+)\s*(?::\s*([\p{L}]+)\s*)?(?:=|:=|←)\s*(.+?)\s*;?$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex VarRegex = new Regex(@"^(?:var|variables?)\s+(.+?)\s*:\s*([\p{L}\s]+?)\s*;?$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex BareVarDeclRegex = new Regex(@"^([\p{L}_][\p{L}\p{Nd}_]*(?:\s*,\s*[\p{L}_][\p{L}\p{Nd}_]*)*)\s*:\s*([\p{L}\s]+?)\s*;?$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex ReadRegex = new Regex(@"^(?:read|lire)\s*\(\s*([\p{L}_][\p{L}\p{Nd}_]*)\s*\)\s*;?$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex WriteRegex = new Regex(@"^(?:write|ecrire|écrire|afficher)\s*\((.*)\)\s*;?$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex IfRegex = new Regex(@"^(?:if|si)\s+(.+?)\s+(?:then|alors)\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex WhileRegex = new Regex(@"^(?:while|tantque|tant\s+que)\s+(.+?)\s+(?:do|faire)\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex ForRegex = new Regex(@"^(?:for|pour)\s+([\p{L}_][\p{L}\p{Nd}_]*)\s+(?:from|de|:=|=|←)\s+(.+?)\s+(?:to|à|a)\s+(.+?)(?:\s+(?:step|pas)\s+(.+?))?\s+(?:do|faire)\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex AssignRegex = new Regex(@"^([\p{L}_][\p{L}\p{Nd}_]*)\s*(?:←|:=|=)\s*(.+?)\s*;?$", RegexOptions.Compiled);

        public static ParseResult Parse(string source, ProjectMode mode = ProjectMode.Textual)
        {
            var result = new ParseResult
            {
                Document = new AlgorithmDocument { Name = "test1", Mode = mode }
            };

            if (string.IsNullOrWhiteSpace(source))
            {
                result.Diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, "PARSE_EMPTY", "ERR_PARSE_EMPTY", "Algorithm source is empty.", null, 1));
                return result;
            }

            var rawLines = source.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            int idx = 0;
            bool inDeclarations = true;
            bool foundStart = false;
            bool foundEnd = false;

            // Skip leading empty lines / comments
            while (idx < rawLines.Length)
            {
                string line = rawLines[idx].Trim();
                int lineNum = idx + 1;
                if (string.IsNullOrEmpty(line) || line.StartsWith("//"))
                {
                    idx++;
                    continue;
                }

                var headerMatch = HeaderRegex.Match(line);
                if (headerMatch.Success)
                {
                    string algoName = headerMatch.Groups[1].Value.Trim();
                    var algoIdCheck = IdentifierValidator.Validate(algoName);
                    if (!algoIdCheck.IsValid)
                    {
                        result.Diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, "PARSE_INVALID_NAME", algoIdCheck.MessageKey, algoIdCheck.FallbackMessage, null, lineNum, algoIdCheck.Args));
                    }
                    else
                    {
                        result.Document.Name = algoName;
                    }
                    idx++;
                }
                break;
            }

            // Parse declarations until start / Début
            while (idx < rawLines.Length && inDeclarations)
            {
                string line = rawLines[idx].Trim();
                int lineNum = idx + 1;
                if (string.IsNullOrEmpty(line) || line.StartsWith("//"))
                {
                    idx++;
                    continue;
                }

                string lower = line.ToLowerInvariant();
                if (lower == "start" || lower == "début" || lower == "debut" || lower == "begin")
                {
                    foundStart = true;
                    inDeclarations = false;
                    idx++;
                    break;
                }

                if (lower == "var" || lower == "variables" || lower == "const")
                {
                    idx++;
                    continue;
                }

                var constMatch = ConstRegex.Match(line);
                if (constMatch.Success)
                {
                    string cName = constMatch.Groups[1].Value.Trim();
                    var constIdCheck = IdentifierValidator.Validate(cName);
                    if (!constIdCheck.IsValid)
                    {
                        result.Diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, "PARSE_INVALID_NAME", constIdCheck.MessageKey, constIdCheck.FallbackMessage, null, lineNum, constIdCheck.Args));
                        idx++;
                        continue;
                    }
                    string explicitType = constMatch.Groups[2].Value;
                    string rawVal = constMatch.Groups[3].Value.Trim();
                    DataType cType = DataType.Real;
                    if (!string.IsNullOrWhiteSpace(explicitType))
                    {
                        if (!KeywordSet.TryParseDataType(explicitType, out cType))
                        {
                            result.Diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, "PARSE_TYPE", "ERR_UNKNOWN_TYPE", $"Unknown data type '{explicitType}'.", null, lineNum, explicitType));
                            cType = DataType.Real;
                        }
                    }
                    else
                    {
                        try
                        {
                            cType = ExpressionEngine.InferType(rawVal, _ => DataType.Unknown);
                            if (cType == DataType.Unknown) cType = DataType.Real;
                        }
                        catch
                        {
                            cType = DataType.Real;
                        }
                    }

                    result.Document.Constants.Add(new ConstantDeclaration
                    {
                        Name = cName,
                        Type = cType,
                        RawValue = rawVal
                    });
                    idx++;
                    continue;
                }

                var varMatch = VarRegex.Match(line);
                if (!varMatch.Success) varMatch = BareVarDeclRegex.Match(line);
                if (varMatch.Success)
                {
                    string namesPart = varMatch.Groups[1].Value;
                    string typePart = varMatch.Groups[2].Value.Trim();
                    if (!KeywordSet.TryParseDataType(typePart, out DataType vType))
                    {
                        result.Diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, "PARSE_TYPE", "ERR_UNKNOWN_TYPE", $"Unknown data type '{typePart}'.", null, lineNum, typePart));
                    }
                    else
                    {
                        var names = namesPart.Split(',').Select(s => s.Trim()).Where(s => !string.IsNullOrEmpty(s));
                        foreach (var n in names)
                        {
                            var varIdCheck = IdentifierValidator.Validate(n);
                            if (!varIdCheck.IsValid)
                            {
                                result.Diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, "PARSE_INVALID_NAME", varIdCheck.MessageKey, varIdCheck.FallbackMessage, null, lineNum, varIdCheck.Args));
                                continue;
                            }
                            result.Document.Variables.Add(new VariableDeclaration { Name = n, Type = vType });
                        }
                    }
                    idx++;
                    continue;
                }

                result.Diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, "PARSE_DECL", "ERR_PARSE_DECLARATION", $"Unrecognized declaration: '{line}'.", null, lineNum, line));
                idx++;
            }

            if (!foundStart)
            {
                result.Diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, "PARSE_NO_START", "ERR_PARSE_NO_START", "Missing 'start' / 'Début' keyword.", null, Math.Min(idx + 1, rawLines.Length)));
                return result;
            }

            // Parse statements block
            ParseBlock(rawLines, ref idx, result.Document.Statements, result.Diagnostics, stopOnEnd: true, stopOnElse: false, stopOnEndIf: false, stopOnEndFor: false, stopOnEndWhile: false, out string terminator);
            if (terminator == "end")
            {
                foundEnd = true;
            }

            if (!foundEnd)
            {
                result.Diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, "PARSE_NO_END", "ERR_PARSE_NO_END", "Missing 'end' / 'Fin' keyword.", null, rawLines.Length));
            }

            return result;
        }

        private static void ParseBlock(
            string[] rawLines,
            ref int idx,
            List<StatementNode> target,
            List<DiagnosticMessage> diagnostics,
            bool stopOnEnd,
            bool stopOnElse,
            bool stopOnEndIf,
            bool stopOnEndFor,
            bool stopOnEndWhile,
            out string terminator)
        {
            terminator = null;

            while (idx < rawLines.Length)
            {
                string line = rawLines[idx].Trim();
                int lineNum = idx + 1;

                if (string.IsNullOrEmpty(line))
                {
                    idx++;
                    continue;
                }

                if (line.StartsWith("//"))
                {
                    target.Add(new CommentStatement { Text = line.Substring(2).Trim() });
                    idx++;
                    continue;
                }

                string lower = line.ToLowerInvariant().TrimEnd(';').Trim();

                if (stopOnEnd && (lower == "end" || lower == "fin" || lower == "fin_algorithme"))
                {
                    terminator = "end";
                    idx++;
                    return;
                }
                if (stopOnElse && (lower == "else" || lower == "sinon"))
                {
                    terminator = "else";
                    idx++;
                    return;
                }
                if (stopOnEndIf && (lower == "endif" || lower == "end if" || lower == "finsi" || lower == "fin si" || lower == "fin_si"))
                {
                    terminator = "endif";
                    idx++;
                    return;
                }
                if (stopOnEndFor && (lower == "endfor" || lower == "end for" || lower == "finpour" || lower == "fin pour" || lower == "fin_pour"))
                {
                    terminator = "endfor";
                    idx++;
                    return;
                }
                if (stopOnEndWhile && (lower == "endwhile" || lower == "end while" || lower == "fintantque" || lower == "fin tantque" || lower == "fin tant que" || lower == "fin_tant_que"))
                {
                    terminator = "endwhile";
                    idx++;
                    return;
                }

                // Read
                var readMatch = ReadRegex.Match(line);
                if (readMatch.Success)
                {
                    string readVar = readMatch.Groups[1].Value.Trim();
                    var readIdCheck = IdentifierValidator.Validate(readVar);
                    if (!readIdCheck.IsValid)
                    {
                        diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, "PARSE_INVALID_NAME", readIdCheck.MessageKey, readIdCheck.FallbackMessage, null, lineNum, readIdCheck.Args));
                    }
                    else
                    {
                        target.Add(new ReadStatement { VariableName = readVar });
                    }
                    idx++;
                    continue;
                }

                // Write
                var writeMatch = WriteRegex.Match(line);
                if (writeMatch.Success)
                {
                    var items = SplitWriteArguments(writeMatch.Groups[1].Value);
                    target.Add(new WriteStatement { Expressions = items });
                    idx++;
                    continue;
                }

                // If
                var ifMatch = IfRegex.Match(line);
                if (ifMatch.Success)
                {
                    var ifStmt = new IfStatement { Condition = StripOuterParens(ifMatch.Groups[1].Value.Trim()) };
                    idx++;
                    ParseBlock(rawLines, ref idx, ifStmt.ThenBranch, diagnostics, false, true, true, false, false, out string ifTerm);
                    if (ifTerm == "else")
                    {
                        ifStmt.HasElse = true;
                        ParseBlock(rawLines, ref idx, ifStmt.ElseBranch, diagnostics, false, false, true, false, false, out ifTerm);
                    }
                    if (ifTerm != "endif")
                    {
                        diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, "PARSE_MISSING_ENDIF", "ERR_MISSING_ENDIF", "Missing 'EndIf' / 'FinSi'.", ifStmt.Id, lineNum));
                    }
                    target.Add(ifStmt);
                    continue;
                }

                // For
                var forMatch = ForRegex.Match(line);
                if (forMatch.Success)
                {
                    string forVar = forMatch.Groups[1].Value.Trim();
                    var forIdCheck = IdentifierValidator.Validate(forVar);
                    if (!forIdCheck.IsValid)
                    {
                        diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, "PARSE_INVALID_NAME", forIdCheck.MessageKey, forIdCheck.FallbackMessage, null, lineNum, forIdCheck.Args));
                    }
                    var forStmt = new ForStatement
                    {
                        VariableName = forVar,
                        StartExpression = forMatch.Groups[2].Value.Trim(),
                        EndExpression = forMatch.Groups[3].Value.Trim(),
                        StepExpression = forMatch.Groups[4].Success ? forMatch.Groups[4].Value.Trim() : string.Empty
                    };
                    idx++;
                    ParseBlock(rawLines, ref idx, forStmt.Body, diagnostics, false, false, false, true, false, out string forTerm);
                    if (forTerm != "endfor")
                    {
                        diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, "PARSE_MISSING_ENDFOR", "ERR_MISSING_ENDFOR", "Missing 'EndFor' / 'FinPour'.", forStmt.Id, lineNum));
                    }
                    target.Add(forStmt);
                    continue;
                }

                // While
                var whileMatch = WhileRegex.Match(line);
                if (whileMatch.Success)
                {
                    var whileStmt = new WhileStatement { Condition = StripOuterParens(whileMatch.Groups[1].Value.Trim()) };
                    idx++;
                    ParseBlock(rawLines, ref idx, whileStmt.Body, diagnostics, false, false, false, false, true, out string whileTerm);
                    if (whileTerm != "endwhile")
                    {
                        diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, "PARSE_MISSING_ENDWHILE", "ERR_MISSING_ENDWHILE", "Missing 'EndWhile' / 'FinTantQue'.", whileStmt.Id, lineNum));
                    }
                    target.Add(whileStmt);
                    continue;
                }

                // Assignment
                var assignMatch = AssignRegex.Match(line);
                if (assignMatch.Success)
                {
                    string assignVar = assignMatch.Groups[1].Value.Trim();
                    var assignIdCheck = IdentifierValidator.Validate(assignVar);
                    if (!assignIdCheck.IsValid)
                    {
                        diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, "PARSE_INVALID_NAME", assignIdCheck.MessageKey, assignIdCheck.FallbackMessage, null, lineNum, assignIdCheck.Args));
                    }
                    else
                    {
                        target.Add(new AssignStatement
                        {
                            VariableName = assignVar,
                            Expression = assignMatch.Groups[2].Value.Trim()
                        });
                    }
                    idx++;
                    continue;
                }

                diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, "PARSE_STMT", "ERR_PARSE_STATEMENT", $"Unrecognized statement: '{line}'.", null, lineNum, line));
                idx++;
            }
        }

        public static List<string> SplitWriteArguments(string raw)
        {
            var items = new List<string>();
            if (string.IsNullOrWhiteSpace(raw)) return items;

            int depth = 0;
            bool inDoubleQuotes = false;
            bool inSingleQuotes = false;
            int start = 0;

            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                if (c == '"' && !inSingleQuotes && (i == 0 || raw[i - 1] != '\\'))
                    inDoubleQuotes = !inDoubleQuotes;
                else if (c == '\'' && !inDoubleQuotes && (i == 0 || raw[i - 1] != '\\'))
                    inSingleQuotes = !inSingleQuotes;
                else if (!inDoubleQuotes && !inSingleQuotes)
                {
                    if (c == '(') depth++;
                    else if (c == ')') depth = Math.Max(0, depth - 1);
                    else if (c == ',' && depth == 0)
                    {
                        string part = raw.Substring(start, i - start).Trim();
                        if (!string.IsNullOrEmpty(part)) items.Add(part);
                        start = i + 1;
                    }
                }
            }

            string last = raw.Substring(start).Trim();
            if (!string.IsNullOrEmpty(last)) items.Add(last);
            return items;
        }

        private static string StripOuterParens(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            if (text.StartsWith("(") && text.EndsWith(")"))
            {
                int depth = 0;
                bool balancedOuter = true;
                for (int i = 0; i < text.Length - 1; i++)
                {
                    if (text[i] == '(') depth++;
                    else if (text[i] == ')') depth--;
                    if (depth == 0)
                    {
                        balancedOuter = false;
                        break;
                    }
                }
                if (balancedOuter)
                    return text.Substring(1, text.Length - 2).Trim();
            }
            return text;
        }
    }
}
