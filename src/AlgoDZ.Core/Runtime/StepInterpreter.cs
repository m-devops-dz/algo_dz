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
        public int? LineNumber { get; set; }
        public string StatementId { get; set; }
        public string Action { get; set; }
        public string FlowchartLabel { get; set; }
        public string VariableName { get; set; }
        public string NewValue { get; set; }
        public Dictionary<string, string> VariableSnapshot { get; set; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    }

    public static class FlowPathKeys
    {
        public const string RootListKey = "root";
        public static string IfThenListKey(string ifId) => ifId + ":then";
        public static string IfElseListKey(string ifId) => ifId + ":else";
        public static string LoopBodyListKey(string loopId) => loopId + ":body";

        public static string Connector(string listKey, int index) => $"{listKey}:conn:{index}";
        public static string IfTrueEnter(string ifId) => $"{ifId}:if-true-enter";
        public static string IfFalseEnter(string ifId) => $"{ifId}:if-false-enter";
        public static string IfTrueExit(string ifId) => $"{ifId}:if-true-exit";
        public static string IfFalseExit(string ifId) => $"{ifId}:if-false-exit";
        public static string LoopEnter(string loopId) => $"{loopId}:loop-enter";
        public static string LoopBack(string loopId) => $"{loopId}:loop-back";
        public static string LoopExit(string loopId) => $"{loopId}:loop-exit";
    }

    public sealed class ExecutionPathState
    {
        public string ActiveStatementId { get; set; }
        public bool IsStarted { get; set; }
        public bool IsCompleted { get; set; }
        public HashSet<string> VisitedStatements { get; } = new HashSet<string>();
        public HashSet<string> VisitedEdges { get; } = new HashSet<string>();
        public HashSet<string> LastStepEdges { get; } = new HashSet<string>();
    }

    public sealed class StepInterpreter
    {
        private sealed class BlockFrame
        {
            public List<StatementNode> Statements;
            public int NextIndex;
            public string ListKey;
            public string ExitEdgeKey;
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
        private readonly Dictionary<string, int> _statementLineMap = new Dictionary<string, int>();
        private readonly HashSet<string> _visitedStatements = new HashSet<string>();
        private readonly HashSet<string> _visitedEdges = new HashSet<string>();
        private readonly HashSet<string> _lastStepEdges = new HashSet<string>();

        private ReadStatement _pendingRead;
        private bool _currentLineOpen;

        public ExecutionState State { get; private set; } = ExecutionState.Ready;
        public string ActiveStatementId { get; private set; }
        public string PendingInputVariable => _pendingRead?.VariableName;
        public DataType PendingInputType => _pendingRead != null && _declaredTypes.TryGetValue(_pendingRead.VariableName, out var t) ? t : DataType.Unknown;
        public int StepCount { get; private set; }
        public int MaxSteps { get; set; } = 100000;
        public List<string> OutputLines { get; } = new List<string>();
        public List<TraceEntry> Trace { get; } = new List<TraceEntry>();
        public List<string> GetTrackedVariableNames() => _variableOrder.Where(n => !_constants.Contains(n)).ToList();
        public DiagnosticMessage LastError { get; private set; }

        public event Action<string> OutputAppended;
        public event Action<string, bool> OutputWritten;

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
            _statementLineMap.Clear();
            OutputLines.Clear();
            Trace.Clear();

            // Build StatementId -> LineNumber map for textual mode trace table
            if (_document.Mode == ProjectMode.Textual)
            {
                foreach (var fl in AlgorithmFormatter.FormatLines(_document, _keywordLanguage, _assignOp))
                {
                    if (!string.IsNullOrEmpty(fl.StatementId) && !_statementLineMap.ContainsKey(fl.StatementId))
                    {
                        _statementLineMap[fl.StatementId] = fl.LineNumber;
                    }
                }
            }
            _visitedStatements.Clear();
            _visitedEdges.Clear();
            _lastStepEdges.Clear();
            LastError = null;
            _pendingRead = null;
            _currentLineOpen = false;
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

                _frames.Push(new BlockFrame { Statements = _document.Statements, NextIndex = 0, ListKey = FlowPathKeys.RootListKey });
                State = ExecutionState.Ready;
                RecordEdge(FlowPathKeys.Connector(FlowPathKeys.RootListKey, 0));
                PeekNextActiveStatement();
            }
            catch (ExpressionException ex)
            {
                Fail(ex.ErrorCode, ex.ErrorCode, ex.Message, null, ex.Args);
            }
        }

        public ExecutionPathState GetExecutionPathSnapshot()
        {
            var snap = new ExecutionPathState
            {
                ActiveStatementId = ActiveStatementId,
                IsStarted = true,
                IsCompleted = State == ExecutionState.Completed
            };
            foreach (var s in _visitedStatements) snap.VisitedStatements.Add(s);
            foreach (var e in _visitedEdges) snap.VisitedEdges.Add(e);
            foreach (var e in _lastStepEdges) snap.LastStepEdges.Add(e);
            return snap;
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

            _lastStepEdges.Clear();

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
                            RecordTrace(frame.WhileOwner, "?", AlgoValue.FromBoolean(condVal.AsBool()).ToDisplayString(_keywordLanguage));
                            _visitedStatements.Add(frame.WhileOwner.Id);
                            if (condVal.AsBool())
                            {
                                RecordEdge(FlowPathKeys.LoopEnter(frame.WhileOwner.Id));
                                frame.NextIndex = 0;
                                EnterLoopBody(frame, frame.WhileOwner.Id);
                                return State;
                            }
                            else
                            {
                                string loopId = frame.WhileOwner.Id;
                                _frames.Pop();
                                RecordEdge(FlowPathKeys.LoopExit(loopId));
                                AdvanceAfterStatement();
                                return State;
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

                            _visitedStatements.Add(frame.ForOwner.Id);
                            if (keepGoing)
                            {
                                AlgoValue nextVal = frame.ForIsInteger
                                    ? AlgoValue.FromInteger((long)Math.Round(nextNum))
                                    : AlgoValue.FromReal(nextNum);
                                SetVariable(frame.ForOwner.VariableName, nextVal, frame.ForOwner.Id);
                                RecordTrace(frame.ForOwner, frame.ForOwner.VariableName, nextVal.ToDisplayString(_keywordLanguage));
                                RecordEdge(FlowPathKeys.LoopEnter(frame.ForOwner.Id));
                                frame.NextIndex = 0;
                                EnterLoopBody(frame, frame.ForOwner.Id);
                                return State;
                            }
                            else
                            {
                                string loopId = frame.ForOwner.Id;
                                _frames.Pop();
                                RecordEdge(FlowPathKeys.LoopExit(loopId));
                                AdvanceAfterStatement();
                                return State;
                            }
                        }
                        catch (ExpressionException ex)
                        {
                            Fail(ex.ErrorCode, ex.ErrorCode, ex.Message, frame.ForOwner.Id, ex.Args);
                            return State;
                        }
                    }

                    if (!string.IsNullOrEmpty(frame.ExitEdgeKey))
                    {
                        RecordEdge(frame.ExitEdgeKey);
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
                            _visitedStatements.Add(stmt.Id);
                            RecordEdge(FlowPathKeys.Connector(frame.ListKey, frame.NextIndex));
                            continue;

                        case ReadStatement r:
                            _pendingRead = r;
                            State = ExecutionState.WaitingForInput;
                            return State;

                        case WriteStatement w:
                            var sbLine = new System.Text.StringBuilder();
                            foreach (var expr in w.Expressions)
                            {
                                var val = ExpressionEngine.Evaluate(expr, LookupRuntimeValue);
                                string piece = val.ToDisplayString(_keywordLanguage);
                                if (sbLine.Length > 0 && piece.Length > 0)
                                {
                                    char prevEnd = sbLine[sbLine.Length - 1];
                                    char nextStart = piece[0];
                                    bool prevNeedsSpace = char.IsLetterOrDigit(prevEnd) || prevEnd == ':';
                                    bool nextNeedsSpace = char.IsLetterOrDigit(nextStart) || nextStart == '-';
                                    if (prevNeedsSpace && nextNeedsSpace)
                                    {
                                        sbLine.Append(' ');
                                    }
                                }
                                sbLine.Append(piece);
                            }
                            string line = sbLine.ToString();
                            if (_currentLineOpen && OutputLines.Count > 0)
                                OutputLines[OutputLines.Count - 1] += line;
                            else
                                OutputLines.Add(line);
                            _currentLineOpen = !w.AddNewLine;
                            OutputAppended?.Invoke(line);
                            OutputWritten?.Invoke(line, w.AddNewLine);
                            RecordTrace(w, "", line);
                            _visitedStatements.Add(w.Id);
                            AdvanceAfterStatement();
                            return State;

                        case AssignStatement a:
                            if (_constants.Contains(a.VariableName))
                            {
                                Fail("ERR_MODIFY_CONST", "ERR_MODIFY_CONST", $"Cannot modify constant '{a.VariableName}'.", a.Id, a.VariableName);
                                return State;
                            }
                            var evalVal = ExpressionEngine.Evaluate(a.Expression, LookupRuntimeValue);
                            SetVariable(a.VariableName, evalVal, a.Id);
                            RecordTrace(a, a.VariableName, _values[a.VariableName].ToDisplayString(_keywordLanguage));
                            _visitedStatements.Add(a.Id);
                            AdvanceAfterStatement();
                            return State;

                        case IfStatement ifs:
                            var ifCond = ExpressionEngine.Evaluate(ifs.Condition, LookupRuntimeValue).AsBool();
                            RecordTrace(ifs, "?", AlgoValue.FromBoolean(ifCond).ToDisplayString(_keywordLanguage));
                            _visitedStatements.Add(ifs.Id);
                            if (ifCond)
                            {
                                string thenKey = FlowPathKeys.IfThenListKey(ifs.Id);
                                RecordEdge(FlowPathKeys.IfTrueEnter(ifs.Id));
                                RecordEdge(FlowPathKeys.Connector(thenKey, 0));
                                if (ifs.ThenBranch.Count > 0)
                                {
                                    _frames.Push(new BlockFrame
                                    {
                                        Statements = ifs.ThenBranch,
                                        NextIndex = 0,
                                        ListKey = thenKey,
                                        ExitEdgeKey = FlowPathKeys.IfTrueExit(ifs.Id)
                                    });
                                    ActiveStatementId = ifs.ThenBranch[0].Id;
                                    State = ExecutionState.Paused;
                                }
                                else
                                {
                                    RecordEdge(FlowPathKeys.IfTrueExit(ifs.Id));
                                    AdvanceAfterStatement();
                                }
                            }
                            else
                            {
                                string elseKey = FlowPathKeys.IfElseListKey(ifs.Id);
                                RecordEdge(FlowPathKeys.IfFalseEnter(ifs.Id));
                                RecordEdge(FlowPathKeys.Connector(elseKey, 0));
                                if (ifs.ElseBranch.Count > 0)
                                {
                                    _frames.Push(new BlockFrame
                                    {
                                        Statements = ifs.ElseBranch,
                                        NextIndex = 0,
                                        ListKey = elseKey,
                                        ExitEdgeKey = FlowPathKeys.IfFalseExit(ifs.Id)
                                    });
                                    ActiveStatementId = ifs.ElseBranch[0].Id;
                                    State = ExecutionState.Paused;
                                }
                                else
                                {
                                    RecordEdge(FlowPathKeys.IfFalseExit(ifs.Id));
                                    AdvanceAfterStatement();
                                }
                            }
                            return State;

                        case WhileStatement whiles:
                            var wCond = ExpressionEngine.Evaluate(whiles.Condition, LookupRuntimeValue).AsBool();
                            RecordTrace(whiles, "?", AlgoValue.FromBoolean(wCond).ToDisplayString(_keywordLanguage));
                            _visitedStatements.Add(whiles.Id);
                            if (wCond)
                            {
                                RecordEdge(FlowPathKeys.LoopEnter(whiles.Id));
                                var bodyFrame = new BlockFrame
                                {
                                    Statements = whiles.Body,
                                    NextIndex = 0,
                                    ListKey = FlowPathKeys.LoopBodyListKey(whiles.Id),
                                    WhileOwner = whiles
                                };
                                _frames.Push(bodyFrame);
                                EnterLoopBody(bodyFrame, whiles.Id);
                            }
                            else
                            {
                                RecordEdge(FlowPathKeys.LoopExit(whiles.Id));
                                AdvanceAfterStatement();
                            }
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
                            RecordTrace(fors, fors.VariableName, initCounter.ToDisplayString(_keywordLanguage));

                            _visitedStatements.Add(fors.Id);
                            double startNum = startVal.AsDouble();
                            double endNum = endVal.AsDouble();
                            bool enter = stepNum >= 0 ? startNum <= endNum + 1e-12 : startNum >= endNum - 1e-12;
                            if (enter)
                            {
                                RecordEdge(FlowPathKeys.LoopEnter(fors.Id));
                                var bodyFrame = new BlockFrame
                                {
                                    Statements = fors.Body,
                                    NextIndex = 0,
                                    ListKey = FlowPathKeys.LoopBodyListKey(fors.Id),
                                    ForOwner = fors,
                                    ForInitialized = true,
                                    ForEnd = endNum,
                                    ForStep = stepNum,
                                    ForIsInteger = isInt
                                };
                                _frames.Push(bodyFrame);
                                EnterLoopBody(bodyFrame, fors.Id);
                            }
                            else
                            {
                                RecordEdge(FlowPathKeys.LoopExit(fors.Id));
                                AdvanceAfterStatement();
                            }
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
            RecordTrace(_pendingRead, varName, parsedVal.ToDisplayString(_keywordLanguage));

            _pendingRead = null;
            _lastStepEdges.Clear();
            _visitedStatements.Add(stmtId);
            AdvanceAfterStatement();
            return true;
        }

        private void RecordTrace(StatementNode stmt, string changedVarName, string newValue)
        {
            var snapshot = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var vName in _variableOrder)
            {
                if (_constants.Contains(vName)) continue;
                if (_values.TryGetValue(vName, out var val))
                {
                    snapshot[vName] = val.ToDisplayString(_keywordLanguage);
                }
            }

            int? lineNum = _statementLineMap.TryGetValue(stmt.Id, out int ln) ? ln : (int?)null;
            Trace.Add(new TraceEntry
            {
                StepNumber = StepCount,
                LineNumber = lineNum,
                StatementId = stmt.Id,
                Action = AlgorithmFormatter.FormatSingleLine(stmt, _keywordLanguage, _assignOp),
                FlowchartLabel = AlgorithmFormatter.FormatFlowchartLabel(stmt, _keywordLanguage, _assignOp),
                VariableName = changedVarName,
                NewValue = newValue,
                VariableSnapshot = snapshot
            });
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

        private void RecordEdge(string edgeKey)
        {
            if (string.IsNullOrEmpty(edgeKey)) return;
            _visitedEdges.Add(edgeKey);
            _lastStepEdges.Add(edgeKey);
        }

        private void EnterLoopBody(BlockFrame bodyFrame, string loopId)
        {
            RecordEdge(FlowPathKeys.Connector(bodyFrame.ListKey, 0));
            if (bodyFrame.Statements.Count > 0)
            {
                ActiveStatementId = bodyFrame.Statements[0].Id;
            }
            else
            {
                RecordEdge(FlowPathKeys.LoopBack(loopId));
                ActiveStatementId = loopId;
            }
            State = ExecutionState.Paused;
        }

        private void AdvanceAfterStatement()
        {
            while (_frames.Count > 0)
            {
                var frame = _frames.Peek();
                RecordEdge(FlowPathKeys.Connector(frame.ListKey, frame.NextIndex));

                if (frame.NextIndex < frame.Statements.Count)
                {
                    ActiveStatementId = frame.Statements[frame.NextIndex].Id;
                    State = ExecutionState.Paused;
                    return;
                }

                if (frame.WhileOwner != null)
                {
                    RecordEdge(FlowPathKeys.LoopBack(frame.WhileOwner.Id));
                    ActiveStatementId = frame.WhileOwner.Id;
                    State = ExecutionState.Paused;
                    return;
                }

                if (frame.ForOwner != null)
                {
                    RecordEdge(FlowPathKeys.LoopBack(frame.ForOwner.Id));
                    ActiveStatementId = frame.ForOwner.Id;
                    State = ExecutionState.Paused;
                    return;
                }

                if (!string.IsNullOrEmpty(frame.ExitEdgeKey))
                {
                    RecordEdge(frame.ExitEdgeKey);
                }

                _frames.Pop();
            }

            ActiveStatementId = null;
            State = ExecutionState.Completed;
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
