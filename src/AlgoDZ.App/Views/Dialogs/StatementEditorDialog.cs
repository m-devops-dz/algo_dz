using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AlgoDZ.App.Localization;
using AlgoDZ.Core.Ast;
using AlgoDZ.Core.Syntax;

namespace AlgoDZ.App.Views.Dialogs
{
    public sealed class StatementEditorDialog : Window
    {
        private readonly StatementNode _statement;
        private readonly List<string> _availableVars;
        private readonly KeywordLanguage _kwLang;
        private TextBox _activeExprBox;

        // Controls depending on statement type
        private ComboBox _varCombo;
        private TextBox _exprBox;
        private CheckBox _hasElseCheck;
        private TextBox _startBox;
        private TextBox _endBox;
        private TextBox _stepBox;
        private TextBox _commentBox;
        private ObservableCollection<string> _writeItems;
        private ListBox _writeListBox;
        private TextBox _writeInputBox;
        private CheckBox _addNewLineCheck;
        private int _editingWriteIndex = -1;

        public StatementEditorDialog(StatementNode statement, IEnumerable<string> availableVars, KeywordLanguage kwLang, bool allowFreeVarNames)
        {
            _statement = statement;
            _availableVars = (availableVars ?? Enumerable.Empty<string>()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            _kwLang = kwLang;

            var loc = LocalizationService.Instance;
            Title = GetDialogTitle(statement.Kind, loc);
            Width = 580;
            SizeToContent = SizeToContent.Height;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ResizeMode = ResizeMode.NoResize;
            FlowDirection = loc.FlowDirection;
            Background = new SolidColorBrush(Color.FromRgb(246, 248, 250));

            var root = new StackPanel { Margin = new Thickness(16) };

            switch (statement)
            {
                case ReadStatement r:
                    BuildReadUi(root, r, loc, allowFreeVarNames);
                    break;
                case WriteStatement w:
                    BuildWriteUi(root, w, loc);
                    break;
                case AssignStatement a:
                    BuildAssignUi(root, a, loc, allowFreeVarNames);
                    break;
                case IfStatement ifs:
                    BuildIfUi(root, ifs, loc);
                    break;
                case ForStatement fors:
                    BuildForUi(root, fors, loc, allowFreeVarNames);
                    break;
                case WhileStatement whiles:
                    BuildWhileUi(root, whiles, loc);
                    break;
                case CommentStatement c:
                    BuildCommentUi(root, c, loc);
                    break;
            }

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 14, 0, 0)
            };

            var okBtn = new Button
            {
                Content = loc["BtnOk"],
                Width = 96,
                Height = 32,
                IsDefault = true,
                Background = new SolidColorBrush(Color.FromRgb(30, 90, 168)),
                Foreground = Brushes.White,
                Margin = new Thickness(4, 0, 4, 0)
            };
            okBtn.Click += (s, e) =>
            {
                if (ApplyChanges()) DialogResult = true;
            };

            var cancelBtn = new Button
            {
                Content = loc["BtnCancel"],
                Width = 96,
                Height = 32,
                IsCancel = true,
                Margin = new Thickness(4, 0, 4, 0)
            };

            buttons.Children.Add(okBtn);
            buttons.Children.Add(cancelBtn);
            root.Children.Add(buttons);

            Content = root;
        }

        private static string GetDialogTitle(StatementKind kind, LocalizationService loc)
        {
            switch (kind)
            {
                case StatementKind.Read: return loc["InsRead"];
                case StatementKind.Write: return loc["InsWrite"];
                case StatementKind.Assign: return loc["InsAssign"];
                case StatementKind.If: return loc["InsIf"];
                case StatementKind.For: return loc["InsFor"];
                case StatementKind.While: return loc["InsWhile"];
                default: return loc["InsComment"];
            }
        }

        private ComboBox CreateVariablePicker(string currentValue, bool allowFree)
        {
            var cb = new ComboBox
            {
                IsEditable = allowFree || _availableVars.Count == 0,
                FontSize = 14,
                Padding = new Thickness(6, 4, 6, 4),
                FlowDirection = FlowDirection.LeftToRight,
                Margin = new Thickness(0, 0, 0, 10)
            };
            foreach (var v in _availableVars) cb.Items.Add(v);
            if (!string.IsNullOrWhiteSpace(currentValue))
            {
                cb.Text = currentValue;
                cb.SelectedItem = _availableVars.FirstOrDefault(v => v.Equals(currentValue, StringComparison.OrdinalIgnoreCase));
            }
            else if (_availableVars.Count > 0)
            {
                cb.SelectedIndex = 0;
            }
            return cb;
        }

