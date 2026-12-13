using System;
using AlgoDZ.Core.Ast;

namespace AlgoDZ.Core.Syntax
{
    public sealed class KeywordSet
    {
        public string Algorithm { get; private set; }
        public string Const { get; private set; }
        public string Var { get; private set; }
        public string Start { get; private set; }
        public string End { get; private set; }
        public string Read { get; private set; }
        public string Write { get; private set; }
        public string If { get; private set; }
        public string Then { get; private set; }
        public string Else { get; private set; }
        public string EndIf { get; private set; }
        public string For { get; private set; }
        public string From { get; private set; }
        public string To { get; private set; }
        public string Step { get; private set; }
        public string Do { get; private set; }
        public string EndFor { get; private set; }
        public string While { get; private set; }
        public string EndWhile { get; private set; }
        public string And { get; private set; }
        public string Or { get; private set; }
        public string Not { get; private set; }
        public string True { get; private set; }
        public string False { get; private set; }
        public string TypeInteger { get; private set; }
        public string TypeReal { get; private set; }
        public string TypeString { get; private set; }
        public string TypeChar { get; private set; }
        public string TypeBoolean { get; private set; }

        public static readonly KeywordSet English = new KeywordSet
        {
            Algorithm = "Algorithm",
            Const = "const",
            Var = "var",
            Start = "start",
            End = "end",
            Read = "Read",
            Write = "Write",
            If = "If",
            Then = "then",
            Else = "else",
            EndIf = "EndIf",
            For = "For",
            From = "from",
            To = "to",
            Step = "step",
            Do = "do",
            EndFor = "EndFor",
            While = "While",
            EndWhile = "EndWhile",
            And = "AND",
            Or = "OR",
            Not = "NOT",
            True = "true",
            False = "false",
            TypeInteger = "integer",
            TypeReal = "real",
            TypeString = "string",
            TypeChar = "char",
            TypeBoolean = "boolean"
        };

        public static readonly KeywordSet French = new KeywordSet
        {
            Algorithm = "Algorithme",
            Const = "const",
            Var = "var",
            Start = "Début",
            End = "Fin",
            Read = "Lire",
            Write = "Écrire",
            If = "Si",
            Then = "Alors",
            Else = "Sinon",
            EndIf = "FinSi",
            For = "Pour",
            From = "de",
            To = "à",
            Step = "pas",
            Do = "Faire",
            EndFor = "FinPour",
            While = "TantQue",
            EndWhile = "FinTantQue",
            And = "ET",
            Or = "OU",
            Not = "NON",
            True = "vrai",
            False = "faux",
            TypeInteger = "entier",
            TypeReal = "réel",
            TypeString = "chaine",
            TypeChar = "caractère",
            TypeBoolean = "booléen"
        };

        public static KeywordSet Get(KeywordLanguage language)
        {
            return language == KeywordLanguage.French ? French : English;
        }

        public string FormatType(DataType type)
        {
            switch (type)
            {
                case DataType.Integer: return TypeInteger;
                case DataType.Real: return TypeReal;
                case DataType.String: return TypeString;
                case DataType.Char: return TypeChar;
                case DataType.Boolean: return TypeBoolean;
                default: return TypeInteger;
            }
        }

        public static string FormatAssignOperator(AssignmentOperator op)
        {
            switch (op)
            {
                case AssignmentOperator.Arrow: return "←";
                case AssignmentOperator.ColonEquals: return ":=";
                default: return "=";
            }
        }

        public static bool TryParseDataType(string text, out DataType type)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                type = DataType.Unknown;
                return false;
            }

            string norm = text.Trim().ToLowerInvariant();
            switch (norm)
            {
                case "integer":
                case "int":
                case "entier":
                    type = DataType.Integer;
                    return true;
                case "real":
                case "float":
                case "double":
                case "réel":
                case "reel":
                    type = DataType.Real;
                    return true;
                case "string":
                case "chaine":
                case "chaîne":
                case "chaine de caracteres":
                case "chaîne de caractères":
                    type = DataType.String;
                    return true;
                case "char":
                case "character":
                case "caractere":
                case "caractère":
                    type = DataType.Char;
                    return true;
                case "boolean":
                case "bool":
                case "booleen":
                case "booléen":
                    type = DataType.Boolean;
                    return true;
                default:
                    type = DataType.Unknown;
                    return false;
            }
        }
    }
}
