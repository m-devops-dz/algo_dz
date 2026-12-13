using System;
using System.Collections.Generic;
using System.Linq;
using AlgoDZ.Core.Ast;
using AlgoDZ.Core.Diagnostics;
using AlgoDZ.Core.Expressions;
using AlgoDZ.Core.Syntax;

namespace AlgoDZ.Core.Runtime
{
    public enum ExecutionState
    {
        Ready,
        Paused,
        WaitingForInput,
        Completed,
        Error
    }

    public sealed class VariableWatchItem
    {
        public string Name { get; set; }
        public DataType Type { get; set; }
        public string Value { get; set; }
        public bool IsConstant { get; set; }
        public bool IsInitialized { get; set; }
    }

    public sealed class TraceEntry
    {
        public int StepNumber { get; set; }
        public string StatementId { get; set; }
        public string Action { get; set; }
        public string VariableName { get; set; }
        public string NewValue { get; set; }
    }

    public sealed class StepInterpreter
    {
        private sealed class BlockFrame
        {
            public List<StatementNode> Statements;
            public int NextIndex;
            public WhileStatement WhileOwner;
            public ForStatement ForOwner;
            public bool ForInitialized;
            public double ForEnd;
            public double ForStep;
            public bool ForIsInteger;
        }

        private readonly AlgorithmDocument _document;
        private readonly KeywordLanguage _keywordLanguage;
        private readonly AssignmentOperator _assignOp;
        private readonly bool _strictTyping;
        private readonly Stack<BlockFrame> _frames = new Stack<BlockFrame>();
        private readonly Dictionary<string, AlgoValue> _values = new Dictionary<string, AlgoValue>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, DataType> _declaredTypes = new Dictionary<string, DataType>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _constants = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> _variableOrder = new List<string>();

        private ReadStatement _pendingRead;

        public ExecutionState State { get; private set; } = ExecutionState.Ready;
        public string ActiveStatementId { get; private set; }
        public string PendingInputVariable => _pendingRead?.VariableName;
        public DataType PendingInputType => _pendingRead != null && _declaredTypes.TryGetValue(_pendingRead.VariableName, out var t) ? t : DataType.Unknown;
        public int StepCount { get; private set; }
        public int MaxSteps { get; set; } = 100000;
        public List<string> OutputLines { get; } = new List<string>();
        public List<TraceEntry> Trace { get; } = new List<TraceEntry>();
        public DiagnosticMessage LastError { get; private set; }

        public event Action<string> OutputAppended;

        public StepInterpreter(AlgorithmDocument document, KeywordLanguage keywordLanguage = KeywordLanguage.English, AssignmentOperator assignOp = AssignmentOperator.Equals)
        {
            _document = document ?? throw new ArgumentNullException(nameof(document));
            _keywordLanguage = keywordLanguage;
            _assignOp = assignOp;
            _strictTyping = document.Mode == ProjectMode.Textual;
            Reset();
        }

        public void Reset()
        {
            _frames.Clear();
            _values.Clear();
            _declaredTypes.Clear();
            _constants.Clear();
            _variableOrder.Clear();
            OutputLines.Clear();
            Trace.Clear();
            LastError = null;
            _pendingRead = null;
            StepCount = 0;
            ActiveStatementId = null;

            try
            {
                foreach (var c in _document.Constants)
                {
                    if (string.IsNullOrWhiteSpace(c.Name)) continue;
                    var val = ExpressionEngine.Evaluate(c.RawValue, LookupRuntimeValue);
                    val = AlgoValue.ConvertForAssignment(c.Type, val);
                    _declaredTypes[c.Name] = c.Type;
                    _values[c.Name] = val;
                    _constants.Add(c.Name);
                    if (!_variableOrder.Contains(c.Name, StringComparer.OrdinalIgnoreCase))
                        _variableOrder.Add(c.Name);
                }

                foreach (var v in _document.Variables)
                {
                    if (string.IsNullOrWhiteSpace(v.Name)) continue;
                    _declaredTypes[v.Name] = v.Type;
                    if (!_variableOrder.Contains(v.Name, StringComparer.OrdinalIgnoreCase))
                        _variableOrder.Add(v.Name);
                }

                _frames.Push(new BlockFrame { Statements = _document.Statements, NextIndex = 0 });
                State = ExecutionState.Ready;
                PeekNextActiveStatement();
            }
            catch (ExpressionException ex)
            {
                Fail(ex.ErrorCode, ex.ErrorCode, ex.Message, null, ex.Args);
            }
        }

