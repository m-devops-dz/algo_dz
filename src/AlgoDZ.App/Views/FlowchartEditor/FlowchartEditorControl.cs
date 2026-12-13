using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using AlgoDZ.App.Localization;
using AlgoDZ.App.Views.Dialogs;
using AlgoDZ.App.Views.TextualEditor;
using AlgoDZ.Core.Ast;
using AlgoDZ.Core.Runtime;
using AlgoDZ.Core.Syntax;
using AlgoDZ.Core.TypeChecking;

namespace AlgoDZ.App.Views.FlowchartEditor
{
    public sealed class FlowchartEditorControl : UserControl
    {
        private AlgorithmDocument _document;
        private KeywordLanguage _keywordLanguage = KeywordLanguage.English;
        private AssignmentOperator _assignOp = AssignmentOperator.Equals;
        private string _selectedStatementId;
        private string _activeDebugStatementId;
        private ExecutionPathState _executionPath;
        private double _zoom = 1.0;
        private Point _dragStartPoint;
        private string _dragCandidateId;

        private readonly Canvas _canvas;
        private readonly ScaleTransform _scaleTransform;
        private readonly TextBlock _hintText;
        private readonly TextBlock _zoomLabel;
        private readonly Button _editBtn;
        private readonly Button _deleteBtn;

        private const double NodeWidth = 156;
        private const double NodeHeight = 44;
        private const double DiamondWidth = 150;
        private const double DiamondHeight = 70;
        private const double SegmentGap = 36;
        private const double BranchHSpacing = 44;

        public event Action DocumentChanged;

        public FrameworkElement PrintableVisual => _canvas;

        public FlowchartEditorControl()
        {
            var loc = LocalizationService.Instance;
            Background = new SolidColorBrush(Color.FromRgb(182, 203, 176)); // LARP-style soft green

            var root = new DockPanel();

            // Top mini-toolbar for flowchart controls
            var topBar = new DockPanel
            {
                Background = new SolidColorBrush(Color.FromRgb(244, 246, 249)),
                Margin = new Thickness(0)
            };
            var topBorder = new Border
            {
                BorderBrush = new SolidColorBrush(Color.FromRgb(200, 210, 220)),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(8, 5, 8, 5),
                Child = topBar
            };

            var leftTools = new StackPanel { Orientation = Orientation.Horizontal };
            _editBtn = MakeBtn(loc["BtnEditStmt"], EditSelected);
            _deleteBtn = MakeBtn(loc["BtnDeleteStmt"], DeleteSelected);
            _deleteBtn.Foreground = Brushes.Crimson;
            leftTools.Children.Add(_editBtn);
            leftTools.Children.Add(_deleteBtn);
            DockPanel.SetDock(leftTools, Dock.Left);
            topBar.Children.Add(leftTools);

            var zoomTools = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                FlowDirection = FlowDirection.LeftToRight
            };
            var zoomOut = MakeBtn(" − ", () => SetZoom(_zoom - 0.1));
            _zoomLabel = new TextBlock { Text = "100%", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 6, 0), FontSize = 12 };
            var zoomIn = MakeBtn(" + ", () => SetZoom(_zoom + 0.1));
            var zoomReset = MakeBtn("100%", () => SetZoom(1.0));
            zoomTools.Children.Add(zoomOut);
            zoomTools.Children.Add(_zoomLabel);
            zoomTools.Children.Add(zoomIn);
            zoomTools.Children.Add(zoomReset);
            DockPanel.SetDock(zoomTools, Dock.Right);
            topBar.Children.Add(zoomTools);

            _hintText = new TextBlock
            {
                Text = loc["FlowHint"],
                FontSize = 11.5,
                Foreground = Brushes.DimGray,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0, 12, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            topBar.Children.Add(_hintText);

            DockPanel.SetDock(topBorder, Dock.Top);
            root.Children.Add(topBorder);

            _scaleTransform = new ScaleTransform(1.0, 1.0);
            _canvas = new Canvas
            {
                Background = new SolidColorBrush(Color.FromRgb(182, 203, 176)),
                FlowDirection = FlowDirection.LeftToRight,
                LayoutTransform = _scaleTransform,
                AllowDrop = true
            };

            var scroll = new ScrollViewer
            {
                Content = _canvas,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = new SolidColorBrush(Color.FromRgb(182, 203, 176))
            };
            root.Children.Add(scroll);

            Content = root;
            LocalizationService.Instance.LanguageChanged += RefreshLocalizedLabels;
        }

