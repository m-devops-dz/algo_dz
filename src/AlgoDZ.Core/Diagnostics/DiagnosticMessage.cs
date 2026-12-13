using System;

namespace AlgoDZ.Core.Diagnostics
{
    public enum DiagnosticSeverity
    {
        Info,
        Warning,
        Error
    }

    public sealed class DiagnosticMessage
    {
        public DiagnosticSeverity Severity { get; set; } = DiagnosticSeverity.Error;
        public string Code { get; set; } = string.Empty;
        public string MessageKey { get; set; } = string.Empty;
        public object[] Args { get; set; } = Array.Empty<object>();
        public string StatementId { get; set; }
        public int? LineNumber { get; set; }
        public string FallbackMessage { get; set; } = string.Empty;

        public DiagnosticMessage() { }

        public DiagnosticMessage(DiagnosticSeverity severity, string code, string messageKey, string fallbackMessage, string statementId = null, int? lineNumber = null, params object[] args)
        {
            Severity = severity;
            Code = code;
            MessageKey = messageKey;
            FallbackMessage = fallbackMessage;
            StatementId = statementId;
            LineNumber = lineNumber;
            Args = args ?? Array.Empty<object>();
        }

        public override string ToString()
        {
            string loc = LineNumber.HasValue ? $"[L{LineNumber.Value}] " : "";
            return $"{loc}{Code}: {FallbackMessage}";
        }
    }
}