        public List<VariableWatchItem> GetWatchSnapshot()
        {
            var list = new List<VariableWatchItem>();
            foreach (var name in _variableOrder)
            {
                bool hasVal = _values.TryGetValue(name, out var val);
                DataType type = _declaredTypes.TryGetValue(name, out var dt) ? dt : (hasVal ? val.Type : DataType.Unknown);
                list.Add(new VariableWatchItem
                {
                    Name = name,
                    Type = type,
                    Value = hasVal ? val.ToDisplayString(_keywordLanguage) : "—",
                    IsConstant = _constants.Contains(name),
                    IsInitialized = hasVal
                });
            }
            return list;
        }

        public ExecutionState RunUntilPauseOrInput()
        {
            while (State == ExecutionState.Ready || State == ExecutionState.Paused)
            {
                Step();
            }
            return State;
        }

        public ExecutionState Step()
        {
            if (State == ExecutionState.Completed || State == ExecutionState.Error || State == ExecutionState.WaitingForInput)
                return State;

            if (StepCount >= MaxSteps)
            {
                Fail("ERR_INFINITE_LOOP", "ERR_INFINITE_LOOP", $"Execution stopped: exceeded maximum step limit ({MaxSteps}). Possible infinite loop.", ActiveStatementId, MaxSteps);
                return State;
            }

            while (_frames.Count > 0)
            {
                var frame = _frames.Peek();

                // End of current frame's statement list
                if (frame.NextIndex >= frame.Statements.Count)
                {
                    if (frame.WhileOwner != null)
                    {
                        // Re-evaluate While condition
                        ActiveStatementId = frame.WhileOwner.Id;
                        StepCount++;
                        try
                        {
                            var condVal = ExpressionEngine.Evaluate(frame.WhileOwner.Condition, LookupRuntimeValue);
                            if (condVal.AsBool())
                            {
                                frame.NextIndex = 0;
                                State = ExecutionState.Paused;
                                PeekNextActiveStatement();
                                return State;
                            }
                            else
                            {
                                _frames.Pop();
                                continue;
                            }
                        }
                        catch (ExpressionException ex)
                        {
                            Fail(ex.ErrorCode, ex.ErrorCode, ex.Message, frame.WhileOwner.Id, ex.Args);
                            return State;
                        }
                    }

                    if (frame.ForOwner != null)
                    {
                        // Increment For counter and re-check bound
                        ActiveStatementId = frame.ForOwner.Id;
                        StepCount++;
                        try
                        {
                            var curVal = _values[frame.ForOwner.VariableName];
                            double nextNum = curVal.AsDouble() + frame.ForStep;
                            bool keepGoing = frame.ForStep >= 0
                                ? nextNum <= frame.ForEnd + 1e-12
                                : nextNum >= frame.ForEnd - 1e-12;

                            if (keepGoing)
                            {
                                AlgoValue nextVal = frame.ForIsInteger
                                    ? AlgoValue.FromInteger((long)Math.Round(nextNum))
                                    : AlgoValue.FromReal(nextNum);
                                SetVariable(frame.ForOwner.VariableName, nextVal, frame.ForOwner.Id);
                                Trace.Add(new TraceEntry
                                {
                                    StepNumber = StepCount,
                                    StatementId = frame.ForOwner.Id,
                                    Action = AlgorithmFormatter.FormatSingleLine(frame.ForOwner, _keywordLanguage, _assignOp),
                                    VariableName = frame.ForOwner.VariableName,
                                    NewValue = nextVal.ToDisplayString(_keywordLanguage)
                                });
                                frame.NextIndex = 0;
                                State = ExecutionState.Paused;
                                PeekNextActiveStatement();
                                return State;
                            }
                            else
                            {
                                _frames.Pop();
                                continue;
                            }
                        }
                        catch (ExpressionException ex)
                        {
                            Fail(ex.ErrorCode, ex.ErrorCode, ex.Message, frame.ForOwner.Id, ex.Args);
                            return State;
                        }
                    }

                    _frames.Pop();
                    continue;
                }

                var stmt = frame.Statements[frame.NextIndex++];
                ActiveStatementId = stmt.Id;
                StepCount++;

                try
                {
                    switch (stmt)
                    {
                        case CommentStatement _:
                            // Comments do nothing; advance automatically
                            continue;

                        case ReadStatement r:
                            _pendingRead = r;
                            State = ExecutionState.WaitingForInput;
                            return State;

                        case WriteStatement w:
                            var parts = new List<string>();
                            foreach (var expr in w.Expressions)
                            {
                                var val = ExpressionEngine.Evaluate(expr, LookupRuntimeValue);
                                parts.Add(val.ToDisplayString(_keywordLanguage));
                            }
                            string line = string.Concat(parts);
                            OutputLines.Add(line);
                            OutputAppended?.Invoke(line);
                            Trace.Add(new TraceEntry
                            {
                                StepNumber = StepCount,
                                StatementId = w.Id,
                                Action = AlgorithmFormatter.FormatSingleLine(w, _keywordLanguage, _assignOp),
                                VariableName = "",
                                NewValue = line
                            });
                            State = ExecutionState.Paused;
                            PeekNextActiveStatement();
                            return State;

                        case AssignStatement a:
                            if (_constants.Contains(a.VariableName))
                            {
                                Fail("ERR_MODIFY_CONST", "ERR_MODIFY_CONST", $"Cannot modify constant '{a.VariableName}'.", a.Id, a.VariableName);
                                return State;
                            }
                            var evalVal = ExpressionEngine.Evaluate(a.Expression, LookupRuntimeValue);
                            SetVariable(a.VariableName, evalVal, a.Id);
                            Trace.Add(new TraceEntry
                            {
                                StepNumber = StepCount,
                                StatementId = a.Id,
                                Action = AlgorithmFormatter.FormatSingleLine(a, _keywordLanguage, _assignOp),
                                VariableName = a.VariableName,
                                NewValue = _values[a.VariableName].ToDisplayString(_keywordLanguage)
                            });
                            State = ExecutionState.Paused;
                            PeekNextActiveStatement();
                            return State;

                        case IfStatement ifs:
                            var ifCond = ExpressionEngine.Evaluate(ifs.Condition, LookupRuntimeValue).AsBool();
                            Trace.Add(new TraceEntry
                            {
                                StepNumber = StepCount,
                                StatementId = ifs.Id,
                                Action = AlgorithmFormatter.FormatSingleLine(ifs, _keywordLanguage, _assignOp),
                                VariableName = "?",
                                NewValue = AlgoValue.FromBoolean(ifCond).ToDisplayString(_keywordLanguage)
                            });
                            if (ifCond && ifs.ThenBranch.Count > 0)
                            {
                                _frames.Push(new BlockFrame { Statements = ifs.ThenBranch, NextIndex = 0 });
                            }
                            else if (!ifCond && ifs.ElseBranch.Count > 0)
                            {
                                _frames.Push(new BlockFrame { Statements = ifs.ElseBranch, NextIndex = 0 });
                            }
                            State = ExecutionState.Paused;
                            PeekNextActiveStatement();
                            return State;

                        case WhileStatement whiles:
                            var wCond = ExpressionEngine.Evaluate(whiles.Condition, LookupRuntimeValue).AsBool();
                            Trace.Add(new TraceEntry
                            {
                                StepNumber = StepCount,
                                StatementId = whiles.Id,
                                Action = AlgorithmFormatter.FormatSingleLine(whiles, _keywordLanguage, _assignOp),
                                VariableName = "?",
                                NewValue = AlgoValue.FromBoolean(wCond).ToDisplayString(_keywordLanguage)
                            });
                            if (wCond)
                            {
                                _frames.Push(new BlockFrame
                                {
                                    Statements = whiles.Body,
                                    NextIndex = 0,
                                    WhileOwner = whiles
                                });
                            }
                            State = ExecutionState.Paused;
                            PeekNextActiveStatement();
                            return State;

                        case ForStatement fors:
                            if (_constants.Contains(fors.VariableName))
                            {
                                Fail("ERR_MODIFY_CONST", "ERR_MODIFY_CONST", $"Cannot modify constant '{fors.VariableName}'.", fors.Id, fors.VariableName);
                                return State;
                            }
                            var startVal = ExpressionEngine.Evaluate(fors.StartExpression, LookupRuntimeValue);
                            var endVal = ExpressionEngine.Evaluate(fors.EndExpression, LookupRuntimeValue);
                            var stepVal = string.IsNullOrWhiteSpace(fors.StepExpression)
                                ? AlgoValue.FromInteger(1)
                                : ExpressionEngine.Evaluate(fors.StepExpression, LookupRuntimeValue);

                            double stepNum = stepVal.AsDouble();
                            if (Math.Abs(stepNum) < 1e-12)
                            {
                                Fail("ERR_FOR_ZERO_STEP", "ERR_FOR_ZERO_STEP", "For loop step cannot be zero.", fors.Id);
                                return State;
                            }

                            bool isInt = startVal.Type == DataType.Integer && stepVal.Type == DataType.Integer &&
                                         (!_declaredTypes.TryGetValue(fors.VariableName, out var declT) || declT == DataType.Integer);

                            AlgoValue initCounter = isInt
                                ? AlgoValue.FromInteger(startVal.AsLong())
                                : AlgoValue.FromReal(startVal.AsDouble());

                            SetVariable(fors.VariableName, initCounter, fors.Id);
                            Trace.Add(new TraceEntry
                            {
                                StepNumber = StepCount,
                                StatementId = fors.Id,
                                Action = AlgorithmFormatter.FormatSingleLine(fors, _keywordLanguage, _assignOp),
                                VariableName = fors.VariableName,
                                NewValue = initCounter.ToDisplayString(_keywordLanguage)
                            });

                            double startNum = startVal.AsDouble();
                            double endNum = endVal.AsDouble();
                            bool enter = stepNum >= 0 ? startNum <= endNum + 1e-12 : startNum >= endNum - 1e-12;
                            if (enter)
                            {
                                _frames.Push(new BlockFrame
                                {
                                    Statements = fors.Body,
                                    NextIndex = 0,
                                    ForOwner = fors,
                                    ForInitialized = true,
                                    ForEnd = endNum,
                                    ForStep = stepNum,
                                    ForIsInteger = isInt
                                });
                            }
                            State = ExecutionState.Paused;
                            PeekNextActiveStatement();
                            return State;
                    }
                }
                catch (ExpressionException ex)
                {
                    Fail(ex.ErrorCode, ex.ErrorCode, ex.Message, stmt.Id, ex.Args);
                    return State;
                }
            }

            ActiveStatementId = null;
            State = ExecutionState.Completed;
            return State;
        }

