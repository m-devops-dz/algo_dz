using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using AlgoDZ.App.Localization;
using AlgoDZ.App.Views.Dialogs;
using AlgoDZ.Core.Ast;
using AlgoDZ.Core.Diagnostics;
using AlgoDZ.Core.Syntax;

namespace AlgoDZ.App.Views.TextualEditor
{
    public sealed class TextualEditorControl : UserControl
    {
        public const string DragNewStatementFormat = "AlgoDZ_NewStatementKind";
        public const string DragMoveStatementFormat = "AlgoDZ_MoveStatementId";

        private AlgorithmDocument _document;
        private KeywordLanguage _keywordLanguage = KeywordLanguage.English;
        private AssignmentOperator _assignOp = AssignmentOperator.Equals;
        private string _selectedStatementId;
        private string _activeDebugStatementId;
        private string _errorStatementId;

        private readonly TextBox _algoNameBox;
        private readonly StackPanel _declPanel;
        private readonly StackPanel _codeLinesPanel;
        private readonly TextBox _freeTextBox;
        private readonly TabControl _modeTabs;
        private readonly TabItem _structuredTab;
        private readonly TabItem _freeTextTab;
        private readonly Button _applyFreeTextBtn;
        private readonly Button _addVarBtn;
        private readonly Button _addConstBtn;
        private readonly Button _editStmtBtn;
        private readonly Button _deleteStmtBtn;
        private readonly Button _moveUpBtn;
        private readonly Button _moveDownBtn;
        private readonly TextBlock _algoNameLbl;
        private readonly TextBlock _declHeaderLbl;

        private Point _dragStartPoint;
        private string _dragCandidateId;

        public event Action DocumentChanged;
        public event Action<List<DiagnosticMessage>> ParseDiagnosticsReported;

        public FrameworkElement PrintableVisual => _codeLinesPanel;

        public TextualEditorControl()
        {
            var loc = LocalizationService.Instance;
            Background = new SolidColorBrush(Color.FromRgb(244, 246, 249));

            var root = new DockPanel();

            // Top bar: Algorithm name + Declarations management
            var topCard = new Border
            {
                Background = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(208, 215, 222)),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(10, 8, 10, 8)
            };
            var topStack = new StackPanel();

            var headerRow = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            _algoNameLbl = new TextBlock
            {
                Text = loc["LblAlgoName"],
                VerticalAlignment = VerticalAlignment.Center,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 6, 0)
            };
            DockPanel.SetDock(_algoNameLbl, Dock.Left);
            headerRow.Children.Add(_algoNameLbl);

            _algoNameBox = new TextBox
            {
                Width = 170,
                FontFamily = new FontFamily("Consolas"),
                FontSize = 13,
                Padding = new Thickness(5, 3, 5, 3),
                FlowDirection = FlowDirection.LeftToRight,
                Margin = new Thickness(0, 0, 12, 0)
            };
            _algoNameBox.TextChanged += (s, e) =>
            {
                string trimmed = _algoNameBox.Text.Trim();
                var validation = IdentifierValidator.Validate(trimmed);
                if (!validation.IsValid)
                {
                    _algoNameBox.BorderBrush = Brushes.Crimson;
                    _algoNameBox.ToolTip = LocalizationService.Instance.FormatMessage(validation.MessageKey, validation.FallbackMessage, validation.Args);
                }
                else
                {
                    _algoNameBox.ClearValue(Border.BorderBrushProperty);
                    _algoNameBox.ToolTip = null;
                }

                if (_document != null && _document.Name != trimmed)
                {
                    _document.Name = string.IsNullOrWhiteSpace(trimmed) ? "test1" : trimmed;
                    RefreshCodeDisplay();
                    DocumentChanged?.Invoke();
                }
            };
            DockPanel.SetDock(_algoNameBox, Dock.Left);
            headerRow.Children.Add(_algoNameBox);

            _addVarBtn = CreateActionButton(loc["BtnAddVar"], Color.FromRgb(232, 244, 253), Color.FromRgb(13, 71, 161), () => AddDeclaration(false));
            _addConstBtn = CreateActionButton(loc["BtnAddConst"], Color.FromRgb(243, 232, 255), Color.FromRgb(88, 28, 135), () => AddDeclaration(true));

            var declBtns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            declBtns.Children.Add(_addVarBtn);
            declBtns.Children.Add(_addConstBtn);
            headerRow.Children.Add(declBtns);

            topStack.Children.Add(headerRow);

            // Declarations chips list
            var declRow = new DockPanel();
            _declHeaderLbl = new TextBlock
            {
                Text = loc["DeclHeader"],
                FontSize = 11,
                Foreground = Brushes.DimGray,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            };
            DockPanel.SetDock(_declHeaderLbl, Dock.Left);
            declRow.Children.Add(_declHeaderLbl);

