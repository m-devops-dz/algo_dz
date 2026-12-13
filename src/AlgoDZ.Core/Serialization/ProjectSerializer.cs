using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using AlgoDZ.Core.Ast;

namespace AlgoDZ.Core.Serialization
{
    public static class ProjectSerializer
    {
        public static string Serialize(AlgorithmDocument doc)
        {
            var root = new Dictionary<string, object>
            {
                ["version"] = 1,
                ["name"] = doc.Name ?? "test1",
                ["mode"] = doc.Mode.ToString(),
                ["constants"] = doc.Constants.Select(c => new Dictionary<string, object>
                {
                    ["id"] = c.Id,
                    ["name"] = c.Name,
                    ["type"] = c.Type.ToString(),
                    ["rawValue"] = c.RawValue
                }).ToList(),
                ["variables"] = doc.Variables.Select(v => new Dictionary<string, object>
                {
                    ["id"] = v.Id,
                    ["name"] = v.Name,
                    ["type"] = v.Type.ToString()
                }).ToList(),
                ["statements"] = doc.Statements.Select(SerializeStatement).ToList()
            };

            var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            string raw = js.Serialize(root);
            return PrettyPrintJson(raw);
        }

        public static AlgorithmDocument Deserialize(string json)
        {
            var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var root = js.Deserialize<Dictionary<string, object>>(json);
            if (root == null) throw new InvalidDataException("Invalid .algdz file.");

            var doc = new AlgorithmDocument
            {
                Name = GetString(root, "name", "test1"),
                Mode = Enum.TryParse(GetString(root, "mode", "Textual"), true, out ProjectMode mode) ? mode : ProjectMode.Textual
            };

            if (root.TryGetValue("constants", out var constObj) && constObj is System.Collections.ArrayList constList)
            {
                foreach (Dictionary<string, object> item in constList)
                {
                    doc.Constants.Add(new ConstantDeclaration
                    {
                        Id = GetString(item, "id", Guid.NewGuid().ToString("N")),
                        Name = GetString(item, "name", ""),
                        Type = Enum.TryParse(GetString(item, "type", "Real"), true, out DataType ct) ? ct : DataType.Real,
                        RawValue = GetString(item, "rawValue", "0")
                    });
                }
            }

            if (root.TryGetValue("variables", out var varObj) && varObj is System.Collections.ArrayList varList)
            {
                foreach (Dictionary<string, object> item in varList)
                {
                    doc.Variables.Add(new VariableDeclaration
                    {
                        Id = GetString(item, "id", Guid.NewGuid().ToString("N")),
                        Name = GetString(item, "name", ""),
                        Type = Enum.TryParse(GetString(item, "type", "Integer"), true, out DataType vt) ? vt : DataType.Integer
                    });
                }
            }

            if (root.TryGetValue("statements", out var stmtsObj) && stmtsObj is System.Collections.ArrayList stmtsList)
            {
                doc.Statements = DeserializeStatements(stmtsList);
            }

            return doc;
        }

        public static void SaveToFile(string path, AlgorithmDocument doc)
        {
            File.WriteAllText(path, Serialize(doc), new UTF8Encoding(false));
        }

        public static AlgorithmDocument LoadFromFile(string path)
        {
            return Deserialize(File.ReadAllText(path, Encoding.UTF8));
        }

        private static Dictionary<string, object> SerializeStatement(StatementNode stmt)
        {
            var dict = new Dictionary<string, object>
            {
                ["id"] = stmt.Id,
                ["kind"] = stmt.Kind.ToString()
            };

            switch (stmt)
            {
                case ReadStatement r:
                    dict["variableName"] = r.VariableName;
                    break;
                case WriteStatement w:
                    dict["expressions"] = w.Expressions;
                    dict["addNewLine"] = w.AddNewLine;
                    break;
                case AssignStatement a:
                    dict["variableName"] = a.VariableName;
                    dict["expression"] = a.Expression;
                    break;
                case IfStatement ifs:
                    dict["condition"] = ifs.Condition;
                    dict["hasElse"] = ifs.HasElse;
                    dict["thenBranch"] = ifs.ThenBranch.Select(SerializeStatement).ToList();
                    dict["elseBranch"] = ifs.ElseBranch.Select(SerializeStatement).ToList();
                    break;
                case ForStatement fors:
                    dict["variableName"] = fors.VariableName;
                    dict["startExpression"] = fors.StartExpression;
                    dict["endExpression"] = fors.EndExpression;
                    dict["stepExpression"] = fors.StepExpression;
                    dict["body"] = fors.Body.Select(SerializeStatement).ToList();
                    break;
                case WhileStatement whiles:
                    dict["condition"] = whiles.Condition;
                    dict["body"] = whiles.Body.Select(SerializeStatement).ToList();
                    break;
                case CommentStatement c:
                    dict["text"] = c.Text;
                    break;
            }
            return dict;
        }