        public bool ProvideInput(string rawInput, out DiagnosticMessage error)
        {
            error = null;
            if (State != ExecutionState.WaitingForInput || _pendingRead == null)
                return false;

            string varName = _pendingRead.VariableName;
            string stmtId = _pendingRead.Id;
            DataType targetType = DataType.Unknown;

            if (_strictTyping)
            {
                if (!_declaredTypes.TryGetValue(varName, out targetType))
                {
                    Fail("ERR_UNDECLARED_VAR", "ERR_UNDECLARED_VAR", $"Variable '{varName}' is not declared.", stmtId, varName);
                    error = LastError;
                    return false;
                }
            }
            else if (_declaredTypes.TryGetValue(varName, out var dt))
            {
                targetType = dt;
            }

            if (!AlgoValue.TryParseInput(rawInput, targetType, out var parsedVal))
            {
                error = new DiagnosticMessage(
                    DiagnosticSeverity.Error,
                    "ERR_INVALID_INPUT",
                    "ERR_INVALID_INPUT",
                    $"Invalid input '{rawInput}' for variable '{varName}' of type '{targetType}'.",
                    stmtId,
                    null,
                    rawInput, varName, targetType);
                return false;
            }

            SetVariable(varName, parsedVal, stmtId);
            Trace.Add(new TraceEntry
            {
                StepNumber = StepCount,
                StatementId = stmtId,
                Action = AlgorithmFormatter.FormatSingleLine(_pendingRead, _keywordLanguage, _assignOp),
                VariableName = varName,
                NewValue = parsedVal.ToDisplayString(_keywordLanguage)
            });

            _pendingRead = null;
            State = ExecutionState.Paused;
            PeekNextActiveStatement();
            return true;
        }

