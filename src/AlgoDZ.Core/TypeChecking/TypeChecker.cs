using System;
using System.Collections.Generic;
using System.Linq;
using AlgoDZ.Core.Ast;
using AlgoDZ.Core.Diagnostics;
using AlgoDZ.Core.Expressions;
using AlgoDZ.Core.Syntax;

namespace AlgoDZ.Core.TypeChecking
{
    public static class TypeChecker
    {
        public static List<DiagnosticMessage> Validate(AlgorithmDocument doc)
        {
            var diagnostics = new List<DiagnosticMessage>();
            if (doc == null) return diagnostics;

            bool strict = doc.Mode == ProjectMode.Textual;
            var symbolTypes = new Dictionary<string, DataType>(StringComparer.OrdinalIgnoreCase);
            var constantNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // Check algorithm name
            if (!string.IsNullOrWhiteSpace(doc.Name))
            {
                var algoNameCheck = IdentifierValidator.Validate(doc.Name);
                if (!algoNameCheck.IsValid)
                {
                    diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, "TC_INVALID_NAME", algoNameCheck.MessageKey, algoNameCheck.FallbackMessage, null, null, algoNameCheck.Args));
                }
            }

            // Check constants
            foreach (var c in doc.Constants)
            {
                if (string.IsNullOrWhiteSpace(c.Name))
                {
                    diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, "TC_EMPTY_NAME", "ERR_EMPTY_CONST_NAME", "Constant name cannot be empty."));
                    continue;
                }
                var constNameCheck = IdentifierValidator.Validate(c.Name);
                if (!constNameCheck.IsValid)
                {
                    diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, "TC_INVALID_NAME", constNameCheck.MessageKey, constNameCheck.FallbackMessage, null, null, constNameCheck.Args));
                    continue;
                }
                if (symbolTypes.ContainsKey(c.Name))
                {
                    diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, "TC_DUP_DECL", "ERR_DUPLICATE_DECL", $"Duplicate declaration of '{c.Name}'.", null, null, c.Name));
                    continue;
                }
                symbolTypes[c.Name] = c.Type;
                constantNames.Add(c.Name);

                try
                {
                    var exprType = ExpressionEngine.InferType(c.RawValue, name => symbolTypes.TryGetValue(name, out var t) ? t : DataType.Unknown);
                    if (!AlgoValue.CanAssign(c.Type, exprType))
                    {
                        diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, "TC_CONST_TYPE", "ERR_TYPE_MISMATCH", $"Constant '{c.Name}' value type '{exprType}' does not match declared type '{c.Type}'.", null, null, exprType, c.Type));
                    }
                }
                catch (ExpressionException ex)
                {
                    diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, ex.ErrorCode, ex.ErrorCode, ex.Message, null, null, ex.Args));
                }
            }

            // Check variables
            foreach (var v in doc.Variables)
            {
                if (string.IsNullOrWhiteSpace(v.Name))
                {
                    diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, "TC_EMPTY_NAME", "ERR_EMPTY_VAR_NAME", "Variable name cannot be empty."));
                    continue;
                }
                var varNameCheck = IdentifierValidator.Validate(v.Name);
                if (!varNameCheck.IsValid)
                {
                    diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, "TC_INVALID_NAME", varNameCheck.MessageKey, varNameCheck.FallbackMessage, null, null, varNameCheck.Args));
                    continue;
                }
                if (symbolTypes.ContainsKey(v.Name))
                {
                    diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, "TC_DUP_DECL", "ERR_DUPLICATE_DECL", $"Duplicate declaration of '{v.Name}'.", null, null, v.Name));
                    continue;
                }
                symbolTypes[v.Name] = v.Type;
            }

            ValidateStatements(doc.Statements, strict, symbolTypes, constantNames, diagnostics);
            return diagnostics;
        }

        private static void ValidateStatements(
            List<StatementNode> statements,
            bool strict,
            Dictionary<string, DataType> symbolTypes,
            HashSet<string> constantNames,
            List<DiagnosticMessage> diagnostics)
        {
            DataType LookupType(string name, string stmtId)
            {
                if (symbolTypes.TryGetValue(name, out var t)) return t;
                if (strict)
                {
                    diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, "TC_UNDECLARED", "ERR_UNDECLARED_VAR", $"Variable '{name}' is not declared.", stmtId, null, name));
                }
                return DataType.Unknown;
            }

            foreach (var stmt in statements)
            {
                switch (stmt)
                {
                    case ReadStatement r:
                        if (string.IsNullOrWhiteSpace(r.VariableName))
                        {
                            diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, "TC_READ_EMPTY", "ERR_READ_EMPTY", "Read statement requires a variable name.", r.Id));
                        }
                        else if (!IdentifierValidator.Validate(r.VariableName).IsValid)
                        {
                            var idCheck = IdentifierValidator.Validate(r.VariableName);
                            diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, "TC_INVALID_NAME", idCheck.MessageKey, idCheck.FallbackMessage, r.Id, null, idCheck.Args));
                        }
                        else if (constantNames.Contains(r.VariableName))
                        {
                            diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, "TC_MODIFY_CONST", "ERR_MODIFY_CONST", $"Cannot modify constant '{r.VariableName}'.", r.Id, null, r.VariableName));
                        }
                        else if (strict && !symbolTypes.ContainsKey(r.VariableName))
                        {
                            diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, "TC_UNDECLARED", "ERR_UNDECLARED_VAR", $"Variable '{r.VariableName}' is not declared.", r.Id, null, r.VariableName));
                        }
                        break;

                    case WriteStatement w:
                        if (w.Expressions == null || w.Expressions.Count == 0)
                        {
                            diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Warning, "TC_WRITE_EMPTY", "WARN_WRITE_EMPTY", "Write statement has no arguments.", w.Id));
                        }
                        else
                        {
                            foreach (var expr in w.Expressions)
                            {
                                try
                                {
                                    ExpressionEngine.InferType(expr, n => LookupType(n, w.Id));
                                }
                                catch (ExpressionException ex)
                                {
                                    diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, ex.ErrorCode, ex.ErrorCode, ex.Message, w.Id, null, ex.Args));
                                }
                            }
                        }
                        break;

                    case AssignStatement a:
                        if (string.IsNullOrWhiteSpace(a.VariableName))
                        {
                            diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, "TC_ASSIGN_EMPTY", "ERR_ASSIGN_EMPTY", "Assignment requires a target variable.", a.Id));
                            break;
                        }
                        var assignIdCheck = IdentifierValidator.Validate(a.VariableName);
                        if (!assignIdCheck.IsValid)
                        {
                            diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, "TC_INVALID_NAME", assignIdCheck.MessageKey, assignIdCheck.FallbackMessage, a.Id, null, assignIdCheck.Args));
                            break;
                        }
                        if (constantNames.Contains(a.VariableName))
                        {
                            diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, "TC_MODIFY_CONST", "ERR_MODIFY_CONST", $"Cannot assign to constant '{a.VariableName}'.", a.Id, null, a.VariableName));
                        }
                        DataType targetType = DataType.Unknown;
                        if (symbolTypes.TryGetValue(a.VariableName, out var declaredTarget))
                        {
                            targetType = declaredTarget;
                        }
                        else if (strict)
                        {
                            diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, "TC_UNDECLARED", "ERR_UNDECLARED_VAR", $"Variable '{a.VariableName}' is not declared.", a.Id, null, a.VariableName));
                        }

                        try
                        {
                            var rhsType = ExpressionEngine.InferType(a.Expression, n => LookupType(n, a.Id));
                            if (strict && targetType != DataType.Unknown && rhsType != DataType.Unknown && !AlgoValue.CanAssign(targetType, rhsType))
                            {
                                diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, "TC_TYPE_MISMATCH", "ERR_TYPE_MISMATCH", $"Cannot assign '{rhsType}' to variable '{a.VariableName}' of type '{targetType}'.", a.Id, null, rhsType, targetType));
                            }
                        }
                        catch (ExpressionException ex)
                        {
                            diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, ex.ErrorCode, ex.ErrorCode, ex.Message, a.Id, null, ex.Args));
                        }
                        break;

                    case IfStatement ifs:
                        try
                        {
                            var condType = ExpressionEngine.InferType(ifs.Condition, n => LookupType(n, ifs.Id));
                            if (strict && condType != DataType.Boolean && condType != DataType.Unknown)
                            {
                                diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, "TC_COND_BOOL", "ERR_COND_NOT_BOOL", $"If condition must be boolean, got '{condType}'.", ifs.Id, null, condType));
                            }
                        }
                        catch (ExpressionException ex)
                        {
                            diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, ex.ErrorCode, ex.ErrorCode, ex.Message, ifs.Id, null, ex.Args));
                        }
                        ValidateStatements(ifs.ThenBranch, strict, symbolTypes, constantNames, diagnostics);
                        ValidateStatements(ifs.ElseBranch, strict, symbolTypes, constantNames, diagnostics);
                        break;

                    case WhileStatement whiles:
                        try
                        {
                            var condType = ExpressionEngine.InferType(whiles.Condition, n => LookupType(n, whiles.Id));
                            if (strict && condType != DataType.Boolean && condType != DataType.Unknown)
                            {
                                diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, "TC_COND_BOOL", "ERR_COND_NOT_BOOL", $"While condition must be boolean, got '{condType}'.", whiles.Id, null, condType));
                            }
                        }
                        catch (ExpressionException ex)
                        {
                            diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, ex.ErrorCode, ex.ErrorCode, ex.Message, whiles.Id, null, ex.Args));
                        }
                        ValidateStatements(whiles.Body, strict, symbolTypes, constantNames, diagnostics);
                        break;

                    case ForStatement fors:
                        if (string.IsNullOrWhiteSpace(fors.VariableName))
                        {
                            diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, "TC_FOR_VAR", "ERR_FOR_VAR_EMPTY", "For loop requires a counter variable.", fors.Id));
                        }
                        else if (!IdentifierValidator.Validate(fors.VariableName).IsValid)
                        {
                            var forIdCheck = IdentifierValidator.Validate(fors.VariableName);
                            diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, "TC_INVALID_NAME", forIdCheck.MessageKey, forIdCheck.FallbackMessage, fors.Id, null, forIdCheck.Args));
                        }
                        else if (constantNames.Contains(fors.VariableName))
                        {
                            diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, "TC_MODIFY_CONST", "ERR_MODIFY_CONST", $"Cannot use constant '{fors.VariableName}' as loop counter.", fors.Id, null, fors.VariableName));
                        }
                        else if (strict)
                        {
                            if (!symbolTypes.TryGetValue(fors.VariableName, out var cntType))
                            {
                                diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, "TC_UNDECLARED", "ERR_UNDECLARED_VAR", $"Loop counter '{fors.VariableName}' is not declared.", fors.Id, null, fors.VariableName));
                            }
                            else if (cntType != DataType.Integer && cntType != DataType.Real)
                            {
                                diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, "TC_FOR_TYPE", "ERR_FOR_COUNTER_NUM", $"Loop counter '{fors.VariableName}' must be integer or real.", fors.Id, null, fors.VariableName));
                            }
                        }

                        ValidateNumericExpr(fors.StartExpression, fors.Id, strict, n => LookupType(n, fors.Id), diagnostics);
                        ValidateNumericExpr(fors.EndExpression, fors.Id, strict, n => LookupType(n, fors.Id), diagnostics);
                        if (!string.IsNullOrWhiteSpace(fors.StepExpression))
                        {
                            ValidateNumericExpr(fors.StepExpression, fors.Id, strict, n => LookupType(n, fors.Id), diagnostics);
                        }
                        ValidateStatements(fors.Body, strict, symbolTypes, constantNames, diagnostics);
                        break;
                }
            }
        }

        private static void ValidateNumericExpr(string expr, string stmtId, bool strict, Func<string, DataType> lookup, List<DiagnosticMessage> diagnostics)
        {
            try
            {
                var t = ExpressionEngine.InferType(expr, lookup);
                if (strict && t != DataType.Integer && t != DataType.Real && t != DataType.Unknown)
                {
                    diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, "TC_NOT_NUMERIC", "ERR_NOT_NUMERIC", $"Expected numeric expression, got '{t}'.", stmtId, null, t));
                }
            }
            catch (ExpressionException ex)
            {
                diagnostics.Add(new DiagnosticMessage(DiagnosticSeverity.Error, ex.ErrorCode, ex.ErrorCode, ex.Message, stmtId, null, ex.Args));
            }
        }

        /// <summary>
        /// Scans a Flowchart document (which may have undeclared variables like LARP)
        /// and infers variable declarations with best-guess DataTypes for conversion to Textual mode.
        /// </summary>
        public static List<VariableDeclaration> InferVariablesFromFlowchart(AlgorithmDocument doc)
        {
            var existing = new Dictionary<string, DataType>(StringComparer.OrdinalIgnoreCase);
            var order = new List<string>();
            var constants = new HashSet<string>(doc.Constants.Select(c => c.Name), StringComparer.OrdinalIgnoreCase);

            foreach (var v in doc.Variables)
            {
                if (!string.IsNullOrWhiteSpace(v.Name) && !existing.ContainsKey(v.Name))
                {
                    existing[v.Name] = v.Type;
                    order.Add(v.Name);
                }
            }

            void Register(string name, DataType hint)
            {
                if (string.IsNullOrWhiteSpace(name) || constants.Contains(name)) return;
                if (!existing.TryGetValue(name, out var current))
                {
                    existing[name] = hint;
                    order.Add(name);
                }
                else
                {
                    if (current == DataType.Unknown && hint != DataType.Unknown)
                        existing[name] = hint;
                    else if (current == DataType.Integer && hint == DataType.Real)
                        existing[name] = DataType.Real;
                }
            }

            void Scan(List<StatementNode> list)
            {
                foreach (var stmt in list)
                {
                    switch (stmt)
                    {
                        case ReadStatement r:
                            Register(r.VariableName, DataType.Unknown);
                            break;
                        case WriteStatement w:
                            foreach (var expr in w.Expressions)
                            {
                                foreach (var id in ExpressionEngine.ExtractIdentifiers(expr))
                                    Register(id, DataType.Unknown);
                            }
                            break;
                        case AssignStatement a:
                            DataType rhsType = DataType.Unknown;
                            try
                            {
                                rhsType = ExpressionEngine.InferType(a.Expression, n => existing.TryGetValue(n, out var t) ? t : DataType.Unknown);
                            }
                            catch { }
                            foreach (var id in ExpressionEngine.ExtractIdentifiers(a.Expression))
                                Register(id, DataType.Unknown);
                            Register(a.VariableName, rhsType);
                            break;
                        case IfStatement ifs:
                            foreach (var id in ExpressionEngine.ExtractIdentifiers(ifs.Condition))
                                Register(id, DataType.Unknown);
                            Scan(ifs.ThenBranch);
                            Scan(ifs.ElseBranch);
                            break;
                        case WhileStatement whiles:
                            foreach (var id in ExpressionEngine.ExtractIdentifiers(whiles.Condition))
                                Register(id, DataType.Unknown);
                            Scan(whiles.Body);
                            break;
                        case ForStatement fors:
                            Register(fors.VariableName, DataType.Integer);
                            foreach (var id in ExpressionEngine.ExtractIdentifiers(fors.StartExpression)) Register(id, DataType.Integer);
                            foreach (var id in ExpressionEngine.ExtractIdentifiers(fors.EndExpression)) Register(id, DataType.Integer);
                            foreach (var id in ExpressionEngine.ExtractIdentifiers(fors.StepExpression)) Register(id, DataType.Integer);
                            Scan(fors.Body);
                            break;
                    }
                }
            }

            Scan(doc.Statements);

            return order.Select(name => new VariableDeclaration
            {
                Name = name,
                Type = existing[name] == DataType.Unknown ? DataType.Real : existing[name]
            }).ToList();
        }
    }
}
