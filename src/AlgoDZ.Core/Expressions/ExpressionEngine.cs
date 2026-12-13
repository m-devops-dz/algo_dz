using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using AlgoDZ.Core.Ast;

namespace AlgoDZ.Core.Expressions
{
    public sealed class AlgoValue
    {
        public DataType Type { get; }
        public object RawValue { get; }

        public AlgoValue(DataType type, object rawValue)
        {
            Type = type;
            RawValue = rawValue;
        }

        public static AlgoValue FromInteger(long v) => new AlgoValue(DataType.Integer, v);
        public static AlgoValue FromReal(double v) => new AlgoValue(DataType.Real, v);
        public static AlgoValue FromString(string v) => new AlgoValue(DataType.String, v ?? string.Empty);
        public static AlgoValue FromChar(char v) => new AlgoValue(DataType.Char, v);
        public static AlgoValue FromBoolean(bool v) => new AlgoValue(DataType.Boolean, v);

        public static AlgoValue DefaultFor(DataType type)
        {
            switch (type)
            {
                case DataType.Integer: return FromInteger(0);
                case DataType.Real: return FromReal(0.0);
                case DataType.String: return FromString(string.Empty);
                case DataType.Char: return FromChar('\0');
                case DataType.Boolean: return FromBoolean(false);
                default: return FromReal(0.0);
            }
        }

        public bool IsNumeric => Type == DataType.Integer || Type == DataType.Real;

        public double AsDouble()
        {
            if (Type == DataType.Integer) return Convert.ToDouble(RawValue);
            if (Type == DataType.Real) return (double)RawValue;
            throw new ExpressionException("ERR_NOT_NUMERIC", $"Expected numeric value, got {Type}.");
        }

        public long AsLong()
        {
            if (Type == DataType.Integer) return (long)RawValue;
            if (Type == DataType.Real)
            {
                double d = (double)RawValue;
                if (Math.Abs(d - Math.Round(d)) < 1e-9) return (long)Math.Round(d);
            }
            throw new ExpressionException("ERR_NOT_INTEGER", $"Expected integer value, got {Type}.");
        }

        public bool AsBool()
        {
            if (Type == DataType.Boolean) return (bool)RawValue;
            throw new ExpressionException("ERR_NOT_BOOLEAN", $"Expected boolean value, got {Type}.");
        }

        public string ToDisplayString(KeywordLanguage lang = KeywordLanguage.English)
        {
            if (RawValue == null) return string.Empty;
            switch (Type)
            {
                case DataType.Integer:
                    return ((long)RawValue).ToString(CultureInfo.InvariantCulture);
                case DataType.Real:
                    return ((double)RawValue).ToString("G15", CultureInfo.InvariantCulture);
                case DataType.String:
                    return (string)RawValue;
                case DataType.Char:
                    char c = (char)RawValue;
                    return c == '\0' ? string.Empty : c.ToString();
                case DataType.Boolean:
                    bool b = (bool)RawValue;
                    if (lang == KeywordLanguage.French) return b ? "vrai" : "faux";
                    return b ? "true" : "false";
                default:
                    return RawValue.ToString();
            }
        }

