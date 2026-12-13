using System;
using System.Collections.Generic;

namespace AlgoDZ.Core.Syntax
{
    public enum IdentifierValidationError
    {
        None,
        Empty,
        ContainsSpace,
        MustStartWithLetter,
        InvalidCharacter,
        ReservedKeyword
    }

    public sealed class IdentifierValidationResult
    {
        public bool IsValid => Error == IdentifierValidationError.None;
        public IdentifierValidationError Error { get; }
        public string MessageKey { get; }
        public string FallbackMessage { get; }
        public object[] Args { get; }

        private IdentifierValidationResult(IdentifierValidationError error, string messageKey, string fallbackMessage, params object[] args)
        {
            Error = error;
            MessageKey = messageKey;
            FallbackMessage = fallbackMessage;
            Args = args ?? Array.Empty<object>();
        }

        public static readonly IdentifierValidationResult Valid =
            new IdentifierValidationResult(IdentifierValidationError.None, null, null);

        public static IdentifierValidationResult Fail(IdentifierValidationError error, string messageKey, string fallbackMessage, params object[] args) =>
            new IdentifierValidationResult(error, messageKey, fallbackMessage, args);
    }

    /// <summary>
    /// Validates algorithm, variable, and constant identifiers according to Algerian CS curriculum rules:
    /// 1. Only letters (A-Z, a-z, accented Latin letters), digits (0-9), and underscore (_) are allowed.
    /// 2. Cannot contain spaces.
    /// 3. Must start with a letter (not a digit or underscore).
    /// 4. Cannot be a reserved keyword.
    /// </summary>
    public static class IdentifierValidator
    {
        private static readonly HashSet<string> ReservedKeywords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            // Structure
            "algorithm", "algorithme",
            "const", "constante", "constantes",
            "var", "variable", "variables",
            "start", "begin", "debut", "début",
            "end", "fin", "fin_algorithme",

            // Input / Output
            "read", "lire",
            "write", "ecrire", "écrire", "afficher",

            // Control flow
            "if", "si", "then", "alors", "else", "sinon", "endif", "finsi", "fin_si",
            "for", "pour", "from", "de", "to", "à", "step", "pas", "do", "faire", "endfor", "finpour", "fin_pour",
            "while", "tantque", "endwhile", "fintantque", "fin_tant_que",
            "repeat", "repeter", "répéter", "until", "jusqua",

            // Logical / arithmetic keywords & boolean literals
            "and", "et", "or", "ou", "not", "non",
            "div", "mod",
            "true", "vrai", "false", "faux",

            // Data types
            "integer", "int", "entier",
            "real", "reel", "réel", "float", "double",
            "string", "chaine", "chaîne",
            "char", "character", "caractere", "caractère",
            "boolean", "bool", "booleen", "booléen"
        };

        public static bool IsReservedKeyword(string name)
        {
            return !string.IsNullOrWhiteSpace(name) && ReservedKeywords.Contains(name.Trim());
        }

        public static bool IsValid(string name) => Validate(name).IsValid;

        public static IdentifierValidationResult Validate(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return IdentifierValidationResult.Fail(
                    IdentifierValidationError.Empty,
                    "ERR_ID_EMPTY",
                    "Identifier name cannot be empty.");
            }

            string trimmed = name.Trim();

            for (int i = 0; i < trimmed.Length; i++)
            {
                if (char.IsWhiteSpace(trimmed[i]))
                {
                    return IdentifierValidationResult.Fail(
                        IdentifierValidationError.ContainsSpace,
                        "ERR_ID_SPACE",
                        $"Invalid identifier '{trimmed}': spaces are not allowed.",
                        trimmed);
                }
            }

            if (!IsAllowedLetter(trimmed[0]))
            {
                return IdentifierValidationResult.Fail(
                    IdentifierValidationError.MustStartWithLetter,
                    "ERR_ID_START_LETTER",
                    $"Invalid identifier '{trimmed}': must start with a letter (A-Z or a-z).",
                    trimmed);
            }

            for (int i = 1; i < trimmed.Length; i++)
            {
                char c = trimmed[i];
                if (!IsAllowedLetter(c) && !(c >= '0' && c <= '9') && c != '_')
                {
                    return IdentifierValidationResult.Fail(
                        IdentifierValidationError.InvalidCharacter,
                        "ERR_ID_INVALID_CHARS",
                        $"Invalid identifier '{trimmed}': only letters (A-Z, a-z), digits (0-9), and '_' are allowed.",
                        trimmed);
                }
            }

            if (ReservedKeywords.Contains(trimmed))
            {
                return IdentifierValidationResult.Fail(
                    IdentifierValidationError.ReservedKeyword,
                    "ERR_ID_RESERVED_KEYWORD",
                    $"Invalid identifier '{trimmed}': reserved keywords cannot be used as names.",
                    trimmed);
            }

            return IdentifierValidationResult.Valid;
        }

        private static bool IsAllowedLetter(char c)
        {
            if ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z'))
                return true;

            // Allow common French accented Latin letters (e.g., résultat, prénom, élève)
            if ((c >= '\u00C0' && c <= '\u00D6') ||
                (c >= '\u00D8' && c <= '\u00F6') ||
                (c >= '\u00F8' && c <= '\u00FF') ||
                c == '\u0152' || c == '\u0153')
                return true;

            return false;
        }
    }
}