        private static Button MakeBtn(string text, Action onClick)
        {
            var b = new Button
            {
                Content = text,
                Padding = new Thickness(8, 3, 8, 3),
                Margin = new Thickness(2, 0, 2, 0),
                Background = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(190, 200, 212)),
                Cursor = Cursors.Hand,
                FontSize = 12
            };
            b.Click += (s, e) => onClick();
            return b;
        }

        private void SetZoom(double newZoom)
        {
            _zoom = Math.Max(0.5, Math.Min(1.8, Math.Round(newZoom, 2)));
            _scaleTransform.ScaleX = _zoom;
            _scaleTransform.ScaleY = _zoom;
            _zoomLabel.Text = $"{(int)(_zoom * 100)}%";
        }

        public void SetDocument(AlgorithmDocument doc, KeywordLanguage lang, AssignmentOperator assignOp)
        {
            _document = doc;
            _keywordLanguage = lang;
            _assignOp = assignOp;
            _selectedStatementId = null;
            _activeDebugStatementId = null;
            _executionPath = null;
            Redraw();
        }

        public void SetFormatting(KeywordLanguage lang, AssignmentOperator assignOp)
        {
            _keywordLanguage = lang;
            _assignOp = assignOp;
            Redraw();
        }

        public void HighlightDebugStatement(string statementId)
        {
            _activeDebugStatementId = statementId;
            if (statementId == null)
            {
                _executionPath = null;
            }
            Redraw();
        }

        public void SetExecutionPath(ExecutionPathState pathState)
        {
            _executionPath = pathState;
            _activeDebugStatementId = pathState?.ActiveStatementId;
            Redraw();
        }

        public void ClearExecutionPath()
        {
            _executionPath = null;
            _activeDebugStatementId = null;
            Redraw();
        }

        private enum EdgeVisualState
        {
            Default,
            Visited,
            LastStep
        }

        private EdgeVisualState GetEdgeState(string edgeKey)
        {
            if (_executionPath == null || string.IsNullOrEmpty(edgeKey)) return EdgeVisualState.Default;
            if (_executionPath.LastStepEdges.Contains(edgeKey)) return EdgeVisualState.LastStep;
            if (_executionPath.VisitedEdges.Contains(edgeKey)) return EdgeVisualState.Visited;
            return EdgeVisualState.Default;
        }

        private bool IsStatementVisited(string stmtId)
        {
            return _executionPath != null && !string.IsNullOrEmpty(stmtId) && _executionPath.VisitedStatements.Contains(stmtId);
        }

        public void RefreshLocalizedLabels()
        {
            var loc = LocalizationService.Instance;
            _editBtn.Content = loc["BtnEditStmt"];
            _deleteBtn.Content = loc["BtnDeleteStmt"];
            _hintText.Text = loc["FlowHint"];
            Redraw();
        }

        public void InsertNewStatementFromPalette(StatementKind kind, bool forceElse = false)
        {
            if (_document == null) return;
            var targetList = _document.Statements;
            int idx = targetList.Count;
            if (!string.IsNullOrEmpty(_selectedStatementId) &&
                _document.TryFindParentList(_selectedStatementId, out var parent, out int foundIdx))
            {
                targetList = parent;
                idx = foundIdx + 1;
            }
            PromptAndInsert(kind, forceElse, targetList, idx);
        }

        public void InsertFlowchartIoFromPalette()
        {
            if (_document == null) return;
            var targetList = _document.Statements;
            int idx = targetList.Count;
            if (!string.IsNullOrEmpty(_selectedStatementId) &&
                _document.TryFindParentList(_selectedStatementId, out var parent, out int foundIdx))
            {
                targetList = parent;
                idx = foundIdx + 1;
            }
            PromptAndInsertFlowchartIo(targetList, idx);
        }

        private sealed class BlockMetrics
        {
            public double LeftWidth;   // distance from center spine to left edge
            public double RightWidth;  // distance from center spine to right edge
            public double Height;
            public double TotalWidth => LeftWidth + RightWidth;
        }

        public void Redraw()
        {
            _canvas.Children.Clear();
            if (_document == null) return;

            var loc = LocalizationService.Instance;
            var bodyMetrics = MeasureList(_document.Statements);

            double marginX = 60;
            double marginY = 30;
            double spineX = Math.Max(260, marginX + bodyMetrics.LeftWidth + 40);

            double currentY = marginY;

            // START oval
            bool startHighlighted = _executionPath != null && _executionPath.IsStarted;
            DrawTerminalOval(spineX, currentY, loc["FlowStart"], isHighlighted: startHighlighted, isCompletedEnd: false);
            currentY += 40;

            // Render main statement sequence
            double endY = DrawList(_document.Statements, spineX, currentY, FlowPathKeys.RootListKey);

            // END oval
            bool endCompleted = _executionPath != null && _executionPath.IsCompleted;
            DrawTerminalOval(spineX, endY, loc["FlowEnd"], isHighlighted: endCompleted, isCompletedEnd: endCompleted);
            double totalHeight = endY + 40 + marginY;
            double totalWidth = Math.Max(680, spineX + bodyMetrics.RightWidth + marginX + 60);

            _canvas.Width = totalWidth;
            _canvas.Height = Math.Max(520, totalHeight);
        }

        private BlockMetrics MeasureList(List<StatementNode> list)
        {
            if (list == null || list.Count == 0)
            {
                return new BlockMetrics { LeftWidth = 50, RightWidth = 50, Height = SegmentGap };
            }

            double maxLeft = 50;
            double maxRight = 50;
            double totalH = SegmentGap; // leading connector + dot

            foreach (var stmt in list)
            {
                var m = MeasureStatement(stmt);
                maxLeft = Math.Max(maxLeft, m.LeftWidth);
                maxRight = Math.Max(maxRight, m.RightWidth);
                totalH += m.Height + SegmentGap;
            }

            return new BlockMetrics { LeftWidth = maxLeft, RightWidth = maxRight, Height = totalH };
        }

        private BlockMetrics MeasureStatement(StatementNode stmt)
        {
            switch (stmt)
            {
                case IfStatement ifs:
                    var elseM = MeasureList(ifs.ElseBranch);
                    var thenM = MeasureList(ifs.ThenBranch);
                    double leftSpan = Math.Max(DiamondWidth / 2 + 24, elseM.TotalWidth + BranchHSpacing / 2);
                    double rightSpan = Math.Max(DiamondWidth / 2 + 24, thenM.TotalWidth + BranchHSpacing / 2);
                    double branchMaxH = Math.Max(thenM.Height, elseM.Height);
                    return new BlockMetrics
                    {
                        LeftWidth = leftSpan,
                        RightWidth = rightSpan,
                        Height = DiamondHeight + 20 + branchMaxH + 24
                    };

                case WhileStatement whiles:
                    var wBody = MeasureList(whiles.Body);
                    return new BlockMetrics
                    {
                        LeftWidth = Math.Max(DiamondWidth / 2 + 44, wBody.LeftWidth + 44),
                        RightWidth = Math.Max(DiamondWidth / 2 + 34, wBody.RightWidth + 36),
                        Height = DiamondHeight + 16 + wBody.Height + 28
                    };

                case ForStatement fors:
                    var fBody = MeasureList(fors.Body);
                    return new BlockMetrics
                    {
                        LeftWidth = Math.Max(NodeWidth / 2 + 44, fBody.LeftWidth + 44),
                        RightWidth = Math.Max(NodeWidth / 2 + 34, fBody.RightWidth + 36),
                        Height = NodeHeight + 16 + fBody.Height + 28
                    };

                default:
                    double w = MeasureNodeWidth(stmt);
                    return new BlockMetrics
                    {
                        LeftWidth = w / 2 + 12,
                        RightWidth = w / 2 + 12,
                        Height = NodeHeight
                    };
            }
        }

        private double MeasureNodeWidth(StatementNode stmt)
        {
            string label = AlgorithmFormatter.FormatFlowchartLabel(stmt, _keywordLanguage, _assignOp) ?? string.Empty;
            var ft = new FormattedText(
                label,
                System.Globalization.CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Consolas"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal),
                12,
                Brushes.Black,
                VisualTreeHelper.GetDpi(this).PixelsPerDip);

            bool isParallelogram = stmt is ReadStatement || stmt is WriteStatement;
            double padding = isParallelogram ? 60 : 32;
            double maxW = isParallelogram ? 520 : 420;
            return Math.Max(NodeWidth, Math.Min(maxW, Math.Ceiling(ft.WidthIncludingTrailingWhitespace + padding)));
        }

        private double DrawList(List<StatementNode> list, double spineX, double startY, string listKey)
        {
            double y = startY;

            // Leading connector with insertion dot at index 0
            DrawConnectorWithDot(spineX, y, y + SegmentGap, list, 0, FlowPathKeys.Connector(listKey, 0));
            y += SegmentGap;

            for (int i = 0; i < list.Count; i++)
            {
                var stmt = list[i];
                y = DrawStatement(stmt, spineX, y);
                DrawConnectorWithDot(spineX, y, y + SegmentGap, list, i + 1, FlowPathKeys.Connector(listKey, i + 1));
                y += SegmentGap;
            }

            return y;
        }

        private double DrawStatement(StatementNode stmt, double spineX, double topY)
        {
            bool isSelected = stmt.Id == _selectedStatementId;
            bool isActive = stmt.Id == _activeDebugStatementId;
            bool isVisited = IsStatementVisited(stmt.Id);
            string label = AlgorithmFormatter.FormatFlowchartLabel(stmt, _keywordLanguage, _assignOp);
            var loc = LocalizationService.Instance;

            switch (stmt)
            {
                case ReadStatement _:
                case WriteStatement _:
                    DrawParallelogram(spineX, topY, MeasureNodeWidth(stmt), NodeHeight, label, stmt, isSelected, isActive, isVisited);
                    return topY + NodeHeight;

                case AssignStatement _:
                    DrawRectangleNode(spineX, topY, MeasureNodeWidth(stmt), NodeHeight, label, stmt, isSelected, isActive, isVisited, isComment: false);
                    return topY + NodeHeight;

                case CommentStatement _:
                    DrawRectangleNode(spineX, topY, MeasureNodeWidth(stmt), NodeHeight, label, stmt, isSelected, isActive, isVisited, isComment: true);
                    return topY + NodeHeight;

                case IfStatement ifs:
                {
                    var elseM = MeasureList(ifs.ElseBranch);
                    var thenM = MeasureList(ifs.ThenBranch);
                    // False (Else) on the LEFT, True (Then) on the RIGHT (per LARP convention)
                    double leftCenterX = spineX - Math.Max(DiamondWidth / 2 + 24, elseM.RightWidth + BranchHSpacing / 2);
                    double rightCenterX = spineX + Math.Max(DiamondWidth / 2 + 24, thenM.LeftWidth + BranchHSpacing / 2);

                    DrawDiamond(spineX, topY, DiamondWidth, DiamondHeight, label, stmt, isSelected, isActive, isVisited);

                    double midY = topY + DiamondHeight / 2;
                    double branchTopY = topY + DiamondHeight + 16;

                    var falseEnterState = GetEdgeState(FlowPathKeys.IfFalseEnter(ifs.Id));
                    var trueEnterState = GetEdgeState(FlowPathKeys.IfTrueEnter(ifs.Id));
                    var falseExitState = GetEdgeState(FlowPathKeys.IfFalseExit(ifs.Id));
                    var trueExitState = GetEdgeState(FlowPathKeys.IfTrueExit(ifs.Id));

                    // Left (False / Else) elbow
                    DrawLine(spineX - DiamondWidth / 2, midY, leftCenterX, midY, falseEnterState);
                    DrawLine(leftCenterX, midY, leftCenterX, branchTopY, falseEnterState);
                    DrawTinyLabel(loc["FlowFalse"], (spineX - DiamondWidth / 2 + leftCenterX) / 2 - 16, midY - 19, Color.FromRgb(183, 28, 28), falseEnterState);

                    // Right (True / Then) elbow
                    DrawLine(spineX + DiamondWidth / 2, midY, rightCenterX, midY, trueEnterState);
                    DrawLine(rightCenterX, midY, rightCenterX, branchTopY, trueEnterState);
                    DrawTinyLabel(loc["FlowTrue"], (spineX + DiamondWidth / 2 + rightCenterX) / 2 - 18, midY - 19, Color.FromRgb(27, 94, 32), trueEnterState);

                    double elseEndY = DrawList(ifs.ElseBranch, leftCenterX, branchTopY, FlowPathKeys.IfElseListKey(ifs.Id));
                    double thenEndY = DrawList(ifs.ThenBranch, rightCenterX, branchTopY, FlowPathKeys.IfThenListKey(ifs.Id));
                    double joinY = Math.Max(thenEndY, elseEndY) + 14;

                    // Extend shorter branch down to joinY and rejoin at spineX (split so only taken branch is colored)
                    DrawLine(leftCenterX, elseEndY, leftCenterX, joinY, falseExitState);
                    DrawLine(leftCenterX, joinY, spineX, joinY, falseExitState);

                    DrawLine(rightCenterX, thenEndY, rightCenterX, joinY, trueExitState);
                    DrawLine(rightCenterX, joinY, spineX, joinY, trueExitState);

                    return joinY;
                }

                case WhileStatement whiles:
                {
                    var wBody = MeasureList(whiles.Body);
                    // False exits LEFT, True goes DOWN and loops back on the RIGHT (matching LARP)
                    double leftExitX = spineX - Math.Max(DiamondWidth / 2 + 30, wBody.LeftWidth + 30);
                    double rightLoopX = spineX + Math.Max(DiamondWidth / 2 + 26, wBody.RightWidth + 24);

                    DrawDiamond(spineX, topY, DiamondWidth, DiamondHeight, label, stmt, isSelected, isActive, isVisited);

                    double midY = topY + DiamondHeight / 2;
                    double bodyTopY = topY + DiamondHeight;

                    var enterState = GetEdgeState(FlowPathKeys.LoopEnter(whiles.Id));
                    var backState = GetEdgeState(FlowPathKeys.LoopBack(whiles.Id));
                    var exitState = GetEdgeState(FlowPathKeys.LoopExit(whiles.Id));

                    // True goes down into body
                    DrawLine(spineX, bodyTopY, spineX, bodyTopY + 14, enterState);
                    DrawTinyLabel(loc["FlowTrue"], spineX + 6, bodyTopY + 1, Color.FromRgb(27, 94, 32), enterState);
                    double bodyEndY = DrawList(whiles.Body, spineX, bodyTopY + 14, FlowPathKeys.LoopBodyListKey(whiles.Id));

                    // Loop-back arrow from bottom of body -> RIGHT corridor -> right corner of diamond
                    DrawLine(spineX, bodyEndY, rightLoopX, bodyEndY, backState);
                    DrawLine(rightLoopX, bodyEndY, rightLoopX, midY, backState);
                    DrawArrow(rightLoopX, midY, spineX + DiamondWidth / 2, midY, backState);

                    // False exits LEFT -> down past body -> back to spine
                    double exitY = bodyEndY + 20;
                    DrawTinyLabel(loc["FlowFalse"], spineX - DiamondWidth / 2 - 34, midY - 19, Color.FromRgb(183, 28, 28), exitState);
                    DrawLine(spineX - DiamondWidth / 2, midY, leftExitX, midY, exitState);
                    DrawLine(leftExitX, midY, leftExitX, exitY, exitState);
                    DrawLine(leftExitX, exitY, spineX, exitY, exitState);

                    return exitY;
                }

                case ForStatement fors:
                {
                    var fBody = MeasureList(fors.Body);
                    // False exits LEFT, True goes DOWN and loops back on the RIGHT (matching LARP)
                    double leftExitX = spineX - Math.Max(NodeWidth / 2 + 30, fBody.LeftWidth + 30);
                    double rightLoopX = spineX + Math.Max(NodeWidth / 2 + 26, fBody.RightWidth + 24);

                    DrawHexagon(spineX, topY, NodeWidth + 16, NodeHeight, label, stmt, isSelected, isActive, isVisited);

                    double midY = topY + NodeHeight / 2;
                    double bodyTopY = topY + NodeHeight;

                    var enterState = GetEdgeState(FlowPathKeys.LoopEnter(fors.Id));
                    var backState = GetEdgeState(FlowPathKeys.LoopBack(fors.Id));
                    var exitState = GetEdgeState(FlowPathKeys.LoopExit(fors.Id));

                    DrawLine(spineX, bodyTopY, spineX, bodyTopY + 12, enterState);
                    DrawTinyLabel(loc["FlowTrue"], spineX + 6, bodyTopY + 1, Color.FromRgb(27, 94, 32), enterState);
                    double bodyEndY = DrawList(fors.Body, spineX, bodyTopY + 12, FlowPathKeys.LoopBodyListKey(fors.Id));

                    // Loop-back arrow on RIGHT
                    DrawLine(spineX, bodyEndY, rightLoopX, bodyEndY, backState);
                    DrawLine(rightLoopX, bodyEndY, rightLoopX, midY, backState);
                    DrawArrow(rightLoopX, midY, spineX + (NodeWidth + 16) / 2, midY, backState);

                    // False exit arrow on LEFT
                    double exitY = bodyEndY + 20;
                    DrawTinyLabel(loc["FlowFalse"], spineX - (NodeWidth + 16) / 2 - 34, midY - 19, Color.FromRgb(183, 28, 28), exitState);
                    DrawLine(spineX - (NodeWidth + 16) / 2, midY, leftExitX, midY, exitState);
                    DrawLine(leftExitX, midY, leftExitX, exitY, exitState);
                    DrawLine(leftExitX, exitY, spineX, exitY, exitState);

                    return exitY;
                }
            }

            return topY + NodeHeight;
        }

        private static readonly Brush ActiveFillBrush = new SolidColorBrush(Color.FromRgb(255, 241, 118));
        private static readonly Brush ActiveStrokeBrush = new SolidColorBrush(Color.FromRgb(230, 81, 0));
        private static readonly Brush VisitedFillBrush = new SolidColorBrush(Color.FromRgb(227, 242, 253));
        private static readonly Brush VisitedStrokeBrush = new SolidColorBrush(Color.FromRgb(21, 101, 192));
        private static readonly Brush CompletedEndFillBrush = new SolidColorBrush(Color.FromRgb(200, 230, 201));
        private static readonly Brush CompletedEndStrokeBrush = new SolidColorBrush(Color.FromRgb(46, 125, 50));
        private static readonly Brush SelectedStrokeBrush = new SolidColorBrush(Color.FromRgb(30, 90, 168));
        private static readonly Brush LastStepEdgeBrush = new SolidColorBrush(Color.FromRgb(230, 81, 0));
        private static readonly Brush VisitedEdgeBrush = new SolidColorBrush(Color.FromRgb(21, 101, 192));

        private void DrawTerminalOval(double centerX, double topY, string text, bool isHighlighted, bool isCompletedEnd)
        {
            double w = 110;
            double h = 38;
            Brush bg = isCompletedEnd ? CompletedEndFillBrush : (isHighlighted ? VisitedFillBrush : Brushes.White);
            Brush stroke = isCompletedEnd ? CompletedEndStrokeBrush : (isHighlighted ? VisitedStrokeBrush : Brushes.Black);
            double thickness = isCompletedEnd ? 2.6 : (isHighlighted ? 2.2 : 1.5);

            var border = new Border
            {
                Width = w,
                Height = h,
                CornerRadius = new CornerRadius(19),
                Background = bg,
                BorderBrush = stroke,
                BorderThickness = new Thickness(thickness),
                Child = new TextBlock
                {
                    Text = text,
                    FontWeight = FontWeights.Bold,
                    FontSize = 12,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            Canvas.SetLeft(border, centerX - w / 2);
            Canvas.SetTop(border, topY);
            Panel.SetZIndex(border, 4);
            _canvas.Children.Add(border);
        }

        private static void ResolveNodeAppearance(bool selected, bool active, bool visited, Brush defaultFill, out Brush fill, out Brush stroke, out double strokeThickness)
        {
            if (active)
            {
                fill = ActiveFillBrush;
                stroke = ActiveStrokeBrush;
                strokeThickness = 2.8;
            }
            else if (visited)
            {
                fill = VisitedFillBrush;
                stroke = selected ? SelectedStrokeBrush : VisitedStrokeBrush;
                strokeThickness = selected ? 2.6 : 1.9;
            }
            else
            {
                fill = defaultFill;
                stroke = selected ? SelectedStrokeBrush : Brushes.Black;
                strokeThickness = selected ? 2.5 : 1.4;
            }
        }

        private void DrawRectangleNode(double centerX, double topY, double w, double h, string text, StatementNode stmt, bool selected, bool active, bool visited, bool isComment)
        {
            Brush defaultFill = isComment ? new SolidColorBrush(Color.FromRgb(255, 253, 210)) : Brushes.White;
            ResolveNodeAppearance(selected, active, visited, defaultFill, out var fill, out var stroke, out double thickness);

            var grid = new Grid { Width = w, Height = h, Cursor = Cursors.Hand };
            var rect = new Rectangle
            {
                Width = w,
                Height = h,
                Fill = fill,
                Stroke = stroke,
                StrokeThickness = thickness
            };
            if (isComment) rect.StrokeDashArray = new DoubleCollection { 4, 2 };
            grid.Children.Add(rect);
            grid.Children.Add(CreateNodeText(text, w - 12));

            AttachNodeEvents(grid, stmt);
            Canvas.SetLeft(grid, centerX - w / 2);
            Canvas.SetTop(grid, topY);
            Panel.SetZIndex(grid, 4);
            _canvas.Children.Add(grid);
        }

        private void DrawParallelogram(double centerX, double topY, double w, double h, string text, StatementNode stmt, bool selected, bool active, bool visited)
        {
            double skew = 16;
            ResolveNodeAppearance(selected, active, visited, Brushes.White, out var fill, out var stroke, out double thickness);

            var grid = new Grid { Width = w, Height = h, Cursor = Cursors.Hand };
            var poly = new Polygon
            {
                Points = new PointCollection
                {
                    new Point(skew, 0),
                    new Point(w, 0),
                    new Point(w - skew, h),
                    new Point(0, h)
                },
                Fill = fill,
                Stroke = stroke,
                StrokeThickness = thickness
            };
            grid.Children.Add(poly);
            grid.Children.Add(CreateNodeText(text, w - skew * 2 - 4));

            AttachNodeEvents(grid, stmt);
            Canvas.SetLeft(grid, centerX - w / 2);
            Canvas.SetTop(grid, topY);
            Panel.SetZIndex(grid, 4);
            _canvas.Children.Add(grid);
        }

        private void DrawDiamond(double centerX, double topY, double w, double h, string text, StatementNode stmt, bool selected, bool active, bool visited)
        {
            ResolveNodeAppearance(selected, active, visited, Brushes.White, out var fill, out var stroke, out double thickness);

            var grid = new Grid { Width = w, Height = h, Cursor = Cursors.Hand };
            var poly = new Polygon
            {
                Points = new PointCollection
                {
                    new Point(w / 2, 0),
                    new Point(w, h / 2),
                    new Point(w / 2, h),
                    new Point(0, h / 2)
                },
                Fill = fill,
                Stroke = stroke,
                StrokeThickness = thickness
            };
            grid.Children.Add(poly);
            grid.Children.Add(CreateNodeText(text, w * 0.62));

            AttachNodeEvents(grid, stmt);
            Canvas.SetLeft(grid, centerX - w / 2);
            Canvas.SetTop(grid, topY);
            Panel.SetZIndex(grid, 4);
            _canvas.Children.Add(grid);
        }

        private void DrawHexagon(double centerX, double topY, double w, double h, string text, StatementNode stmt, bool selected, bool active, bool visited)
        {
            double notch = 16;
            ResolveNodeAppearance(selected, active, visited, new SolidColorBrush(Color.FromRgb(255, 248, 225)), out var fill, out var stroke, out double thickness);

            var grid = new Grid { Width = w, Height = h, Cursor = Cursors.Hand };
            var poly = new Polygon
            {
                Points = new PointCollection
                {
                    new Point(notch, 0),
                    new Point(w - notch, 0),
                    new Point(w, h / 2),
                    new Point(w - notch, h),
                    new Point(notch, h),
                    new Point(0, h / 2)
                },
                Fill = fill,
                Stroke = stroke,
                StrokeThickness = thickness
            };
            grid.Children.Add(poly);
            grid.Children.Add(CreateNodeText(text, w - notch * 2 - 4));

            AttachNodeEvents(grid, stmt);
            Canvas.SetLeft(grid, centerX - w / 2);
            Canvas.SetTop(grid, topY);
            Panel.SetZIndex(grid, 4);
            _canvas.Children.Add(grid);
        }

        private static TextBlock CreateNodeText(string text, double maxW)
        {
            return new TextBlock
            {
                Text = text,
                FontFamily = new FontFamily("Consolas"),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                TextAlignment = TextAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = Math.Max(40, maxW)
            };
        }

        private void AttachNodeEvents(FrameworkElement el, StatementNode stmt)
        {
            var loc = LocalizationService.Instance;
            var menu = new ContextMenu { FlowDirection = loc.FlowDirection };

            var editItem = new MenuItem { Header = loc["BtnEditStmt"] };
            editItem.Click += (s, e) =>
            {
                _selectedStatementId = stmt.Id;
                EditStatement(stmt);
            };

            var deleteItem = new MenuItem { Header = loc["BtnDeleteStmt"], Foreground = Brushes.Crimson };
            deleteItem.Click += (s, e) =>
            {
                _selectedStatementId = stmt.Id;
                DeleteSelected();
            };

            menu.Items.Add(editItem);
            menu.Items.Add(deleteItem);
            el.ContextMenu = menu;

            el.MouseRightButtonDown += (s, e) =>
            {
                _selectedStatementId = stmt.Id;
            };

            el.MouseLeftButtonDown += (s, e) =>
            {
                _dragStartPoint = e.GetPosition(null);
                _dragCandidateId = stmt.Id;
                if (e.ClickCount == 2)
                {
                    _dragCandidateId = null;
                    _selectedStatementId = stmt.Id;
                    EditStatement(stmt);
                }
                e.Handled = true;
            };

            el.MouseLeftButtonUp += (s, e) =>
            {
                if (_dragCandidateId == stmt.Id)
                {
                    _dragCandidateId = null;
                    _selectedStatementId = stmt.Id;
                    Redraw();
                }
                e.Handled = true;
            };

            el.MouseMove += (s, e) =>
            {
                if (e.LeftButton == MouseButtonState.Pressed && _dragCandidateId == stmt.Id)
                {
                    var pos = e.GetPosition(null);
                    if (Math.Abs(pos.X - _dragStartPoint.X) > 6 || Math.Abs(pos.Y - _dragStartPoint.Y) > 6)
                    {
                        _dragCandidateId = null;
                        _selectedStatementId = stmt.Id;
                        var data = new DataObject(TextualEditorControl.DragMoveStatementFormat, stmt.Id);
                        DragDrop.DoDragDrop(el, data, DragDropEffects.Move);
                    }
                }
            };
        }

        private void DrawConnectorWithDot(double x, double y1, double y2, List<StatementNode> targetList, int insertIndex, string edgeKey)
        {
            var edgeState = GetEdgeState(edgeKey);
            DrawArrow(x, y1, x, y2, edgeState);

            // LARP-style circular insertion dot in the middle of the connector
            double midY = (y1 + y2) / 2;
            double hitSize = 22;

            var dotContainer = new Grid
            {
                Width = hitSize,
                Height = hitSize,
                Background = Brushes.Transparent,
                AllowDrop = true,
                Cursor = Cursors.Hand
            };

            Brush defaultDotFill = edgeState == EdgeVisualState.LastStep
                ? LastStepEdgeBrush
                : (edgeState == EdgeVisualState.Visited ? VisitedEdgeBrush : new SolidColorBrush(Color.FromRgb(110, 118, 112)));
            Brush defaultDotStroke = edgeState == EdgeVisualState.Default ? Brushes.Black : Brushes.White;

            var circle = new Ellipse
            {
                Width = edgeState == EdgeVisualState.Default ? 9 : 10,
                Height = edgeState == EdgeVisualState.Default ? 9 : 10,
                Fill = defaultDotFill,
                Stroke = defaultDotStroke,
                StrokeThickness = edgeState == EdgeVisualState.Default ? 1 : 1.3
            };
            dotContainer.Children.Add(circle);

            dotContainer.DragEnter += (s, e) =>
            {
                if (e.Data.GetDataPresent(TextualEditorControl.DragNewStatementFormat) ||
                    e.Data.GetDataPresent(TextualEditorControl.DragMoveStatementFormat))
                {
                    circle.Width = 15;
                    circle.Height = 15;
                    circle.Fill = new SolidColorBrush(Color.FromRgb(220, 38, 38)); // LARP red dot highlight
                    e.Effects = e.Data.GetDataPresent(TextualEditorControl.DragMoveStatementFormat)
                        ? DragDropEffects.Move
                        : DragDropEffects.Copy;
                    e.Handled = true;
                }
            };

            dotContainer.DragLeave += (s, e) =>
            {
                circle.Width = edgeState == EdgeVisualState.Default ? 9 : 10;
                circle.Height = edgeState == EdgeVisualState.Default ? 9 : 10;
                circle.Fill = defaultDotFill;
            };

            dotContainer.Drop += (s, e) =>
            {
                circle.Width = edgeState == EdgeVisualState.Default ? 9 : 10;
                circle.Height = edgeState == EdgeVisualState.Default ? 9 : 10;
                circle.Fill = defaultDotFill;

                if (e.Data.GetDataPresent(TextualEditorControl.DragNewStatementFormat))
                {
                    string raw = e.Data.GetData(TextualEditorControl.DragNewStatementFormat) as string;
                    if (raw == "FlowIO")
                    {
                        PromptAndInsertFlowchartIo(targetList, insertIndex);
                    }
                    else
                    {
                        bool forceElse = raw == "IfElse";
                        if (forceElse) raw = "If";
                        if (Enum.TryParse(raw, out StatementKind kind))
                        {
                            PromptAndInsert(kind, forceElse, targetList, insertIndex);
                        }
                    }
                    e.Handled = true;
                }
                else if (e.Data.GetDataPresent(TextualEditorControl.DragMoveStatementFormat))
                {
                    string moveId = e.Data.GetData(TextualEditorControl.DragMoveStatementFormat) as string;
                    MoveStatementToTarget(moveId, targetList, insertIndex);
                    e.Handled = true;
                }
            };

            Canvas.SetLeft(dotContainer, x - hitSize / 2);
            Canvas.SetTop(dotContainer, midY - hitSize / 2);
            Panel.SetZIndex(dotContainer, 5);
            _canvas.Children.Add(dotContainer);
        }

        private static Brush GetEdgeBrush(EdgeVisualState state)
        {
            switch (state)
            {
                case EdgeVisualState.LastStep: return LastStepEdgeBrush;
                case EdgeVisualState.Visited: return VisitedEdgeBrush;
                default: return Brushes.Black;
            }
        }

        private static double GetEdgeThickness(EdgeVisualState state)
        {
            switch (state)
            {
                case EdgeVisualState.LastStep: return 3.2;
                case EdgeVisualState.Visited: return 2.5;
                default: return 1.3;
            }
        }

        private void DrawLine(double x1, double y1, double x2, double y2, EdgeVisualState state = EdgeVisualState.Default)
        {
            var line = new Line
            {
                X1 = x1,
                Y1 = y1,
                X2 = x2,
                Y2 = y2,
                Stroke = GetEdgeBrush(state),
                StrokeThickness = GetEdgeThickness(state),
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            };
            if (state != EdgeVisualState.Default)
            {
                Panel.SetZIndex(line, state == EdgeVisualState.LastStep ? 3 : 2);
            }
            _canvas.Children.Add(line);
        }

        private void DrawArrow(double x1, double y1, double x2, double y2, EdgeVisualState state = EdgeVisualState.Default)
        {
            DrawLine(x1, y1, x2, y2, state);
            double angle = Math.Atan2(y2 - y1, x2 - x1);
            double headLen = state == EdgeVisualState.LastStep ? 9.5 : (state == EdgeVisualState.Visited ? 8.5 : 7);
            var p1 = new Point(x2, y2);
            var p2 = new Point(x2 - headLen * Math.Cos(angle - Math.PI / 6), y2 - headLen * Math.Sin(angle - Math.PI / 6));
            var p3 = new Point(x2 - headLen * Math.Cos(angle + Math.PI / 6), y2 - headLen * Math.Sin(angle + Math.PI / 6));

            var poly = new Polygon
            {
                Points = new PointCollection { p1, p2, p3 },
                Fill = GetEdgeBrush(state)
            };
            if (state != EdgeVisualState.Default)
            {
                Panel.SetZIndex(poly, state == EdgeVisualState.LastStep ? 3 : 2);
            }
            _canvas.Children.Add(poly);
        }

        private void DrawTinyLabel(string text, double x, double y, Color color, EdgeVisualState state = EdgeVisualState.Default)
        {
            var tb = new TextBlock
            {
                Text = text,
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                FlowDirection = LocalizationService.Instance.FlowDirection,
                Foreground = state == EdgeVisualState.LastStep
                    ? Brushes.White
                    : new SolidColorBrush(color)
            };

            if (state != EdgeVisualState.Default)
            {
                var badge = new Border
                {
                    Background = state == EdgeVisualState.LastStep
                        ? LastStepEdgeBrush
                        : new SolidColorBrush(Color.FromRgb(227, 242, 253)),
                    BorderBrush = state == EdgeVisualState.LastStep
                        ? LastStepEdgeBrush
                        : VisitedEdgeBrush,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(4, 0, 4, 1),
                    Child = tb
                };
                Panel.SetZIndex(badge, 4);
                Canvas.SetLeft(badge, x - 3);
                Canvas.SetTop(badge, y - 1);
                _canvas.Children.Add(badge);
            }
            else
            {
                Canvas.SetLeft(tb, x);
                Canvas.SetTop(tb, y);
                _canvas.Children.Add(tb);
            }
        }

        private IEnumerable<string> GetSuggestedVariables()
        {
            if (_document == null) return Enumerable.Empty<string>();
            return TypeChecker.InferVariablesFromFlowchart(_document).Select(v => v.Name);
        }

        private void MoveStatementToTarget(string moveId, List<StatementNode> targetList, int insertIndex)
        {
            if (string.IsNullOrEmpty(moveId) || _document == null || targetList == null) return;
            var node = _document.FindStatementById(moveId);
            if (node == null) return;

            // Prevent moving a block (If/For/While) into its own child branch/body
            if (IsListInsideNode(node, targetList)) return;

            if (_document.TryFindParentList(moveId, out var oldList, out int oldIdx))
            {
                if (ReferenceEquals(oldList, targetList))
                {
                    if (insertIndex == oldIdx || insertIndex == oldIdx + 1) return;
                    if (oldIdx < insertIndex) insertIndex--;
                }

                oldList.RemoveAt(oldIdx);
                insertIndex = Math.Max(0, Math.Min(insertIndex, targetList.Count));
                targetList.Insert(insertIndex, node);
                _selectedStatementId = node.Id;
                Redraw();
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

        private void PromptAndInsertFlowchartIo(List<StatementNode> targetList, int insertIndex)
        {
            var vars = GetSuggestedVariables().ToList();
            var dlg = new FlowchartIoDialog(vars, _keywordLanguage)
            {
                Owner = Window.GetWindow(this)
            };
            if (dlg.ShowDialog() == true && dlg.ResultStatement != null)
            {
                insertIndex = Math.Max(0, Math.Min(insertIndex, targetList.Count));
                targetList.Insert(insertIndex, dlg.ResultStatement);
                _selectedStatementId = dlg.ResultStatement.Id;
                Redraw();
                DocumentChanged?.Invoke();
            }
        }

        private void PromptAndInsert(StatementKind kind, bool forceElse, List<StatementNode> targetList, int insertIndex)
        {
            var vars = GetSuggestedVariables().ToList();
            string defaultVar = vars.FirstOrDefault() ?? "x";
            StatementNode stmt;
            switch (kind)
            {
                case StatementKind.Read: stmt = new ReadStatement { VariableName = defaultVar }; break;
                case StatementKind.Write: stmt = new WriteStatement { Expressions = new List<string> { defaultVar } }; break;
                case StatementKind.Assign: stmt = new AssignStatement { VariableName = defaultVar, Expression = "0" }; break;
                case StatementKind.If: stmt = new IfStatement { Condition = $"{defaultVar} >= 0", HasElse = forceElse }; break;
                case StatementKind.For: stmt = new ForStatement { VariableName = "i", StartExpression = "1", EndExpression = "10" }; break;
                case StatementKind.While: stmt = new WhileStatement { Condition = $"{defaultVar} > 0" }; break;
                default: stmt = new CommentStatement { Text = "" }; break;
            }

            var dlg = new StatementEditorDialog(stmt, vars, _keywordLanguage, allowFreeVarNames: true)
            {
                Owner = Window.GetWindow(this)
            };
            if (dlg.ShowDialog() == true)
            {
                insertIndex = Math.Max(0, Math.Min(insertIndex, targetList.Count));
                targetList.Insert(insertIndex, stmt);
                _selectedStatementId = stmt.Id;
                Redraw();
                DocumentChanged?.Invoke();
            }
        }

        private void EditSelected()
        {
            if (_document == null || string.IsNullOrEmpty(_selectedStatementId)) return;
            var stmt = _document.FindStatementById(_selectedStatementId);
            if (stmt != null) EditStatement(stmt);
        }

        private void EditStatement(StatementNode stmt)
        {
            var dlg = new StatementEditorDialog(stmt, GetSuggestedVariables(), _keywordLanguage, allowFreeVarNames: true)
            {
                Owner = Window.GetWindow(this)
            };
            if (dlg.ShowDialog() == true)
            {
                Redraw();
                DocumentChanged?.Invoke();
            }
        }

        private void DeleteSelected()
        {
            if (_document == null || string.IsNullOrEmpty(_selectedStatementId)) return;
            if (_document.RemoveStatementById(_selectedStatementId))
            {
                _selectedStatementId = null;
                Redraw();
                DocumentChanged?.Invoke();
            }
        }
    }
}