        private TextBox CreateExprBox(string text)
        {
            var tb = new TextBox
            {
                Text = text ?? string.Empty,
                FontSize = 14,
                FontFamily = new FontFamily("Consolas"),
                Padding = new Thickness(6, 5, 6, 5),
                FlowDirection = FlowDirection.LeftToRight,
                Margin = new Thickness(0, 0, 0, 8)
            };
            tb.GotFocus += (s, e) => _activeExprBox = tb;
            if (_activeExprBox == null) _activeExprBox = tb;
            return tb;
        }

        private UIElement CreateQuickInsertBar(bool includeLogic, LocalizationService loc)
        {
            var container = new Border
            {
                Background = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(210, 218, 226)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(8),
                Margin = new Thickness(0, 4, 0, 6)
            };

            var stack = new StackPanel();
            stack.Children.Add(new TextBlock
            {
                Text = loc["QuickOpsHint"],
                FontSize = 11,
                Foreground = Brushes.DimGray,
                Margin = new Thickness(0, 0, 0, 6)
            });

            // Variable chips
            if (_availableVars.Count > 0)
            {
                var varWrap = new WrapPanel { FlowDirection = FlowDirection.LeftToRight, Margin = new Thickness(0, 0, 0, 6) };
                foreach (var v in _availableVars)
                {
                    var chip = CreateChipButton(v, Color.FromRgb(227, 242, 253), Color.FromRgb(13, 71, 161), () => InsertIntoActiveBox(v));
                    varWrap.Children.Add(chip);
                }
                stack.Children.Add(varWrap);
            }

            // Operator chips
            var kw = KeywordSet.Get(_kwLang);
            var ops = new List<string> { "+", "-", "*", "/", "div", "mod", "^", "(", ")", "abs()", "sqrt()" };
            if (includeLogic)
            {
                ops.AddRange(new[] { "=", "<>", "<", ">", "<=", ">=", kw.And, kw.Or, kw.Not });
            }

            var opWrap = new WrapPanel { FlowDirection = FlowDirection.LeftToRight };
            foreach (var op in ops)
            {
                string insertText = (op == "abs()" || op == "sqrt()") ? op : $" {op} ";
                if (op == "(" || op == ")") insertText = op;
                var chip = CreateChipButton(op, Color.FromRgb(241, 243, 245), Color.FromRgb(33, 37, 41), () => InsertIntoActiveBox(insertText));
                opWrap.Children.Add(chip);
            }
            stack.Children.Add(opWrap);

            container.Child = stack;
            return container;
        }