            _declPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                FlowDirection = FlowDirection.LeftToRight
            };
            var declScroll = new ScrollViewer
            {
                Content = _declPanel,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            declRow.Children.Add(declScroll);
            topStack.Children.Add(declRow);

            topCard.Child = topStack;
            DockPanel.SetDock(topCard, Dock.Top);
            root.Children.Add(topCard);

            // Tabs: Structured Mode (Drag & Drop) vs Free Text Editor (like Algobox)
            _modeTabs = new TabControl { Margin = new Thickness(6) };

            // Structured Tab
            var structuredDock = new DockPanel();

            var stmtToolbar = new WrapPanel { Margin = new Thickness(4, 4, 4, 6) };
            _editStmtBtn = CreateActionButton(loc["BtnEditStmt"], Colors.White, Colors.Black, EditSelectedStatement);
            _deleteStmtBtn = CreateActionButton(loc["BtnDeleteStmt"], Color.FromRgb(255, 235, 238), Color.FromRgb(183, 28, 28), DeleteSelectedStatement);
            _moveUpBtn = CreateActionButton(loc["BtnMoveUp"], Colors.White, Colors.Black, () => MoveSelectedStatement(-1));
            _moveDownBtn = CreateActionButton(loc["BtnMoveDown"], Colors.White, Colors.Black, () => MoveSelectedStatement(1));
            stmtToolbar.Children.Add(_editStmtBtn);
            stmtToolbar.Children.Add(_deleteStmtBtn);
            stmtToolbar.Children.Add(_moveUpBtn);
            stmtToolbar.Children.Add(_moveDownBtn);
            DockPanel.SetDock(stmtToolbar, Dock.Top);
            structuredDock.Children.Add(stmtToolbar);

            _codeLinesPanel = new StackPanel
            {
                Background = Brushes.White,
                FlowDirection = FlowDirection.LeftToRight,
                Margin = new Thickness(4)
            };

            var codeBorder = new Border
            {
                Background = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(200, 210, 220)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Child = new ScrollViewer
                {
                    Content = _codeLinesPanel,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Auto
                }
            };
            structuredDock.Children.Add(codeBorder);

            _structuredTab = new TabItem
            {
                Header = loc["TabStructuredMode"],
                Content = structuredDock
            };

            // Free Text Tab
            var freeTextDock = new DockPanel();
            var freeTop = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4) };
            _applyFreeTextBtn = CreateActionButton(loc["BtnApplyFreeText"], Color.FromRgb(30, 90, 168), Colors.White, ApplyFreeTextCode);
            freeTop.Children.Add(_applyFreeTextBtn);
            DockPanel.SetDock(freeTop, Dock.Top);
            freeTextDock.Children.Add(freeTop);

            _freeTextBox = new TextBox
            {
                AcceptsReturn = true,
                AcceptsTab = true,
                FontFamily = new FontFamily("Consolas"),
                FontSize = 14,
                FlowDirection = FlowDirection.LeftToRight,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(10),
                Background = Brushes.White
            };
            freeTextDock.Children.Add(_freeTextBox);

            _freeTextTab = new TabItem
            {
                Header = loc["TabFreeTextMode"],
                Content = freeTextDock
            };

            _modeTabs.Items.Add(_structuredTab);
            _modeTabs.Items.Add(_freeTextTab);
            _modeTabs.SelectionChanged += (s, e) =>
            {
                if (_modeTabs.SelectedItem == _freeTextTab && _document != null)
                {
                    _freeTextBox.Text = AlgorithmFormatter.FormatDocument(_document, _keywordLanguage, _assignOp);
                }
            };

            root.Children.Add(_modeTabs);
            Content = root;

            LocalizationService.Instance.LanguageChanged += RefreshLocalizedLabels;
        }

        private static Button CreateActionButton(string text, Color bg, Color fg, Action onClick)
        {
            var btn = new Button
            {
                Content = text,
                Padding = new Thickness(10, 4, 10, 4),
                Margin = new Thickness(3, 0, 3, 0),
                Background = new SolidColorBrush(bg),
                Foreground = new SolidColorBrush(fg),
                BorderBrush = new SolidColorBrush(Color.FromRgb(190, 200, 212)),
                Cursor = Cursors.Hand,
                FontSize = 12
            };
            btn.Click += (s, e) => onClick();
            return btn;
        }

        public void SetDocument(AlgorithmDocument doc, KeywordLanguage lang, AssignmentOperator assignOp)
        {
            _document = doc;
            _keywordLanguage = lang;
            _assignOp = assignOp;
            _selectedStatementId = null;
            _activeDebugStatementId = null;
            _errorStatementId = null;
            if (_document != null)
            {
                _algoNameBox.Text = _document.Name ?? "test1";
            }
            RefreshAll();
        }

        public void SetFormatting(KeywordLanguage lang, AssignmentOperator assignOp)
        {
            _keywordLanguage = lang;
            _assignOp = assignOp;
            RefreshAll();
        }

        public void HighlightDebugStatement(string statementId)
        {
            _activeDebugStatementId = statementId;
            if (!string.IsNullOrEmpty(statementId)) _errorStatementId = null;
            RefreshCodeDisplay();
        }

        public void HighlightErrorStatement(string statementId)
        {
            _errorStatementId = statementId;
            if (!string.IsNullOrEmpty(statementId))
            {
                _selectedStatementId = statementId;
                _modeTabs.SelectedItem = _structuredTab;
            }
            RefreshCodeDisplay();
        }

        public void EditStatementById(string statementId)
        {
            if (_document == null || string.IsNullOrEmpty(statementId)) return;
            var stmt = _document.FindStatementById(statementId);
            if (stmt != null)
            {
                _selectedStatementId = stmt.Id;
                EditStatement(stmt);
            }
        }

        public void RefreshLocalizedLabels()
        {
            var loc = LocalizationService.Instance;
            _algoNameLbl.Text = loc["LblAlgoName"];
            _declHeaderLbl.Text = loc["DeclHeader"];
            _addVarBtn.Content = loc["BtnAddVar"];
            _addConstBtn.Content = loc["BtnAddConst"];
            _structuredTab.Header = loc["TabStructuredMode"];
            _freeTextTab.Header = loc["TabFreeTextMode"];
            _applyFreeTextBtn.Content = loc["BtnApplyFreeText"];
            _editStmtBtn.Content = loc["BtnEditStmt"];
            _deleteStmtBtn.Content = loc["BtnDeleteStmt"];
            _moveUpBtn.Content = loc["BtnMoveUp"];
            _moveDownBtn.Content = loc["BtnMoveDown"];
            RefreshAll();
        }

        public void InsertNewStatementFromPalette(StatementKind kind, bool forceElse = false)
        {
            if (_document == null) return;
            var targetList = _document.Statements;
            int insertIndex = targetList.Count;

            if (!string.IsNullOrEmpty(_selectedStatementId) &&
                _document.TryFindParentList(_selectedStatementId, out var foundList, out int idx))
            {
                targetList = foundList;
                insertIndex = idx + 1;
            }

            CreateAndInsertStatement(kind, forceElse, targetList, insertIndex);
        }

        public void RefreshAll()
        {
            if (_document == null) return;
            RefreshDeclarationsPanel();
            RefreshCodeDisplay();
            if (_modeTabs.SelectedItem == _freeTextTab)
            {
                _freeTextBox.Text = AlgorithmFormatter.FormatDocument(_document, _keywordLanguage, _assignOp);
            }
        }

        private void RefreshDeclarationsPanel()
        {
            _declPanel.Children.Clear();
            var kw = KeywordSet.Get(_keywordLanguage);

            foreach (var c in _document.Constants.ToList())
            {
                var chip = CreateDeclChip($"const {c.Name} = {c.RawValue}", Color.FromRgb(243, 232, 255), Color.FromRgb(88, 28, 135),
                    onEdit: () => EditConstant(c),
                    onDelete: () =>
                    {
                        _document.Constants.Remove(c);
                        RefreshAll();
                        DocumentChanged?.Invoke();
                    });
                _declPanel.Children.Add(chip);
            }

            foreach (var v in _document.Variables.ToList())
            {
                var chip = CreateDeclChip($"{v.Name}: {kw.FormatType(v.Type)}", Color.FromRgb(227, 242, 253), Color.FromRgb(13, 71, 161),
                    onEdit: () => EditVariable(v),
                    onDelete: () =>
                    {
                        _document.Variables.Remove(v);
                        RefreshAll();
                        DocumentChanged?.Invoke();
                    });
                _declPanel.Children.Add(chip);
            }
        }

        private static UIElement CreateDeclChip(string label, Color bg, Color fg, Action onEdit, Action onDelete)
        {
            var border = new Border
            {
                Background = new SolidColorBrush(bg),
                BorderBrush = new SolidColorBrush(Color.FromRgb(180, 198, 216)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(8, 2, 4, 2),
                Margin = new Thickness(0, 0, 6, 0)
            };
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            var txt = new TextBlock
            {
                Text = label,
                FontFamily = new FontFamily("Consolas"),
                FontSize = 12,
                Foreground = new SolidColorBrush(fg),
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand
            };
            txt.MouseLeftButtonUp += (s, e) => onEdit();
            sp.Children.Add(txt);

            var del = new Button
            {
                Content = "×",
                FontSize = 11,
                Width = 18,
                Height = 18,
                Margin = new Thickness(4, 0, 0, 0),
                Padding = new Thickness(0),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = Brushes.Crimson,
                Cursor = Cursors.Hand
            };
            del.Click += (s, e) => onDelete();
            sp.Children.Add(del);

            border.Child = sp;
            return border;
        }

        private void RefreshCodeDisplay()
        {
            _codeLinesPanel.Children.Clear();
            if (_document == null) return;

            var kw = KeywordSet.Get(_keywordLanguage);
            int lineNumber = 1;

            void AddStaticLine(int indent, string text, Color fg, bool bold = false)
            {
                var row = new Grid { Margin = new Thickness(0, 1, 0, 1) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                var ln = new TextBlock
                {
                    Text = (lineNumber++).ToString(),
                    FontFamily = new FontFamily("Consolas"),
                    FontSize = 12,
                    Foreground = Brushes.Gray,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Margin = new Thickness(0, 2, 8, 2)
                };
                Grid.SetColumn(ln, 0);
                row.Children.Add(ln);

                var tb = new TextBlock
                {
                    Text = new string(' ', indent * 4) + text,
                    FontFamily = new FontFamily("Consolas"),
                    FontSize = 14,
                    Foreground = new SolidColorBrush(fg),
                    FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
                    Margin = new Thickness(2, 2, 6, 2)
                };
                Grid.SetColumn(tb, 1);
                row.Children.Add(tb);
                _codeLinesPanel.Children.Add(row);
            }

            // Header
            AddStaticLine(0, $"{kw.Algorithm} {_document.Name}", Color.FromRgb(13, 71, 161), bold: true);

            // Constants
            foreach (var c in _document.Constants.ToList())
            {
                AddInteractiveDeclLine(
                    1,
                    $"{kw.Const} {c.Name} = {c.RawValue};",
                    Color.FromRgb(106, 27, 154),
                    ref lineNumber,
                    onClick: () => EditConstant(c),
                    contextMenu: BuildConstContextMenu(c));
            }

            // Grouped variables (clickable to change type or edit)
            var varGroups = new List<(DataType Type, List<VariableDeclaration> Vars)>();
            foreach (var v in _document.Variables)
            {
                if (string.IsNullOrWhiteSpace(v.Name)) continue;
                if (varGroups.Count > 0 && varGroups[varGroups.Count - 1].Type == v.Type)
                    varGroups[varGroups.Count - 1].Vars.Add(v);
                else
                    varGroups.Add((v.Type, new List<VariableDeclaration> { v }));
            }
            foreach (var g in varGroups)
            {
                var groupVars = g.Vars;
                var menu = BuildVarGroupContextMenu(groupVars, g.Type, kw);
                AddInteractiveDeclLine(
                    1,
                    $"{kw.Var} {string.Join(", ", groupVars.Select(v => v.Name))}: {kw.FormatType(g.Type)};",
                    Color.FromRgb(0, 105, 92),
                    ref lineNumber,
                    onClick: () =>
                    {
                        if (groupVars.Count == 1)
                        {
                            EditVariable(groupVars[0]);
                        }
                        else
                        {
                            menu.IsOpen = true;
                        }
                    },
                    contextMenu: menu);
            }

            // start
            AddStaticLine(0, kw.Start, Color.FromRgb(183, 28, 28), bold: true);

            // Statements with drop zones
            RenderStatementList(_document.Statements, 1, ref lineNumber, kw);

            // end
            AddStaticLine(0, kw.End, Color.FromRgb(183, 28, 28), bold: true);
        }

        private void AddInteractiveDeclLine(int indent, string text, Color fg, ref int lineNumber, Action onClick, ContextMenu contextMenu)
        {
            var border = new Border
            {
                Background = Brushes.Transparent,
                CornerRadius = new CornerRadius(3),
                Cursor = Cursors.Hand,
                Margin = new Thickness(0, 1, 0, 1),
                ContextMenu = contextMenu
            };

            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var ln = new TextBlock
            {
                Text = (lineNumber++).ToString(),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 12,
                Foreground = Brushes.Gray,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 2, 8, 2)
            };
            Grid.SetColumn(ln, 0);
            row.Children.Add(ln);

            var tb = new TextBlock
            {
                Text = new string(' ', indent * 4) + text,
                FontFamily = new FontFamily("Consolas"),
                FontSize = 14,
                Foreground = new SolidColorBrush(fg),
                Margin = new Thickness(2, 2, 6, 2)
            };
            Grid.SetColumn(tb, 1);
            row.Children.Add(tb);

            border.Child = row;
            border.MouseEnter += (s, e) => border.Background = new SolidColorBrush(Color.FromRgb(236, 245, 255));
            border.MouseLeave += (s, e) => border.Background = Brushes.Transparent;
            border.MouseLeftButtonUp += (s, e) =>
            {
                onClick?.Invoke();
                e.Handled = true;
            };

            _codeLinesPanel.Children.Add(border);
        }

        private ContextMenu BuildVarGroupContextMenu(List<VariableDeclaration> groupVars, DataType currentType, KeywordSet kw)
        {
            var loc = LocalizationService.Instance;
            var menu = new ContextMenu { FlowDirection = loc.FlowDirection };

            var types = new[]
            {
                (DataType.Integer, kw.TypeInteger),
                (DataType.Real, kw.TypeReal),
                (DataType.String, kw.TypeString),
                (DataType.Char, kw.TypeChar),
                (DataType.Boolean, kw.TypeBoolean)
            };

            var changeTypeHeader = new MenuItem { Header = loc["MenuChangeType"], IsEnabled = false, FontWeight = FontWeights.SemiBold };
            menu.Items.Add(changeTypeHeader);

            foreach (var (dt, label) in types)
            {
                var item = new MenuItem
                {
                    Header = label,
                    IsCheckable = true,
                    IsChecked = dt == currentType
                };
                item.Click += (s, e) =>
                {
                    foreach (var v in groupVars) v.Type = dt;
                    RefreshAll();
                    DocumentChanged?.Invoke();
                };
                menu.Items.Add(item);
            }

            menu.Items.Add(new Separator());

            foreach (var v in groupVars)
            {
                var editItem = new MenuItem { Header = string.Format(loc["MenuEditVar"], v.Name) };
                editItem.Click += (s, e) => EditVariable(v);
                menu.Items.Add(editItem);
            }

            menu.Items.Add(new Separator());

            foreach (var v in groupVars)
            {
                var delItem = new MenuItem
                {
                    Header = string.Format(loc["MenuDeleteVar"], v.Name),
                    Foreground = Brushes.Crimson
                };
                delItem.Click += (s, e) =>
                {
                    _document.Variables.Remove(v);
                    RefreshAll();
                    DocumentChanged?.Invoke();
                };
                menu.Items.Add(delItem);
            }

            return menu;
        }

        private ContextMenu BuildConstContextMenu(ConstantDeclaration c)
        {
            var loc = LocalizationService.Instance;
            var menu = new ContextMenu { FlowDirection = loc.FlowDirection };

            var editItem = new MenuItem { Header = string.Format(loc["MenuEditVar"], c.Name) };
            editItem.Click += (s, e) => EditConstant(c);
            menu.Items.Add(editItem);

            var delItem = new MenuItem
            {
                Header = string.Format(loc["MenuDeleteVar"], c.Name),
                Foreground = Brushes.Crimson
            };
            delItem.Click += (s, e) =>
            {
                _document.Constants.Remove(c);
                RefreshAll();
                DocumentChanged?.Invoke();
            };
            menu.Items.Add(delItem);

            return menu;
        }

        private void RenderStatementList(List<StatementNode> list, int indent, ref int lineNumber, KeywordSet kw)
        {
            for (int i = 0; i < list.Count; i++)
            {
                _codeLinesPanel.Children.Add(CreateDropZone(list, i, indent));
                var stmt = list[i];

                switch (stmt)
                {
                    case ReadStatement _:
                    case WriteStatement _:
                    case AssignStatement _:
                    case CommentStatement _:
                        _codeLinesPanel.Children.Add(CreateStatementRow(stmt, indent, ref lineNumber, AlgorithmFormatter.FormatSingleLine(stmt, _keywordLanguage, _assignOp)));
                        break;

                    case IfStatement ifs:
                        _codeLinesPanel.Children.Add(CreateStatementRow(ifs, indent, ref lineNumber, $"{kw.If} ({ifs.Condition}) {kw.Then}"));
                        RenderStatementList(ifs.ThenBranch, indent + 1, ref lineNumber, kw);
                        if (ifs.HasElse || ifs.ElseBranch.Count > 0)
                        {
                            _codeLinesPanel.Children.Add(CreateBlockKeywordRow(indent, ref lineNumber, kw.Else, Color.FromRgb(123, 31, 162)));
                            RenderStatementList(ifs.ElseBranch, indent + 1, ref lineNumber, kw);
                        }
                        _codeLinesPanel.Children.Add(CreateBlockKeywordRow(indent, ref lineNumber, kw.EndIf, Color.FromRgb(123, 31, 162)));
                        break;

                    case ForStatement fors:
                        string stepPart = !string.IsNullOrWhiteSpace(fors.StepExpression) && fors.StepExpression.Trim() != "1"
                            ? $" {kw.Step} {fors.StepExpression}"
                            : "";
                        _codeLinesPanel.Children.Add(CreateStatementRow(fors, indent, ref lineNumber, $"{kw.For} {fors.VariableName} {kw.From} {fors.StartExpression} {kw.To} {fors.EndExpression}{stepPart} {kw.Do}"));
                        RenderStatementList(fors.Body, indent + 1, ref lineNumber, kw);
                        _codeLinesPanel.Children.Add(CreateBlockKeywordRow(indent, ref lineNumber, kw.EndFor, Color.FromRgb(230, 81, 0)));
                        break;

                    case WhileStatement whiles:
                        _codeLinesPanel.Children.Add(CreateStatementRow(whiles, indent, ref lineNumber, $"{kw.While} ({whiles.Condition}) {kw.Do}"));
                        RenderStatementList(whiles.Body, indent + 1, ref lineNumber, kw);
                        _codeLinesPanel.Children.Add(CreateBlockKeywordRow(indent, ref lineNumber, kw.EndWhile, Color.FromRgb(230, 81, 0)));
                        break;
                }
            }

            // Trailing drop zone for this block (especially helpful when block is empty!)
            _codeLinesPanel.Children.Add(CreateDropZone(list, list.Count, indent, isEmptyPlaceholder: list.Count == 0));
        }

        private UIElement CreateBlockKeywordRow(int indent, ref int lineNumber, string keyword, Color color)
        {
            var row = new Grid { Margin = new Thickness(0, 1, 0, 1) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var ln = new TextBlock
            {
                Text = (lineNumber++).ToString(),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 12,
                Foreground = Brushes.Gray,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 2, 8, 2)
            };
            Grid.SetColumn(ln, 0);
            row.Children.Add(ln);

            var tb = new TextBlock
            {
                Text = new string(' ', indent * 4) + keyword,
                FontFamily = new FontFamily("Consolas"),
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(color),
                Margin = new Thickness(2, 2, 6, 2)
            };
            Grid.SetColumn(tb, 1);
            row.Children.Add(tb);
            return row;
        }

        private UIElement CreateStatementRow(StatementNode stmt, int indent, ref int lineNumber, string displayText)
        {
            bool isSelected = stmt.Id == _selectedStatementId;
            bool isDebugActive = stmt.Id == _activeDebugStatementId;
            bool isError = stmt.Id == _errorStatementId;

            Color bgColor = Colors.Transparent;
            if (isError) bgColor = Color.FromRgb(254, 226, 226);
            else if (isDebugActive) bgColor = Color.FromRgb(255, 241, 118);
            else if (isSelected) bgColor = Color.FromRgb(227, 242, 253);

            Color fgColor = Color.FromRgb(30, 41, 59);
            if (stmt is CommentStatement) fgColor = Color.FromRgb(100, 116, 139);
            else if (stmt is ReadStatement || stmt is WriteStatement) fgColor = Color.FromRgb(21, 101, 192);
            else if (stmt is IfStatement) fgColor = Color.FromRgb(123, 31, 162);
            else if (stmt is ForStatement || stmt is WhileStatement) fgColor = Color.FromRgb(230, 81, 0);

            var border = new Border
            {
                Background = new SolidColorBrush(bgColor),
                BorderBrush = isError
                    ? new SolidColorBrush(Color.FromRgb(220, 38, 38))
                    : (isSelected ? new SolidColorBrush(Color.FromRgb(30, 90, 168)) : Brushes.Transparent),
                BorderThickness = new Thickness((isSelected || isError) ? 1 : 0),
                CornerRadius = new CornerRadius(3),
                Cursor = Cursors.Hand,
                AllowDrop = true
            };
            if (isError || isDebugActive)
            {
                border.Loaded += (s, e) => border.BringIntoView();
            }

            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var ln = new TextBlock
            {
                Text = (lineNumber++).ToString(),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 12,
                Foreground = Brushes.Gray,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 3, 8, 3)
            };
            Grid.SetColumn(ln, 0);
            row.Children.Add(ln);

            var tb = new TextBlock
            {
                Text = new string(' ', indent * 4) + displayText,
                FontFamily = new FontFamily("Consolas"),
                FontSize = 14,
                FontWeight = (stmt is IfStatement || stmt is ForStatement || stmt is WhileStatement) ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = new SolidColorBrush(fgColor),
                Margin = new Thickness(2, 3, 8, 3)
            };
            Grid.SetColumn(tb, 1);
            row.Children.Add(tb);

            border.Child = row;

            var loc = LocalizationService.Instance;
            var stmtMenu = new ContextMenu { FlowDirection = loc.FlowDirection };
            var editMenuItem = new MenuItem { Header = loc["BtnEditStmt"] };
            editMenuItem.Click += (s, e) =>
            {
                _selectedStatementId = stmt.Id;
                EditStatement(stmt);
            };
            var deleteMenuItem = new MenuItem { Header = loc["BtnDeleteStmt"], Foreground = Brushes.Crimson };
            deleteMenuItem.Click += (s, e) =>
            {
                _selectedStatementId = stmt.Id;
                DeleteSelectedStatement();
            };
            stmtMenu.Items.Add(editMenuItem);
            stmtMenu.Items.Add(deleteMenuItem);
            border.ContextMenu = stmtMenu;

            border.MouseRightButtonDown += (s, e) =>
            {
                _selectedStatementId = stmt.Id;
            };

            border.MouseLeftButtonDown += (s, e) =>
            {
                _dragStartPoint = e.GetPosition(null);
                _dragCandidateId = stmt.Id;
                if (e.ClickCount == 2)
                {
                    _dragCandidateId = null;
                    _selectedStatementId = stmt.Id;
                    EditStatement(stmt);
                }
            };

            border.MouseLeftButtonUp += (s, e) =>
            {
                if (_dragCandidateId == stmt.Id)
                {
                    _dragCandidateId = null;
                    _selectedStatementId = stmt.Id;
                    RefreshCodeDisplay();
                }
            };

            border.MouseMove += (s, e) =>
            {
                if (e.LeftButton == MouseButtonState.Pressed && _dragCandidateId == stmt.Id)
                {
                    var pos = e.GetPosition(null);
                    if (Math.Abs(pos.X - _dragStartPoint.X) > 6 || Math.Abs(pos.Y - _dragStartPoint.Y) > 6)
                    {
                        _dragCandidateId = null;
                        var data = new DataObject(DragMoveStatementFormat, stmt.Id);
                        DragDrop.DoDragDrop(border, data, DragDropEffects.Move);
                    }
                }
            };

            return border;
        }

        private UIElement CreateDropZone(List<StatementNode> targetList, int insertIndex, int indent, bool isEmptyPlaceholder = false)
        {
            var zone = new Border
            {
                Height = isEmptyPlaceholder ? 22 : 7,
                Margin = new Thickness(38 + indent * 24, 0, 12, 0),
                Background = isEmptyPlaceholder ? new SolidColorBrush(Color.FromArgb(30, 30, 90, 168)) : Brushes.Transparent,
                BorderBrush = isEmptyPlaceholder ? new SolidColorBrush(Color.FromArgb(90, 30, 90, 168)) : Brushes.Transparent,
                BorderThickness = new Thickness(isEmptyPlaceholder ? 1 : 0),
                CornerRadius = new CornerRadius(3),
                AllowDrop = true
            };

            if (isEmptyPlaceholder)
            {
                zone.Child = new TextBlock
                {
                    Text = "  + ...",
                    FontFamily = new FontFamily("Consolas"),
                    FontSize = 11,
                    Foreground = Brushes.SlateGray,
                    VerticalAlignment = VerticalAlignment.Center
                };
            }

            zone.DragEnter += (s, e) =>
            {
                if (e.Data.GetDataPresent(DragNewStatementFormat) || e.Data.GetDataPresent(DragMoveStatementFormat))
                {
                    zone.Background = new SolidColorBrush(Color.FromRgb(144, 202, 249));
                    zone.Height = 18;
                    e.Effects = e.Data.GetDataPresent(DragMoveStatementFormat) ? DragDropEffects.Move : DragDropEffects.Copy;
                    e.Handled = true;
                }
            };

            zone.DragLeave += (s, e) =>
            {
                zone.Background = isEmptyPlaceholder ? new SolidColorBrush(Color.FromArgb(30, 30, 90, 168)) : Brushes.Transparent;
                zone.Height = isEmptyPlaceholder ? 22 : 7;
            };

            zone.Drop += (s, e) =>
            {
                zone.Background = isEmptyPlaceholder ? new SolidColorBrush(Color.FromArgb(30, 30, 90, 168)) : Brushes.Transparent;
                zone.Height = isEmptyPlaceholder ? 22 : 7;

                if (e.Data.GetDataPresent(DragNewStatementFormat))
                {
                    string raw = e.Data.GetData(DragNewStatementFormat) as string;
                    bool forceElse = raw == "IfElse";
                    if (forceElse) raw = "If";
                    if (Enum.TryParse(raw, out StatementKind kind))
                    {
                        CreateAndInsertStatement(kind, forceElse, targetList, insertIndex);
                    }
                    e.Handled = true;
                }
                else if (e.Data.GetDataPresent(DragMoveStatementFormat))
                {
                    string moveId = e.Data.GetData(DragMoveStatementFormat) as string;
                    MoveStatementToTarget(moveId, targetList, insertIndex);
                    e.Handled = true;
                }
            };

            return zone;
        }

        private void MoveStatementToTarget(string moveId, List<StatementNode> targetList, int insertIndex)
        {
            if (string.IsNullOrEmpty(moveId) || _document == null) return;
            var node = _document.FindStatementById(moveId);
            if (node == null) return;

            // Prevent dropping a block inside its own descendants
            if (IsListInsideNode(node, targetList)) return;

            if (_document.TryFindParentList(moveId, out var oldList, out int oldIdx))
            {
                if (ReferenceEquals(oldList, targetList) && oldIdx < insertIndex)
                {
                    insertIndex--;
                }
                oldList.RemoveAt(oldIdx);
                insertIndex = Math.Max(0, Math.Min(insertIndex, targetList.Count));
                targetList.Insert(insertIndex, node);
                _selectedStatementId = node.Id;
                RefreshAll();
                DocumentChanged?.Invoke();
            }
        }

        private static bool IsListInsideNode(StatementNode node, List<StatementNode> list)
        {
            if (node is IfStatement ifs)
            {
                if (ReferenceEquals(ifs.ThenBranch, list) || ReferenceEquals(ifs.ElseBranch, list)) return true;
                return ifs.ThenBranch.Any(c => IsListInsideNode(c, list)) || ifs.ElseBranch.Any(c => IsListInsideNode(c, list));
            }
            if (node is ForStatement fors)
            {
                if (ReferenceEquals(fors.Body, list)) return true;
                return fors.Body.Any(c => IsListInsideNode(c, list));
            }
            if (node is WhileStatement whiles)
            {
                if (ReferenceEquals(whiles.Body, list)) return true;
                return whiles.Body.Any(c => IsListInsideNode(c, list));
            }
            return false;
        }

        private void CreateAndInsertStatement(StatementKind kind, bool forceElse, List<StatementNode> targetList, int insertIndex)
        {
            StatementNode stmt;
            string firstVar = _document.Variables.FirstOrDefault()?.Name ?? "a";
            switch (kind)
            {
                case StatementKind.Read: stmt = new ReadStatement { VariableName = firstVar }; break;
                case StatementKind.Write: stmt = new WriteStatement { Expressions = new List<string> { firstVar } }; break;
                case StatementKind.Assign: stmt = new AssignStatement { VariableName = firstVar, Expression = "0" }; break;
                case StatementKind.If: stmt = new IfStatement { Condition = $"{firstVar} >= 0", HasElse = forceElse }; break;
                case StatementKind.For: stmt = new ForStatement { VariableName = firstVar, StartExpression = "1", EndExpression = "10" }; break;
                case StatementKind.While: stmt = new WhileStatement { Condition = $"{firstVar} > 0" }; break;
                default: stmt = new CommentStatement { Text = "" }; break;
            }

            var availableVars = _document.Variables.Select(v => v.Name).Concat(_document.Constants.Select(c => c.Name));
            var dlg = new StatementEditorDialog(stmt, availableVars, _keywordLanguage, allowFreeVarNames: false)
            {
                Owner = Window.GetWindow(this)
            };
            if (dlg.ShowDialog() == true)
            {
                insertIndex = Math.Max(0, Math.Min(insertIndex, targetList.Count));
                targetList.Insert(insertIndex, stmt);
                _selectedStatementId = stmt.Id;
                RefreshAll();
                DocumentChanged?.Invoke();
            }
        }

        private void AddDeclaration(bool isConst)
        {
            if (_document == null) return;
            var dlg = new DeclarationDialog(isConst, _keywordLanguage) { Owner = Window.GetWindow(this) };
            if (dlg.ShowDialog() == true)
            {
                if (isConst)
                {
                    _document.Constants.Add(new ConstantDeclaration
                    {
                        Name = dlg.DeclName,
                        Type = dlg.SelectedType,
                        RawValue = dlg.RawValue
                    });
                }
                else
                {
                    _document.Variables.Add(new VariableDeclaration
                    {
                        Name = dlg.DeclName,
                        Type = dlg.SelectedType
                    });
                }
                RefreshAll();
                DocumentChanged?.Invoke();
            }
        }

        private void EditVariable(VariableDeclaration v)
        {
            var dlg = new DeclarationDialog(false, _keywordLanguage, v.Name, v.Type) { Owner = Window.GetWindow(this) };
            if (dlg.ShowDialog() == true)
            {
                v.Name = dlg.DeclName;
                v.Type = dlg.SelectedType;
                RefreshAll();
                DocumentChanged?.Invoke();
            }
        }

        private void EditConstant(ConstantDeclaration c)
        {
            var dlg = new DeclarationDialog(true, _keywordLanguage, c.Name, c.Type, c.RawValue) { Owner = Window.GetWindow(this) };
            if (dlg.ShowDialog() == true)
            {
                c.Name = dlg.DeclName;
                c.Type = dlg.SelectedType;
                c.RawValue = dlg.RawValue;
                RefreshAll();
                DocumentChanged?.Invoke();
            }
        }

        private void EditSelectedStatement()
        {
            if (_document == null || string.IsNullOrEmpty(_selectedStatementId)) return;
            var stmt = _document.FindStatementById(_selectedStatementId);
            if (stmt != null) EditStatement(stmt);
        }

        private void EditStatement(StatementNode stmt)
        {
            var availableVars = _document.Variables.Select(v => v.Name).Concat(_document.Constants.Select(c => c.Name));
            var dlg = new StatementEditorDialog(stmt, availableVars, _keywordLanguage, allowFreeVarNames: false)
            {
                Owner = Window.GetWindow(this)
            };
            if (dlg.ShowDialog() == true)
            {
                RefreshAll();
                DocumentChanged?.Invoke();
            }
        }

        private void DeleteSelectedStatement()
        {
            if (_document == null || string.IsNullOrEmpty(_selectedStatementId)) return;
            if (_document.RemoveStatementById(_selectedStatementId))
            {
                _selectedStatementId = null;
                RefreshAll();
                DocumentChanged?.Invoke();
            }
        }

        private void MoveSelectedStatement(int delta)
        {
            if (_document == null || string.IsNullOrEmpty(_selectedStatementId)) return;
            if (_document.TryFindParentList(_selectedStatementId, out var list, out int idx))
            {
                int newIdx = idx + delta;
                if (newIdx >= 0 && newIdx < list.Count)
                {
                    var item = list[idx];
                    list.RemoveAt(idx);
                    list.Insert(newIdx, item);
                    RefreshAll();
                    DocumentChanged?.Invoke();
                }
            }
        }

        public bool SyncFromFreeTextIfActive()
        {
            if (_modeTabs.SelectedItem != _freeTextTab || _document == null) return true;
            var res = AlgorithmParser.Parse(_freeTextBox.Text, ProjectMode.Textual);
            ParseDiagnosticsReported?.Invoke(res.Diagnostics);
            if (!res.Success) return false;

            _document.Name = res.Document.Name;
            _document.Constants = res.Document.Constants;
            _document.Variables = res.Document.Variables;
            _document.Statements = res.Document.Statements;
            _algoNameBox.Text = _document.Name;
            RefreshDeclarationsPanel();
            RefreshCodeDisplay();
            return true;
        }

        private void ApplyFreeTextCode()
        {
            var res = AlgorithmParser.Parse(_freeTextBox.Text, ProjectMode.Textual);
            ParseDiagnosticsReported?.Invoke(res.Diagnostics);
            if (res.Success)
            {
                _document.Name = res.Document.Name;
                _document.Constants = res.Document.Constants;
                _document.Variables = res.Document.Variables;
                _document.Statements = res.Document.Statements;
                _algoNameBox.Text = _document.Name;
                RefreshAll();
                _modeTabs.SelectedItem = _structuredTab;
                DocumentChanged?.Invoke();
            }
        }
    }
}