        private AlgoValue LookupRuntimeValue(string name)
        {
            if (_values.TryGetValue(name, out var val)) return val;
            if (_strictTyping && !_declaredTypes.ContainsKey(name))
                throw new ExpressionException("ERR_UNDECLARED_VAR", $"Variable '{name}' is not declared.", name);
            throw new ExpressionException("ERR_UNINITIALIZED_VAR", $"Variable '{name}' is used before being assigned a value.", name);
        }

        private void SetVariable(string name, AlgoValue value, string stmtId)
        {
            if (_strictTyping)
            {
                if (!_declaredTypes.TryGetValue(name, out var declType))
                    throw new ExpressionException("ERR_UNDECLARED_VAR", $"Variable '{name}' is not declared.", name);
                value = AlgoValue.ConvertForAssignment(declType, value);
            }
            else
            {
                if (!_variableOrder.Contains(name, StringComparer.OrdinalIgnoreCase))
                    _variableOrder.Add(name);
            }
            _values[name] = value;
        }

        private void PeekNextActiveStatement()
        {
            foreach (var frame in _frames)
            {
                if (frame.NextIndex < frame.Statements.Count)
                {
                    ActiveStatementId = frame.Statements[frame.NextIndex].Id;
                    return;
                }
                if (frame.WhileOwner != null)
                {
                    ActiveStatementId = frame.WhileOwner.Id;
                    return;
                }
                if (frame.ForOwner != null)
                {
                    ActiveStatementId = frame.ForOwner.Id;
                    return;
                }
            }
        }

        private void Fail(string code, string key, string message, string stmtId, params object[] args)
        {
            LastError = new DiagnosticMessage(DiagnosticSeverity.Error, code, key, message, stmtId, null, args);
            State = ExecutionState.Error;
        }
    }
}