        private static List<StatementNode> DeserializeStatements(System.Collections.ArrayList list)
        {
            var result = new List<StatementNode>();
            if (list == null) return result;
            foreach (Dictionary<string, object> item in list)
            {
                string id = GetString(item, "id", Guid.NewGuid().ToString("N"));
                string kindStr = GetString(item, "kind", "");
                if (!Enum.TryParse(kindStr, true, out StatementKind kind)) continue;

                switch (kind)
                {
                    case StatementKind.Read:
                        result.Add(new ReadStatement { Id = id, VariableName = GetString(item, "variableName", "") });
                        break;
                    case StatementKind.Write:
                        var exprs = new List<string>();
                        if (item.TryGetValue("expressions", out var eo) && eo is System.Collections.ArrayList el)
                        {
                            foreach (var e in el) exprs.Add(e?.ToString() ?? "");
                        }
                        bool addNewLine = !item.TryGetValue("addNewLine", out var anl) || !(anl is bool anlb) || anlb;
                        result.Add(new WriteStatement { Id = id, Expressions = exprs, AddNewLine = addNewLine });
                        break;
                    case StatementKind.Assign:
                        result.Add(new AssignStatement
                        {
                            Id = id,
                            VariableName = GetString(item, "variableName", ""),
                            Expression = GetString(item, "expression", "")
                        });
                        break;
                    case StatementKind.If:
                        var ifs = new IfStatement
                        {
                            Id = id,
                            Condition = GetString(item, "condition", ""),
                            HasElse = item.TryGetValue("hasElse", out var he) && he is bool hb && hb
                        };
                        if (item.TryGetValue("thenBranch", out var tb) && tb is System.Collections.ArrayList tbl)
                            ifs.ThenBranch = DeserializeStatements(tbl);
                        if (item.TryGetValue("elseBranch", out var eb) && eb is System.Collections.ArrayList ebl)
                            ifs.ElseBranch = DeserializeStatements(ebl);
                        result.Add(ifs);
                        break;
                    case StatementKind.For:
                        var fors = new ForStatement
                        {
                            Id = id,
                            VariableName = GetString(item, "variableName", "i"),
                            StartExpression = GetString(item, "startExpression", "1"),
                            EndExpression = GetString(item, "endExpression", "10"),
                            StepExpression = GetString(item, "stepExpression", "")
                        };
                        if (item.TryGetValue("body", out var fb) && fb is System.Collections.ArrayList fbl)
                            fors.Body = DeserializeStatements(fbl);
                        result.Add(fors);
                        break;
                    case StatementKind.While:
                        var whiles = new WhileStatement
                        {
                            Id = id,
                            Condition = GetString(item, "condition", "")
                        };
                        if (item.TryGetValue("body", out var wb) && wb is System.Collections.ArrayList wbl)
                            whiles.Body = DeserializeStatements(wbl);
                        result.Add(whiles);
                        break;
                    case StatementKind.Comment:
                        result.Add(new CommentStatement { Id = id, Text = GetString(item, "text", "") });
                        break;
                }
            }
            return result;
        }

        private static string GetString(Dictionary<string, object> dict, string key, string fallback)
        {
            return dict.TryGetValue(key, out var val) && val != null ? val.ToString() : fallback;
        }

        private static string PrettyPrintJson(string json)
        {
            var sb = new StringBuilder();
            int indent = 0;
            bool inQuotes = false;
            for (int i = 0; i < json.Length; i++)
            {
                char ch = json[i];
                if (ch == '"' && (i == 0 || json[i - 1] != '\\'))
                    inQuotes = !inQuotes;

                if (!inQuotes)
                {
                    if (ch == '{' || ch == '[')
                    {
                        sb.Append(ch);
                        sb.AppendLine();
                        indent++;
                        sb.Append(new string(' ', indent * 2));
                        continue;
                    }
                    if (ch == '}' || ch == ']')
                    {
                        sb.AppendLine();
                        indent = Math.Max(0, indent - 1);
                        sb.Append(new string(' ', indent * 2));
                        sb.Append(ch);
                        continue;
                    }
                    if (ch == ',')
                    {
                        sb.Append(ch);
                        sb.AppendLine();
                        sb.Append(new string(' ', indent * 2));
                        continue;
                    }
                    if (ch == ':')
                    {
                        sb.Append(": ");
                        continue;
                    }
                }
                sb.Append(ch);
            }
            return sb.ToString();
        }
    }
}