        private static Button CreateChipButton(string label, Color bg, Color fg, Action onClick)
        {
            var btn = new Button
            {
                Content = label,
                FontFamily = new FontFamily("Consolas"),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(7, 2, 7, 2),
                Margin = new Thickness(2),
                Background = new SolidColorBrush(bg),
                Foreground = new SolidColorBrush(fg),
                BorderBrush = new SolidColorBrush(Color.FromRgb(190, 200, 212)),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            btn.Click += (s, e) => onClick();
            return btn;
        }

        private void InsertIntoActiveBox(string snippet)
        {
            if (_activeExprBox == null) return;
            int caret = _activeExprBox.CaretIndex;
            string current = _activeExprBox.Text ?? string.Empty;
            _activeExprBox.Text = current.Insert(caret, snippet);
            int nextCaret = snippet.EndsWith("()") ? caret + snippet.Length - 1 : caret + snippet.Length;
            _activeExprBox.CaretIndex = Math.Min(nextCaret, _activeExprBox.Text.Length);
            _activeExprBox.Focus();
        }

        private void BuildReadUi(StackPanel root, ReadStatement r, LocalizationService loc, bool allowFree)
        {
            root.Children.Add(new TextBlock { Text = loc["LblVarName"], FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
            _varCombo = CreateVariablePicker(r.VariableName, allowFree);
            root.Children.Add(_varCombo);
        }

        private void BuildAssignUi(StackPanel root, AssignStatement a, LocalizationService loc, bool allowFree)
        {
            var assignGrid = new Grid
            {
                FlowDirection = FlowDirection.LeftToRight,
                Margin = new Thickness(0, 0, 0, 8)
            };
            assignGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(135) });
            assignGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            assignGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            assignGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            assignGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var varLbl = new TextBlock
            {
                Text = loc["LblVarName"],
                FontWeight = FontWeights.SemiBold,
                FlowDirection = loc.FlowDirection,
                Margin = new Thickness(0, 0, 0, 4)
            };
            Grid.SetRow(varLbl, 0);
            Grid.SetColumn(varLbl, 0);
            assignGrid.Children.Add(varLbl);

            var exprLbl = new TextBlock
            {
                Text = loc["LblExpression"],
                FontWeight = FontWeights.SemiBold,
                FlowDirection = loc.FlowDirection,
                Margin = new Thickness(0, 0, 0, 4)
            };
            Grid.SetRow(exprLbl, 0);
            Grid.SetColumn(exprLbl, 2);
            assignGrid.Children.Add(exprLbl);

            _varCombo = CreateVariablePicker(a.VariableName, allowFree);
            _varCombo.Margin = new Thickness(0);
            _varCombo.VerticalContentAlignment = VerticalAlignment.Center;
            Grid.SetRow(_varCombo, 1);
            Grid.SetColumn(_varCombo, 0);
            assignGrid.Children.Add(_varCombo);

            var arrowLbl = new TextBlock
            {
                Text = "←",
                FontFamily = new FontFamily("Consolas"),
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(30, 90, 168)),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(10, 0, 10, 0)
            };
            Grid.SetRow(arrowLbl, 1);
            Grid.SetColumn(arrowLbl, 1);
            assignGrid.Children.Add(arrowLbl);

            _exprBox = CreateExprBox(a.Expression);
            _exprBox.Margin = new Thickness(0);
            _exprBox.VerticalContentAlignment = VerticalAlignment.Center;
            Grid.SetRow(_exprBox, 1);
            Grid.SetColumn(_exprBox, 2);
            assignGrid.Children.Add(_exprBox);

            root.Children.Add(assignGrid);
            root.Children.Add(CreateQuickInsertBar(includeLogic: true, loc));
        }

