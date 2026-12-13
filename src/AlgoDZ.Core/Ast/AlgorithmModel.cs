using System;
using System.Collections.Generic;
using System.Linq;

namespace AlgoDZ.Core.Ast
{
    public enum ProjectMode
    {
        Flowchart,
        Textual
    }

    public enum KeywordLanguage
    {
        English,
        French
    }

    public enum AssignmentOperator
    {
        Equals,      // =
        Arrow,       // ←
        ColonEquals  // :=
    }

    public enum DataType
    {
        Integer,
        Real,
        String,
        Char,
        Boolean,
        Unknown
    }

    public sealed class VariableDeclaration
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Name { get; set; } = string.Empty;
        public DataType Type { get; set; } = DataType.Integer;

        public VariableDeclaration Clone() => new VariableDeclaration
        {
            Id = Id,
            Name = Name,
            Type = Type
        };
    }

    public sealed class ConstantDeclaration
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Name { get; set; } = string.Empty;
        public DataType Type { get; set; } = DataType.Real;
        public string RawValue { get; set; } = "0";

        public ConstantDeclaration Clone() => new ConstantDeclaration
        {
            Id = Id,
            Name = Name,
            Type = Type,
            RawValue = RawValue
        };
    }

    public enum StatementKind
    {
        Read,
        Write,
        Assign,
        If,
        For,
        While,
        Comment
    }

    public abstract class StatementNode
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public abstract StatementKind Kind { get; }
        public abstract StatementNode Clone();
    }

    public sealed class ReadStatement : StatementNode
    {
        public override StatementKind Kind => StatementKind.Read;
        public string VariableName { get; set; } = string.Empty;

        public override StatementNode Clone() => new ReadStatement
        {
            Id = Guid.NewGuid().ToString("N"),
            VariableName = VariableName
        };
    }

    public sealed class WriteStatement : StatementNode
    {
        public override StatementKind Kind => StatementKind.Write;
        public List<string> Expressions { get; set; } = new List<string>();
        public bool AddNewLine { get; set; } = true;

        public override StatementNode Clone() => new WriteStatement
        {
            Id = Guid.NewGuid().ToString("N"),
            Expressions = new List<string>(Expressions),
            AddNewLine = AddNewLine
        };
    }

    public sealed class AssignStatement : StatementNode
    {
        public override StatementKind Kind => StatementKind.Assign;
        public string VariableName { get; set; } = string.Empty;
        public string Expression { get; set; } = string.Empty;

        public override StatementNode Clone() => new AssignStatement
        {
            Id = Guid.NewGuid().ToString("N"),
            VariableName = VariableName,
            Expression = Expression
        };
    }

    public sealed class IfStatement : StatementNode
    {
        public override StatementKind Kind => StatementKind.If;
        public string Condition { get; set; } = string.Empty;
        public bool HasElse { get; set; }
        public List<StatementNode> ThenBranch { get; set; } = new List<StatementNode>();
        public List<StatementNode> ElseBranch { get; set; } = new List<StatementNode>();

        public override StatementNode Clone() => new IfStatement
        {
            Id = Guid.NewGuid().ToString("N"),
            Condition = Condition,
            HasElse = HasElse,
            ThenBranch = ThenBranch.Select(s => s.Clone()).ToList(),
            ElseBranch = ElseBranch.Select(s => s.Clone()).ToList()
        };
    }

    public sealed class ForStatement : StatementNode
    {
        public override StatementKind Kind => StatementKind.For;
        public string VariableName { get; set; } = "i";
        public string StartExpression { get; set; } = "1";
        public string EndExpression { get; set; } = "10";
        public string StepExpression { get; set; } = string.Empty;
        public List<StatementNode> Body { get; set; } = new List<StatementNode>();

        public override StatementNode Clone() => new ForStatement
        {
            Id = Guid.NewGuid().ToString("N"),
            VariableName = VariableName,
            StartExpression = StartExpression,
            EndExpression = EndExpression,
            StepExpression = StepExpression,
            Body = Body.Select(s => s.Clone()).ToList()
        };
    }

    public sealed class WhileStatement : StatementNode
    {
        public override StatementKind Kind => StatementKind.While;
        public string Condition { get; set; } = string.Empty;
        public List<StatementNode> Body { get; set; } = new List<StatementNode>();

        public override StatementNode Clone() => new WhileStatement
        {
            Id = Guid.NewGuid().ToString("N"),
            Condition = Condition,
            Body = Body.Select(s => s.Clone()).ToList()
        };
    }

    public sealed class CommentStatement : StatementNode
    {
        public override StatementKind Kind => StatementKind.Comment;
        public string Text { get; set; } = string.Empty;

        public override StatementNode Clone() => new CommentStatement
        {
            Id = Guid.NewGuid().ToString("N"),
            Text = Text
        };
    }

    public sealed class AlgorithmDocument
    {
        public string Name { get; set; } = "test1";
        public ProjectMode Mode { get; set; } = ProjectMode.Textual;
        public List<ConstantDeclaration> Constants { get; set; } = new List<ConstantDeclaration>();
        public List<VariableDeclaration> Variables { get; set; } = new List<VariableDeclaration>();
        public List<StatementNode> Statements { get; set; } = new List<StatementNode>();

        public AlgorithmDocument Clone()
        {
            return new AlgorithmDocument
            {
                Name = Name,
                Mode = Mode,
                Constants = Constants.Select(c => c.Clone()).ToList(),
                Variables = Variables.Select(v => v.Clone()).ToList(),
                Statements = Statements.Select(s => s.Clone()).ToList()
            };
        }

        public StatementNode FindStatementById(string id)
        {
            return FindInList(Statements, id);
        }

        private static StatementNode FindInList(List<StatementNode> list, string id)
        {
            if (list == null || string.IsNullOrEmpty(id)) return null;
            foreach (var stmt in list)
            {
                if (stmt.Id == id) return stmt;
                if (stmt is IfStatement ifs)
                {
                    var found = FindInList(ifs.ThenBranch, id) ?? FindInList(ifs.ElseBranch, id);
                    if (found != null) return found;
                }
                else if (stmt is ForStatement fors)
                {
                    var found = FindInList(fors.Body, id);
                    if (found != null) return found;
                }
                else if (stmt is WhileStatement whiles)
                {
                    var found = FindInList(whiles.Body, id);
                    if (found != null) return found;
                }
            }
            return null;
        }

        public bool RemoveStatementById(string id)
        {
            return RemoveInList(Statements, id);
        }

        private static bool RemoveInList(List<StatementNode> list, string id)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Id == id)
                {
                    list.RemoveAt(i);
                    return true;
                }
                if (list[i] is IfStatement ifs)
                {
                    if (RemoveInList(ifs.ThenBranch, id) || RemoveInList(ifs.ElseBranch, id)) return true;
                }
                else if (list[i] is ForStatement fors)
                {
                    if (RemoveInList(fors.Body, id)) return true;
                }
                else if (list[i] is WhileStatement whiles)
                {
                    if (RemoveInList(whiles.Body, id)) return true;
                }
            }
            return false;
        }

        public bool TryFindParentList(string id, out List<StatementNode> parentList, out int index)
        {
            return TryFindParentList(Statements, id, out parentList, out index);
        }

        private static bool TryFindParentList(List<StatementNode> list, string id, out List<StatementNode> parentList, out int index)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Id == id)
                {
                    parentList = list;
                    index = i;
                    return true;
                }
                if (list[i] is IfStatement ifs)
                {
                    if (TryFindParentList(ifs.ThenBranch, id, out parentList, out index)) return true;
                    if (TryFindParentList(ifs.ElseBranch, id, out parentList, out index)) return true;
                }
                else if (list[i] is ForStatement fors)
                {
                    if (TryFindParentList(fors.Body, id, out parentList, out index)) return true;
                }
                else if (list[i] is WhileStatement whiles)
                {
                    if (TryFindParentList(whiles.Body, id, out parentList, out index)) return true;
                }
            }
            parentList = null;
            index = -1;
            return false;
        }

        public bool ContainsDescendant(StatementNode ancestor, string targetId)
        {
            if (ancestor == null) return false;
            if (ancestor.Id == targetId) return true;
            if (ancestor is IfStatement ifs)
            {
                return FindInList(ifs.ThenBranch, targetId) != null || FindInList(ifs.ElseBranch, targetId) != null;
            }
            if (ancestor is ForStatement fors)
            {
                return FindInList(fors.Body, targetId) != null;
            }
            if (ancestor is WhileStatement whiles)
            {
                return FindInList(whiles.Body, targetId) != null;
            }
            return false;
        }

        public static AlgorithmDocument CreateSampleTextual()
        {
            var doc = new AlgorithmDocument
            {
                Name = "test1",
                Mode = ProjectMode.Textual
            };
            doc.Variables.Add(new VariableDeclaration { Name = "a", Type = DataType.Integer });
            doc.Variables.Add(new VariableDeclaration { Name = "b", Type = DataType.Integer });
            doc.Statements.Add(new ReadStatement { VariableName = "a" });
            doc.Statements.Add(new AssignStatement { VariableName = "b", Expression = "a * a" });
            doc.Statements.Add(new WriteStatement { Expressions = new List<string> { "b" } });
            return doc;
        }

        public static AlgorithmDocument CreateSampleFlowchart()
        {
            var doc = new AlgorithmDocument
            {
                Name = "abs_value",
                Mode = ProjectMode.Flowchart
            };
            doc.Statements.Add(new ReadStatement { VariableName = "x" });
            var ifStmt = new IfStatement
            {
                Condition = "x >= 0",
                HasElse = true
            };
            ifStmt.ThenBranch.Add(new AssignStatement { VariableName = "a", Expression = "x" });
            ifStmt.ThenBranch.Add(new WriteStatement { Expressions = new List<string> { "a" } });
            ifStmt.ElseBranch.Add(new AssignStatement { VariableName = "a", Expression = "-1 * x" });
            ifStmt.ElseBranch.Add(new WriteStatement { Expressions = new List<string> { "a" } });
            doc.Statements.Add(ifStmt);
            return doc;
        }
    }
}