        public static bool TryParseInput(string raw, DataType targetType, out AlgoValue value)
        {
            value = null;
            if (raw == null) raw = string.Empty;
            string trimmed = raw.Trim();

            switch (targetType)
            {
                case DataType.Integer:
                    if (long.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out long lv))
                    {
                        value = FromInteger(lv);
                        return true;
                    }
                    return false;

                case DataType.Real:
                    string normalizedReal = trimmed.Replace(',', '.');
                    if (double.TryParse(normalizedReal, NumberStyles.Float, CultureInfo.InvariantCulture, out double dv))
                    {
                        value = FromReal(dv);
                        return true;
                    }
                    return false;

                case DataType.String:
                    value = FromString(raw);
                    return true;

                case DataType.Char:
                    if (raw.Length == 1)
                    {
                        value = FromChar(raw[0]);
                        return true;
                    }
                    if (trimmed.Length == 1)
                    {
                        value = FromChar(trimmed[0]);
                        return true;
                    }
                    return false;

                case DataType.Boolean:
                    string lower = trimmed.ToLowerInvariant();
                    if (lower == "true" || lower == "vrai" || lower == "1")
                    {
                        value = FromBoolean(true);
                        return true;
                    }
                    if (lower == "false" || lower == "faux" || lower == "0")
                    {
                        value = FromBoolean(false);
                        return true;
                    }
                    return false;

                default:
                    // Dynamic inference (used in Flowchart mode where variables aren't strictly typed)
                    if (long.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out long dynL))
                    {
                        value = FromInteger(dynL);
                        return true;
                    }
                    string normDyn = trimmed.Replace(',', '.');
                    if (double.TryParse(normDyn, NumberStyles.Float, CultureInfo.InvariantCulture, out double dynD))
                    {
                        value = FromReal(dynD);
                        return true;
                    }
                    string dynLower = trimmed.ToLowerInvariant();
                    if (dynLower == "true" || dynLower == "vrai")
                    {
                        value = FromBoolean(true);
                        return true;
                    }
                    if (dynLower == "false" || dynLower == "faux")
                    {
                        value = FromBoolean(false);
                        return true;
                    }
                    value = FromString(raw);
                    return true;
            }
        }

        public static bool CanAssign(DataType targetType, DataType sourceType)
        {
            if (targetType == DataType.Unknown || sourceType == DataType.Unknown) return true;
            if (targetType == sourceType) return true;
            if (targetType == DataType.Real && sourceType == DataType.Integer) return true;
            if (targetType == DataType.String && sourceType == DataType.Char) return true;
            return false;
        }

        public static AlgoValue ConvertForAssignment(DataType targetType, AlgoValue val)
        {
            if (targetType == DataType.Unknown || val.Type == targetType) return val;
            if (targetType == DataType.Real && val.Type == DataType.Integer)
                return FromReal(val.AsDouble());
            if (targetType == DataType.String && val.Type == DataType.Char)
                return FromString(val.ToDisplayString());
            throw new ExpressionException("ERR_TYPE_MISMATCH", $"Cannot assign value of type '{val.Type}' to variable of type '{targetType}'.", val.Type, targetType);
        }
    }

    public sealed class ExpressionException : Exception
    {
        public string ErrorCode { get; }
        public object[] Args { get; }

        public ExpressionException(string errorCode, string message, params object[] args)
            : base(message)
        {
            ErrorCode = errorCode;
            Args = args ?? Array.Empty<object>();
        }
    }

    internal enum ExprTokenKind
    {
        NumberInt,
        NumberReal,
        String,
        Char,
        Identifier,
        Plus,
        Minus,
        Star,
        Slash,
        Caret,
        Div,
        Mod,
        Equal,
        NotEqual,
        Less,
        LessEqual,
        Greater,
        GreaterEqual,
        And,
        Or,
        Not,
        True,
        False,
        LParen,
        RParen,
        Comma,
        Eof
    }

    internal sealed class ExprToken
    {
        public ExprTokenKind Kind { get; set; }
        public string Text { get; set; }
        public int Position { get; set; }
    }

    public static class ExpressionEngine
    {
        public static AlgoValue Evaluate(string expression, Func<string, AlgoValue> variableLookup)
        {
            if (string.IsNullOrWhiteSpace(expression))
                throw new ExpressionException("ERR_EMPTY_EXPR", "Expression is empty.");

            var tokens = Tokenize(expression);
            var parser = new EvaluatorParser(tokens, variableLookup);
            var result = parser.ParseExpression();
            if (parser.Current.Kind != ExprTokenKind.Eof)
                throw new ExpressionException("ERR_UNEXPECTED_TOKEN", $"Unexpected token '{parser.Current.Text}'.", parser.Current.Text);
            return result;
        }

        public static DataType InferType(string expression, Func<string, DataType> variableTypeLookup)
        {
            if (string.IsNullOrWhiteSpace(expression))
                throw new ExpressionException("ERR_EMPTY_EXPR", "Expression is empty.");

            var tokens = Tokenize(expression);
            var parser = new TypeInferenceParser(tokens, variableTypeLookup);
            var result = parser.ParseExpression();
            if (parser.Current.Kind != ExprTokenKind.Eof)
                throw new ExpressionException("ERR_UNEXPECTED_TOKEN", $"Unexpected token '{parser.Current.Text}'.", parser.Current.Text);
            return result;
        }

        public static HashSet<string> ExtractIdentifiers(string expression)
        {
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(expression)) return ids;
            try
            {
                var tokens = Tokenize(expression);
                for (int i = 0; i < tokens.Count; i++)
                {
                    if (tokens[i].Kind == ExprTokenKind.Identifier)
                    {
                        bool isFuncCall = (i + 1 < tokens.Count && tokens[i + 1].Kind == ExprTokenKind.LParen);
                        if (!isFuncCall)
                        {
                            ids.Add(tokens[i].Text);
                        }
                    }
                }
            }
            catch
            {
                // Ignore lexing errors when best-effort extracting identifiers
            }
            return ids;
        }

        internal static List<ExprToken> Tokenize(string text)
        {
            var tokens = new List<ExprToken>();
            int i = 0;
            int n = text.Length;

            while (i < n)
            {
                char c = text[i];
                if (char.IsWhiteSpace(c))
                {
                    i++;
                    continue;
                }

                int start = i;
                if (c == '"')
                {
                    i++;
                    var sb = new StringBuilder();
                    while (i < n && text[i] != '"')
                    {
                        if (text[i] == '\\' && i + 1 < n)
                        {
                            i++;
                            if (text[i] == 'n') sb.Append('\n');
                            else if (text[i] == 't') sb.Append('\t');
                            else sb.Append(text[i]);
                        }
                        else
                        {
                            sb.Append(text[i]);
                        }
                        i++;
                    }
                    if (i >= n) throw new ExpressionException("ERR_UNTERMINATED_STRING", "Unterminated string literal.");
                    i++; // closing "
                    tokens.Add(new ExprToken { Kind = ExprTokenKind.String, Text = sb.ToString(), Position = start });
                    continue;
                }

                if (c == '\'')
                {
                    i++;
                    var sb = new StringBuilder();
                    while (i < n && text[i] != '\'')
                    {
                        sb.Append(text[i]);
                        i++;
                    }
                    if (i >= n) throw new ExpressionException("ERR_UNTERMINATED_CHAR", "Unterminated character literal.");
                    i++; // closing '
                    if (sb.Length == 1)
                        tokens.Add(new ExprToken { Kind = ExprTokenKind.Char, Text = sb.ToString(), Position = start });
                    else
                        tokens.Add(new ExprToken { Kind = ExprTokenKind.String, Text = sb.ToString(), Position = start });
                    continue;
                }

                if (char.IsDigit(c))
                {
                    bool hasDot = false;
                    while (i < n && (char.IsDigit(text[i]) || (!hasDot && text[i] == '.')))
                    {
                        if (text[i] == '.') hasDot = true;
                        i++;
                    }
                    string numText = text.Substring(start, i - start);
                    tokens.Add(new ExprToken { Kind = hasDot ? ExprTokenKind.NumberReal : ExprTokenKind.NumberInt, Text = numText, Position = start });
                    continue;
                }

                if (char.IsLetter(c) || c == '_')
                {
                    while (i < n && (char.IsLetterOrDigit(text[i]) || text[i] == '_')) i++;
                    string word = text.Substring(start, i - start);
                    string lower = word.ToLowerInvariant();
                    ExprTokenKind kind;
                    switch (lower)
                    {
                        case "and":
                        case "et":
                            kind = ExprTokenKind.And;
                            break;
                        case "or":
                        case "ou":
                            kind = ExprTokenKind.Or;
                            break;
                        case "not":
                        case "non":
                            kind = ExprTokenKind.Not;
                            break;
                        case "div":
                            kind = ExprTokenKind.Div;
                            break;
                        case "mod":
                            kind = ExprTokenKind.Mod;
                            break;
                        case "true":
                        case "vrai":
                            kind = ExprTokenKind.True;
                            break;
                        case "false":
                        case "faux":
                            kind = ExprTokenKind.False;
                            break;
                        default:
                            kind = ExprTokenKind.Identifier;
                            break;
                    }
                    tokens.Add(new ExprToken { Kind = kind, Text = word, Position = start });
                    continue;
                }

                // Multi-char operators
                if (i + 1 < n)
                {
                    string two = text.Substring(i, 2);
                    if (two == "<>" || two == "!=")
                    {
                        tokens.Add(new ExprToken { Kind = ExprTokenKind.NotEqual, Text = two, Position = start });
                        i += 2;
                        continue;
                    }
                    if (two == "<=")
                    {
                        tokens.Add(new ExprToken { Kind = ExprTokenKind.LessEqual, Text = two, Position = start });
                        i += 2;
                        continue;
                    }
                    if (two == ">=")
                    {
                        tokens.Add(new ExprToken { Kind = ExprTokenKind.GreaterEqual, Text = two, Position = start });
                        i += 2;
                        continue;
                    }
                    if (two == "==")
                    {
                        tokens.Add(new ExprToken { Kind = ExprTokenKind.Equal, Text = two, Position = start });
                        i += 2;
                        continue;
                    }
                    if (two == "**")
                    {
                        tokens.Add(new ExprToken { Kind = ExprTokenKind.Caret, Text = two, Position = start });
                        i += 2;
                        continue;
                    }
                }

                switch (c)
                {
                    case '+': tokens.Add(new ExprToken { Kind = ExprTokenKind.Plus, Text = "+", Position = start }); break;
                    case '-': tokens.Add(new ExprToken { Kind = ExprTokenKind.Minus, Text = "-", Position = start }); break;
                    case '*': tokens.Add(new ExprToken { Kind = ExprTokenKind.Star, Text = "*", Position = start }); break;
                    case '/': tokens.Add(new ExprToken { Kind = ExprTokenKind.Slash, Text = "/", Position = start }); break;
                    case '^': tokens.Add(new ExprToken { Kind = ExprTokenKind.Caret, Text = "^", Position = start }); break;
                    case '%': tokens.Add(new ExprToken { Kind = ExprTokenKind.Mod, Text = "%", Position = start }); break;
                    case '=': tokens.Add(new ExprToken { Kind = ExprTokenKind.Equal, Text = "=", Position = start }); break;
                    case '<': tokens.Add(new ExprToken { Kind = ExprTokenKind.Less, Text = "<", Position = start }); break;
                    case '>': tokens.Add(new ExprToken { Kind = ExprTokenKind.Greater, Text = ">", Position = start }); break;
                    case '(': tokens.Add(new ExprToken { Kind = ExprTokenKind.LParen, Text = "(", Position = start }); break;
                    case ')': tokens.Add(new ExprToken { Kind = ExprTokenKind.RParen, Text = ")", Position = start }); break;
                    case ',': tokens.Add(new ExprToken { Kind = ExprTokenKind.Comma, Text = ",", Position = start }); break;
                    case '≠': tokens.Add(new ExprToken { Kind = ExprTokenKind.NotEqual, Text = "≠", Position = start }); break;
                    case '≤': tokens.Add(new ExprToken { Kind = ExprTokenKind.LessEqual, Text = "≤", Position = start }); break;
                    case '≥': tokens.Add(new ExprToken { Kind = ExprTokenKind.GreaterEqual, Text = "≥", Position = start }); break;
                    default:
                        throw new ExpressionException("ERR_INVALID_CHAR", $"Unexpected character '{c}' in expression.", c.ToString());
                }
                i++;
            }

            tokens.Add(new ExprToken { Kind = ExprTokenKind.Eof, Text = string.Empty, Position = n });
            return tokens;
        }

        private static void CheckSpacedComparisonOperator(ExprToken first, ExprToken next)
        {
            if (first == null || next == null) return;
            if ((first.Kind == ExprTokenKind.Less && (next.Kind == ExprTokenKind.Greater || next.Kind == ExprTokenKind.Equal)) ||
                (first.Kind == ExprTokenKind.Greater && next.Kind == ExprTokenKind.Equal))
            {
                throw new ExpressionException(
                    "ERR_SPACED_OPERATOR",
                    $"Invalid operator '{first.Text} {next.Text}': do not put a space between symbols (use '{first.Text}{next.Text}').",
                    first.Text, next.Text);
            }
        }

        private sealed class EvaluatorParser
        {
            private readonly List<ExprToken> _tokens;
            private readonly Func<string, AlgoValue> _lookup;
            private int _pos;

            public EvaluatorParser(List<ExprToken> tokens, Func<string, AlgoValue> lookup)
            {
                _tokens = tokens;
                _lookup = lookup;
            }

            public ExprToken Current => _tokens[_pos];
            private ExprToken Advance() => _tokens[_pos++];

            public AlgoValue ParseExpression(bool eval = true) => ParseOr(eval);

            private AlgoValue ParseOr(bool eval)
            {
                var left = ParseAnd(eval);
                while (Current.Kind == ExprTokenKind.Or)
                {
                    Advance();
                    bool leftBool = eval && left.AsBool();
                    // Short-circuit: if left is already true, still parse tokens on right without evaluating
                    var right = ParseAnd(eval && !leftBool);
                    if (eval)
                        left = AlgoValue.FromBoolean(leftBool || right.AsBool());
                }
                return left;
            }

            private AlgoValue ParseAnd(bool eval)
            {
                var left = ParseComparison(eval);
                while (Current.Kind == ExprTokenKind.And)
                {
                    Advance();
                    bool leftBool = eval && left.AsBool();
                    // Short-circuit: if left is already false, still parse tokens on right without evaluating
                    var right = ParseComparison(eval && leftBool);
                    if (eval)
                        left = AlgoValue.FromBoolean(leftBool && right.AsBool());
                }
                return left;
            }

            private AlgoValue ParseComparison(bool eval)
            {
                var left = ParseAdditive(eval);
                while (Current.Kind == ExprTokenKind.Equal ||
                       Current.Kind == ExprTokenKind.NotEqual ||
                       Current.Kind == ExprTokenKind.Less ||
                       Current.Kind == ExprTokenKind.LessEqual ||
                       Current.Kind == ExprTokenKind.Greater ||
                       Current.Kind == ExprTokenKind.GreaterEqual)
                {
                    var opTok = Advance();
                    CheckSpacedComparisonOperator(opTok, Current);
                    var op = opTok.Kind;
                    var right = ParseAdditive(eval);
                    if (eval)
                        left = CompareValues(left, right, op);
                }
                return left;
            }

            private static AlgoValue CompareValues(AlgoValue left, AlgoValue right, ExprTokenKind op)
            {
                if (left.IsNumeric && right.IsNumeric)
                {
                    double a = left.AsDouble();
                    double b = right.AsDouble();
                    switch (op)
                    {
                        case ExprTokenKind.Equal: return AlgoValue.FromBoolean(Math.Abs(a - b) < 1e-12);
                        case ExprTokenKind.NotEqual: return AlgoValue.FromBoolean(Math.Abs(a - b) >= 1e-12);
                        case ExprTokenKind.Less: return AlgoValue.FromBoolean(a < b);
                        case ExprTokenKind.LessEqual: return AlgoValue.FromBoolean(a <= b);
                        case ExprTokenKind.Greater: return AlgoValue.FromBoolean(a > b);
                        case ExprTokenKind.GreaterEqual: return AlgoValue.FromBoolean(a >= b);
                    }
                }
                if (left.Type == DataType.Boolean && right.Type == DataType.Boolean)
                {
                    bool a = left.AsBool();
                    bool b = right.AsBool();
                    if (op == ExprTokenKind.Equal) return AlgoValue.FromBoolean(a == b);
                    if (op == ExprTokenKind.NotEqual) return AlgoValue.FromBoolean(a != b);
                }
                if ((left.Type == DataType.String || left.Type == DataType.Char) &&
                    (right.Type == DataType.String || right.Type == DataType.Char))
                {
                    int cmp = string.Compare(left.ToDisplayString(), right.ToDisplayString(), StringComparison.Ordinal);
                    switch (op)
                    {
                        case ExprTokenKind.Equal: return AlgoValue.FromBoolean(cmp == 0);
                        case ExprTokenKind.NotEqual: return AlgoValue.FromBoolean(cmp != 0);
                        case ExprTokenKind.Less: return AlgoValue.FromBoolean(cmp < 0);
                        case ExprTokenKind.LessEqual: return AlgoValue.FromBoolean(cmp <= 0);
                        case ExprTokenKind.Greater: return AlgoValue.FromBoolean(cmp > 0);
                        case ExprTokenKind.GreaterEqual: return AlgoValue.FromBoolean(cmp >= 0);
                    }
                }

                throw new ExpressionException("ERR_INVALID_COMPARISON", $"Cannot compare '{left.Type}' and '{right.Type}'.", left.Type, right.Type);
            }

            private AlgoValue ParseAdditive(bool eval)
            {
                var left = ParseMultiplicative(eval);
                while (Current.Kind == ExprTokenKind.Plus || Current.Kind == ExprTokenKind.Minus)
                {
                    var op = Advance().Kind;
                    var right = ParseMultiplicative(eval);
                    if (!eval) continue;
                    if (op == ExprTokenKind.Plus)
                    {
                        if (left.Type == DataType.String || right.Type == DataType.String ||
                            (left.Type == DataType.Char && right.Type == DataType.Char))
                        {
                            left = AlgoValue.FromString(left.ToDisplayString() + right.ToDisplayString());
                        }
                        else if (left.Type == DataType.Integer && right.Type == DataType.Integer)
                        {
                            left = AlgoValue.FromInteger(left.AsLong() + right.AsLong());
                        }
                        else
                        {
                            left = AlgoValue.FromReal(left.AsDouble() + right.AsDouble());
                        }
                    }
                    else
                    {
                        if (left.Type == DataType.Integer && right.Type == DataType.Integer)
                            left = AlgoValue.FromInteger(left.AsLong() - right.AsLong());
                        else
                            left = AlgoValue.FromReal(left.AsDouble() - right.AsDouble());
                    }
                }
                return left;
            }

            private AlgoValue ParseMultiplicative(bool eval)
            {
                var left = ParseUnary(eval);
                while (Current.Kind == ExprTokenKind.Star ||
                       Current.Kind == ExprTokenKind.Slash ||
                       Current.Kind == ExprTokenKind.Div ||
                       Current.Kind == ExprTokenKind.Mod)
                {
                    var op = Advance().Kind;
                    var right = ParseUnary(eval);
                    if (!eval) continue;
                    switch (op)
                    {
                        case ExprTokenKind.Star:
                            if (left.Type == DataType.Integer && right.Type == DataType.Integer)
                                left = AlgoValue.FromInteger(left.AsLong() * right.AsLong());
                            else
                                left = AlgoValue.FromReal(left.AsDouble() * right.AsDouble());
                            break;
                        case ExprTokenKind.Slash:
                            double denom = right.AsDouble();
                            if (Math.Abs(denom) < 1e-15)
                                throw new ExpressionException("ERR_DIV_BY_ZERO", "Division by zero.");
                            left = AlgoValue.FromReal(left.AsDouble() / denom);
                            break;
                        case ExprTokenKind.Div:
                            long divDenom = right.AsLong();
                            if (divDenom == 0)
                                throw new ExpressionException("ERR_DIV_BY_ZERO", "Division by zero.");
                            left = AlgoValue.FromInteger(left.AsLong() / divDenom);
                            break;
                        case ExprTokenKind.Mod:
                            long modDenom = right.AsLong();
                            if (modDenom == 0)
                                throw new ExpressionException("ERR_DIV_BY_ZERO", "Division by zero.");
                            left = AlgoValue.FromInteger(left.AsLong() % modDenom);
                            break;
                    }
                }
                return left;
            }

            private AlgoValue ParseUnary(bool eval)
            {
                if (Current.Kind == ExprTokenKind.Minus)
                {
                    Advance();
                    var val = ParseUnary(eval);
                    if (!eval) return val;
                    if (val.Type == DataType.Integer) return AlgoValue.FromInteger(-val.AsLong());
                    return AlgoValue.FromReal(-val.AsDouble());
                }
                if (Current.Kind == ExprTokenKind.Plus)
                {
                    Advance();
                    return ParseUnary(eval);
                }
                if (Current.Kind == ExprTokenKind.Not)
                {
                    Advance();
                    var val = ParseUnary(eval);
                    return eval ? AlgoValue.FromBoolean(!val.AsBool()) : val;
                }
                return ParsePower(eval);
            }

            private AlgoValue ParsePower(bool eval)
            {
                var left = ParsePrimary(eval);
                if (Current.Kind == ExprTokenKind.Caret)
                {
                    Advance();
                    var right = ParseUnary(eval);
                    if (!eval) return left;
                    double res = Math.Pow(left.AsDouble(), right.AsDouble());
                    if (left.Type == DataType.Integer && right.Type == DataType.Integer && right.AsLong() >= 0 && Math.Abs(res - Math.Round(res)) < 1e-9 && Math.Abs(res) < long.MaxValue)
                        return AlgoValue.FromInteger((long)Math.Round(res));
                    return AlgoValue.FromReal(res);
                }
                return left;
            }

            private AlgoValue ParsePrimary(bool eval)
            {
                var tok = Current;
                switch (tok.Kind)
                {
                    case ExprTokenKind.NumberInt:
                        Advance();
                        return AlgoValue.FromInteger(long.Parse(tok.Text, CultureInfo.InvariantCulture));
                    case ExprTokenKind.NumberReal:
                        Advance();
                        return AlgoValue.FromReal(double.Parse(tok.Text, CultureInfo.InvariantCulture));
                    case ExprTokenKind.String:
                        Advance();
                        return AlgoValue.FromString(tok.Text);
                    case ExprTokenKind.Char:
                        Advance();
                        return AlgoValue.FromChar(tok.Text[0]);
                    case ExprTokenKind.True:
                        Advance();
                        return AlgoValue.FromBoolean(true);
                    case ExprTokenKind.False:
                        Advance();
                        return AlgoValue.FromBoolean(false);
                    case ExprTokenKind.LParen:
                        Advance();
                        var inner = ParseExpression(eval);
                        if (Current.Kind != ExprTokenKind.RParen)
                            throw new ExpressionException("ERR_MISSING_RPAREN", "Missing closing parenthesis ')'.");
                        Advance();
                        return inner;
                    case ExprTokenKind.Identifier:
                        Advance();
                        if (Current.Kind == ExprTokenKind.LParen)
                        {
                            return ParseFunctionCall(tok.Text, eval);
                        }
                        if (!eval) return AlgoValue.FromBoolean(false);
                        var val = _lookup(tok.Text);
                        if (val == null)
                            throw new ExpressionException("ERR_UNDECLARED_VAR", $"Variable '{tok.Text}' has no value or is not declared.", tok.Text);
                        return val;
                    default:
                        throw new ExpressionException("ERR_UNEXPECTED_TOKEN", $"Unexpected token '{tok.Text}'.", tok.Text);
                }
            }

            private AlgoValue ParseFunctionCall(string funcName, bool eval)
            {
                Advance(); // '('
                var args = new List<AlgoValue>();
                if (Current.Kind != ExprTokenKind.RParen)
                {
                    args.Add(ParseExpression(eval));
                    while (Current.Kind == ExprTokenKind.Comma)
                    {
                        Advance();
                        args.Add(ParseExpression(eval));
                    }
                }
                if (Current.Kind != ExprTokenKind.RParen)
                    throw new ExpressionException("ERR_MISSING_RPAREN", "Missing closing parenthesis ')'.");
                Advance();

                if (!eval) return AlgoValue.FromReal(0);

                string lower = funcName.ToLowerInvariant();
                switch (lower)
                {
                    case "abs":
                        RequireArgs(funcName, args, 1);
                        if (args[0].Type == DataType.Integer) return AlgoValue.FromInteger(Math.Abs(args[0].AsLong()));
                        return AlgoValue.FromReal(Math.Abs(args[0].AsDouble()));
                    case "sqrt":
                    case "racine":
                        RequireArgs(funcName, args, 1);
                        double d = args[0].AsDouble();
                        if (d < 0) throw new ExpressionException("ERR_SQRT_NEGATIVE", "Cannot compute square root of a negative number.");
                        return AlgoValue.FromReal(Math.Sqrt(d));
                    case "round":
                    case "arrondi":
                        RequireArgs(funcName, args, 1);
                        return AlgoValue.FromInteger((long)Math.Round(args[0].AsDouble(), MidpointRounding.AwayFromZero));
                    case "trunc":
                    case "ent":
                        RequireArgs(funcName, args, 1);
                        return AlgoValue.FromInteger((long)Math.Truncate(args[0].AsDouble()));
                    case "length":
                    case "longueur":
                        RequireArgs(funcName, args, 1);
                        return AlgoValue.FromInteger(args[0].ToDisplayString().Length);
                    default:
                        throw new ExpressionException("ERR_UNKNOWN_FUNC", $"Unknown function '{funcName}'.", funcName);
                }
            }

            private static void RequireArgs(string funcName, List<AlgoValue> args, int expected)
            {
                if (args.Count != expected)
                    throw new ExpressionException("ERR_WRONG_ARG_COUNT", $"Function '{funcName}' expects {expected} argument(s).", funcName, expected);
            }
        }

        private sealed class TypeInferenceParser
        {
            private readonly List<ExprToken> _tokens;
            private readonly Func<string, DataType> _lookup;
            private int _pos;

            public TypeInferenceParser(List<ExprToken> tokens, Func<string, DataType> lookup)
            {
                _tokens = tokens;
                _lookup = lookup;
            }

            public ExprToken Current => _tokens[_pos];
            private ExprToken Advance() => _tokens[_pos++];

            public DataType ParseExpression() => ParseOr();

            private DataType ParseOr()
            {
                var left = ParseAnd();
                while (Current.Kind == ExprTokenKind.Or)
                {
                    Advance();
                    var right = ParseAnd();
                    RequireBool(left);
                    RequireBool(right);
                    left = DataType.Boolean;
                }
                return left;
            }

            private DataType ParseAnd()
            {
                var left = ParseComparison();
                while (Current.Kind == ExprTokenKind.And)
                {
                    Advance();
                    var right = ParseComparison();
                    RequireBool(left);
                    RequireBool(right);
                    left = DataType.Boolean;
                }
                return left;
            }

            private DataType ParseComparison()
            {
                var left = ParseAdditive();
                while (Current.Kind == ExprTokenKind.Equal ||
                       Current.Kind == ExprTokenKind.NotEqual ||
                       Current.Kind == ExprTokenKind.Less ||
                       Current.Kind == ExprTokenKind.LessEqual ||
                       Current.Kind == ExprTokenKind.Greater ||
                       Current.Kind == ExprTokenKind.GreaterEqual)
                {
                    var opTok = Advance();
                    CheckSpacedComparisonOperator(opTok, Current);
                    var right = ParseAdditive();
                    bool compatible = left == DataType.Unknown || right == DataType.Unknown ||
                                      (IsNum(left) && IsNum(right)) ||
                                      (left == right) ||
                                      ((left == DataType.String || left == DataType.Char) && (right == DataType.String || right == DataType.Char));
                    if (!compatible)
                        throw new ExpressionException("ERR_INVALID_COMPARISON", $"Cannot compare '{left}' and '{right}'.", left, right);
                    left = DataType.Boolean;
                }
                return left;
            }

            private DataType ParseAdditive()
            {
                var left = ParseMultiplicative();
                while (Current.Kind == ExprTokenKind.Plus || Current.Kind == ExprTokenKind.Minus)
                {
                    var op = Advance().Kind;
                    var right = ParseMultiplicative();
                    if (op == ExprTokenKind.Plus && (left == DataType.String || right == DataType.String || (left == DataType.Char && right == DataType.Char)))
                    {
                        left = DataType.String;
                    }
                    else
                    {
                        RequireNum(left);
                        RequireNum(right);
                        left = (left == DataType.Real || right == DataType.Real) ? DataType.Real :
                               (left == DataType.Unknown || right == DataType.Unknown) ? DataType.Unknown : DataType.Integer;
                    }
                }
                return left;
            }

            private DataType ParseMultiplicative()
            {
                var left = ParseUnary();
                while (Current.Kind == ExprTokenKind.Star ||
                       Current.Kind == ExprTokenKind.Slash ||
                       Current.Kind == ExprTokenKind.Div ||
                       Current.Kind == ExprTokenKind.Mod)
                {
                    var op = Advance().Kind;
                    var right = ParseUnary();
                    RequireNum(left);
                    RequireNum(right);
                    if (op == ExprTokenKind.Slash) left = DataType.Real;
                    else if (op == ExprTokenKind.Div || op == ExprTokenKind.Mod) left = DataType.Integer;
                    else left = (left == DataType.Real || right == DataType.Real) ? DataType.Real :
                                (left == DataType.Unknown || right == DataType.Unknown) ? DataType.Unknown : DataType.Integer;
                }
                return left;
            }

            private DataType ParseUnary()
            {
                if (Current.Kind == ExprTokenKind.Minus || Current.Kind == ExprTokenKind.Plus)
                {
                    Advance();
                    var t = ParseUnary();
                    RequireNum(t);
                    return t;
                }
                if (Current.Kind == ExprTokenKind.Not)
                {
                    Advance();
                    var t = ParseUnary();
                    RequireBool(t);
                    return DataType.Boolean;
                }
                return ParsePower();
            }

            private DataType ParsePower()
            {
                var left = ParsePrimary();
                if (Current.Kind == ExprTokenKind.Caret)
                {
                    Advance();
                    var right = ParseUnary();
                    RequireNum(left);
                    RequireNum(right);
                    return (left == DataType.Integer && right == DataType.Integer) ? DataType.Integer : DataType.Real;
                }
                return left;
            }

            private DataType ParsePrimary()
            {
                var tok = Current;
                switch (tok.Kind)
                {
                    case ExprTokenKind.NumberInt: Advance(); return DataType.Integer;
                    case ExprTokenKind.NumberReal: Advance(); return DataType.Real;
                    case ExprTokenKind.String: Advance(); return DataType.String;
                    case ExprTokenKind.Char: Advance(); return DataType.Char;
                    case ExprTokenKind.True:
                    case ExprTokenKind.False: Advance(); return DataType.Boolean;
                    case ExprTokenKind.LParen:
                        Advance();
                        var inner = ParseExpression();
                        if (Current.Kind != ExprTokenKind.RParen)
                            throw new ExpressionException("ERR_MISSING_RPAREN", "Missing closing parenthesis ')'.");
                        Advance();
                        return inner;
                    case ExprTokenKind.Identifier:
                        Advance();
                        if (Current.Kind == ExprTokenKind.LParen)
                        {
                            return ParseFunctionType(tok.Text);
                        }
                        return _lookup(tok.Text);
                    default:
                        throw new ExpressionException("ERR_UNEXPECTED_TOKEN", $"Unexpected token '{tok.Text}'.", tok.Text);
                }
            }

            private DataType ParseFunctionType(string funcName)
            {
                Advance();
                var argTypes = new List<DataType>();
                if (Current.Kind != ExprTokenKind.RParen)
                {
                    argTypes.Add(ParseExpression());
                    while (Current.Kind == ExprTokenKind.Comma)
                    {
                        Advance();
                        argTypes.Add(ParseExpression());
                    }
                }
                if (Current.Kind != ExprTokenKind.RParen)
                    throw new ExpressionException("ERR_MISSING_RPAREN", "Missing closing parenthesis ')'.");
                Advance();

                string lower = funcName.ToLowerInvariant();
                switch (lower)
                {
                    case "abs":
                        if (argTypes.Count != 1) throw new ExpressionException("ERR_WRONG_ARG_COUNT", $"Function '{funcName}' expects 1 argument.", funcName, 1);
                        RequireNum(argTypes[0]);
                        return argTypes[0];
                    case "sqrt":
                    case "racine":
                        if (argTypes.Count != 1) throw new ExpressionException("ERR_WRONG_ARG_COUNT", $"Function '{funcName}' expects 1 argument.", funcName, 1);
                        RequireNum(argTypes[0]);
                        return DataType.Real;
                    case "round":
                    case "arrondi":
                    case "trunc":
                    case "ent":
                        if (argTypes.Count != 1) throw new ExpressionException("ERR_WRONG_ARG_COUNT", $"Function '{funcName}' expects 1 argument.", funcName, 1);
                        RequireNum(argTypes[0]);
                        return DataType.Integer;
                    case "length":
                    case "longueur":
                        if (argTypes.Count != 1) throw new ExpressionException("ERR_WRONG_ARG_COUNT", $"Function '{funcName}' expects 1 argument.", funcName, 1);
                        return DataType.Integer;
                    default:
                        throw new ExpressionException("ERR_UNKNOWN_FUNC", $"Unknown function '{funcName}'.", funcName);
                }
            }

            private static bool IsNum(DataType t) => t == DataType.Integer || t == DataType.Real || t == DataType.Unknown;

            private static void RequireNum(DataType t)
            {
                if (!IsNum(t)) throw new ExpressionException("ERR_NOT_NUMERIC", $"Expected numeric expression, got '{t}'.", t);
            }

            private static void RequireBool(DataType t)
            {
                if (t != DataType.Boolean && t != DataType.Unknown)
                    throw new ExpressionException("ERR_NOT_BOOLEAN", $"Expected boolean expression, got '{t}'.", t);
            }
        }
    }
}