        private void BuildIfUi(StackPanel root, IfStatement ifs, LocalizationService loc)
        {
            root.Children.Add(new TextBlock { Text = loc["LblCondition"], FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
            _exprBox = CreateExprBox(ifs.Condition);
            root.Children.Add(_exprBox);
            root.Children.Add(CreateQuickInsertBar(includeLogic: true, loc));

            _hasElseCheck = new CheckBox
            {
                Content = loc["LblHasElse"],
                IsChecked = ifs.HasElse,
                Margin = new Thickness(0, 8, 0, 0),
                FontSize = 13
            };
            root.Children.Add(_hasElseCheck);
        }

        private void BuildWhileUi(StackPanel root, WhileStatement whiles, LocalizationService loc)
        {
            root.Children.Add(new TextBlock { Text = loc["LblCondition"], FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
            _exprBox = CreateExprBox(whiles.Condition);
            root.Children.Add(_exprBox);
            root.Children.Add(CreateQuickInsertBar(includeLogic: true, loc));
        }

        private void BuildForUi(StackPanel root, ForStatement fors, LocalizationService loc, bool allowFree)
        {
            root.Children.Add(new TextBlock { Text = loc["LblVarName"], FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
            _varCombo = CreateVariablePicker(fors.VariableName, allowFree);
            root.Children.Add(_varCombo);

            var grid = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition());

            var p1 = new StackPanel { Margin = new Thickness(0, 0, 6, 0) };
            p1.Children.Add(new TextBlock { Text = loc["LblStartVal"], FontSize = 12, Margin = new Thickness(0, 0, 0, 3) });
            _startBox = CreateExprBox(fors.StartExpression);
            p1.Children.Add(_startBox);
            Grid.SetColumn(p1, 0);
            grid.Children.Add(p1);

            var p2 = new StackPanel { Margin = new Thickness(3, 0, 3, 0) };
            p2.Children.Add(new TextBlock { Text = loc["LblEndVal"], FontSize = 12, Margin = new Thickness(0, 0, 0, 3) });
            _endBox = CreateExprBox(fors.EndExpression);
            p2.Children.Add(_endBox);
            Grid.SetColumn(p2, 1);
            grid.Children.Add(p2);

            var p3 = new StackPanel { Margin = new Thickness(6, 0, 0, 0) };
            p3.Children.Add(new TextBlock { Text = loc["LblStepVal"], FontSize = 12, Margin = new Thickness(0, 0, 0, 3) });
            _stepBox = CreateExprBox(fors.StepExpression);
            p3.Children.Add(_stepBox);
            Grid.SetColumn(p3, 2);
            grid.Children.Add(p3);

            root.Children.Add(grid);
            root.Children.Add(CreateQuickInsertBar(includeLogic: false, loc));
        }

        private void BuildWriteUi(StackPanel root, WriteStatement w, LocalizationService loc)
        {
            root.Children.Add(new TextBlock { Text = loc["LblWriteItems"], FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6), TextWrapping = TextWrapping.Wrap });

            _writeItems = new ObservableCollection<string>(w.Expressions ?? new List<string>());
            _writeListBox = new ListBox
            {
                ItemsSource = _writeItems,
                Height = 95,
                FontFamily = new FontFamily("Consolas"),
                FontSize = 13,
                FlowDirection = FlowDirection.LeftToRight,
                Margin = new Thickness(0, 0, 0, 8)
            };
            root.Children.Add(_writeListBox);

            var inputRow = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            var delBtn = new Button
            {
                Content = loc["BtnRemoveItem"],
                Padding = new Thickness(8, 4, 8, 4),
                Margin = new Thickness(4, 0, 0, 0),
                Background = new SolidColorBrush(Color.FromRgb(255, 235, 238)),
                Foreground = new SolidColorBrush(Color.FromRgb(183, 28, 28)),
                IsEnabled = false
            };
            delBtn.Click += (s, e) =>
            {
                if (_writeListBox.SelectedIndex >= 0)
                {
                    _writeItems.RemoveAt(_writeListBox.SelectedIndex);
                    _editingWriteIndex = -1;
                    _writeInputBox.Clear();
                }
            };

            var updateBtn = new Button
            {
                Content = loc["BtnUpdateItem"],
                Padding = new Thickness(8, 4, 8, 4),
                Margin = new Thickness(4, 0, 0, 0),
                Background = new SolidColorBrush(Color.FromRgb(227, 242, 253)),
                Foreground = new SolidColorBrush(Color.FromRgb(13, 71, 161)),
                IsEnabled = false
            };
            Action commitEdit = () =>
            {
                if (_editingWriteIndex >= 0 && _editingWriteIndex < _writeItems.Count)
                {
                    string edited = _writeInputBox.Text.Trim();
                    if (!string.IsNullOrEmpty(edited))
                    {
                        _writeItems[_editingWriteIndex] = edited;
                    }
                    _writeListBox.SelectedIndex = -1;
                    _editingWriteIndex = -1;
                    _writeInputBox.Clear();
                }
            };
            updateBtn.Click += (s, e) => commitEdit();

            _writeListBox.SelectionChanged += (s, e) =>
            {
                int idx = _writeListBox.SelectedIndex;
                bool hasSel = idx >= 0 && idx < _writeItems.Count;
                delBtn.IsEnabled = hasSel;
                updateBtn.IsEnabled = hasSel;
                if (hasSel)
                {
                    _editingWriteIndex = idx;
                    _writeInputBox.Text = _writeItems[idx];
                    _writeInputBox.CaretIndex = _writeInputBox.Text.Length;
                }
                else
                {
                    _editingWriteIndex = -1;
                }
            };
            _writeListBox.KeyDown += (s, e) =>
            {
                if (e.Key == System.Windows.Input.Key.Delete && _writeListBox.SelectedIndex >= 0)
                {
                    _writeItems.RemoveAt(_writeListBox.SelectedIndex);
                    _editingWriteIndex = -1;
                    _writeInputBox.Clear();
                    e.Handled = true;
                }
            };
            DockPanel.SetDock(delBtn, Dock.Right);
            inputRow.Children.Add(delBtn);

            DockPanel.SetDock(updateBtn, Dock.Right);
            inputRow.Children.Add(updateBtn);

            var addTextBtn = new Button { Content = loc["BtnAddText"], Padding = new Thickness(8, 4, 8, 4), Margin = new Thickness(4, 0, 0, 0) };
            addTextBtn.Click += (s, e) =>
            {
                string t = _writeInputBox.Text;
                if (!string.IsNullOrEmpty(t))
                {
                    if (!(t.StartsWith("\"") && t.EndsWith("\""))) t = $"\"{t}\"";
                    _writeItems.Add(t);
                    _writeListBox.SelectedIndex = -1;
                    _editingWriteIndex = -1;
                    _writeInputBox.Clear();
                }
            };
            DockPanel.SetDock(addTextBtn, Dock.Right);
            inputRow.Children.Add(addTextBtn);

            var addExprBtn = new Button { Content = loc["BtnAddExpr"], Padding = new Thickness(8, 4, 8, 4), Margin = new Thickness(4, 0, 0, 0) };
            addExprBtn.Click += (s, e) =>
            {
                string t = _writeInputBox.Text.Trim();
                if (!string.IsNullOrEmpty(t))
                {
                    _writeItems.Add(t);
                    _writeListBox.SelectedIndex = -1;
                    _editingWriteIndex = -1;
                    _writeInputBox.Clear();
                }
            };
            DockPanel.SetDock(addExprBtn, Dock.Right);
            inputRow.Children.Add(addExprBtn);

            _writeInputBox = CreateExprBox("");
            _writeInputBox.Margin = new Thickness(0);
            _writeInputBox.KeyDown += (s, e) =>
            {
                if (e.Key == System.Windows.Input.Key.Enter && _editingWriteIndex >= 0)
                {
                    commitEdit();
                    e.Handled = true;
                }
            };
            inputRow.Children.Add(_writeInputBox);

            root.Children.Add(inputRow);
            root.Children.Add(CreateQuickInsertBar(includeLogic: false, loc));

            _addNewLineCheck = new CheckBox
            {
                Content = loc["LblAddNewLine"],
                IsChecked = w.AddNewLine,
                Margin = new Thickness(0, 8, 0, 0),
                FontSize = 13
            };
            root.Children.Add(_addNewLineCheck);
        }

        private void BuildCommentUi(StackPanel root, CommentStatement c, LocalizationService loc)
        {
            root.Children.Add(new TextBlock { Text = loc["LblComment"], FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
            _commentBox = new TextBox
            {
                Text = c.Text,
                FontSize = 14,
                Padding = new Thickness(6, 5, 6, 5)
            };
            root.Children.Add(_commentBox);
        }

        private bool ValidateVariableName(string name)
        {
            var validation = IdentifierValidator.Validate(name);
            if (!validation.IsValid)
            {
                var loc = LocalizationService.Instance;
                string msg = loc.FormatMessage(validation.MessageKey, validation.FallbackMessage, validation.Args);
                MessageBox.Show(this, msg, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
                _varCombo?.Focus();
                return false;
            }
            return true;
        }

        private bool ApplyChanges()
        {
            switch (_statement)
            {
                case ReadStatement r:
                    string rv = _varCombo.Text.Trim();
                    if (!ValidateVariableName(rv)) return false;
                    r.VariableName = rv;
                    return true;

                case AssignStatement a:
                    string av = _varCombo.Text.Trim();
                    string ae = _exprBox.Text.Trim();
                    if (!ValidateVariableName(av)) return false;
                    if (string.IsNullOrEmpty(ae)) return false;
                    a.VariableName = av;
                    a.Expression = ae;
                    return true;

                case IfStatement ifs:
                    string ic = _exprBox.Text.Trim();
                    if (string.IsNullOrEmpty(ic)) return false;
                    ifs.Condition = ic;
                    ifs.HasElse = _hasElseCheck.IsChecked == true;
                    return true;

                case WhileStatement whiles:
                    string wc = _exprBox.Text.Trim();
                    if (string.IsNullOrEmpty(wc)) return false;
                    whiles.Condition = wc;
                    return true;

                case ForStatement fors:
                    string fv = _varCombo.Text.Trim();
                    if (!ValidateVariableName(fv)) return false;
                    if (string.IsNullOrWhiteSpace(_startBox.Text) || string.IsNullOrWhiteSpace(_endBox.Text))
                        return false;
                    fors.VariableName = fv;
                    fors.StartExpression = _startBox.Text.Trim();
                    fors.EndExpression = _endBox.Text.Trim();
                    fors.StepExpression = _stepBox.Text.Trim();
                    return true;

                case WriteStatement w:
                    if (!string.IsNullOrWhiteSpace(_writeInputBox.Text))
                    {
                        string pending = _writeInputBox.Text.Trim();
                        if (_editingWriteIndex >= 0 && _editingWriteIndex < _writeItems.Count)
                            _writeItems[_editingWriteIndex] = pending;
                        else
                            _writeItems.Add(pending);
                    }
                    if (_writeItems.Count == 0) return false;
                    w.Expressions = _writeItems.ToList();
                    w.AddNewLine = _addNewLineCheck.IsChecked == true;
                    return true;

                case CommentStatement c:
                    c.Text = _commentBox.Text.Trim();
                    return true;
            }
            return true;
        }
    }
}
