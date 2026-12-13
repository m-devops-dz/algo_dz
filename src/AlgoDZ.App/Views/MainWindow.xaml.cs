using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using AlgoDZ.App.Localization;
using AlgoDZ.App.Services;
using AlgoDZ.App.Views.Dialogs;
using AlgoDZ.App.Views.FlowchartEditor;
using AlgoDZ.App.Views.TextualEditor;
using AlgoDZ.Core.Ast;
using AlgoDZ.Core.Diagnostics;
using AlgoDZ.Core.Runtime;
using AlgoDZ.Core.Serialization;
using AlgoDZ.Core.Syntax;
using AlgoDZ.Core.TypeChecking;
using Microsoft.Win32;

namespace AlgoDZ.App.Views
{
    public partial class MainWindow : Window
    {
        private AlgorithmDocument _document;
        private string _currentFilePath;
        private KeywordLanguage _keywordLanguage = KeywordLanguage.English;
        private AssignmentOperator _assignOp = AssignmentOperator.Arrow;

        private readonly TextualEditorControl _textualEditor;
        private readonly FlowchartEditorControl _flowchartEditor;

        private StepInterpreter _interpreter;
        private bool _isRunningContinuous;
        private bool _consoleInlineOpen;
        private bool _wroteDuringCurrentStep;
        private int _runSpeedLevel = 4;
        private readonly StringBuilder _pendingConsoleBatch = new StringBuilder();
        private bool _isBatchingConsole;
        private List<string> _traceColumnsSignature = new List<string>();
        private ProjectMode? _traceColumnsMode;
        private CancellationTokenSource _runCts;
        private Point _paletteDragStart;
        private string _paletteDragTag;

        public MainWindow()
        {
            InitializeComponent();

            _textualEditor = new TextualEditorControl();
            _textualEditor.DocumentChanged += OnDocumentEdited;
            _textualEditor.ParseDiagnosticsReported += ShowDiagnostics;

            _flowchartEditor = new FlowchartEditorControl();
            _flowchartEditor.DocumentChanged += OnDocumentEdited;

            // Default settings: Arabic UI + English Keywords + '←' assignment
            ComboUiLang.SelectedIndex = 0;
            ComboCodeLang.SelectedIndex = 0;
            ComboAssignOp.SelectedIndex = 0;

            LocalizationService.Instance.LanguageChanged += ApplyLocalization;
            Closed += (s, e) => StopExecution();
            ApplyLocalization();

            LoadDocument(new AlgorithmDocument { Name = "test1", Mode = ProjectMode.Textual }, null);
        }

        private static string GetAppVersionTag()
        {
            var ver = Assembly.GetExecutingAssembly().GetName().Version;
            return ver != null ? $"v{ver.Major}.{ver.Minor}.{ver.Build}" : "v1.0.0";
        }

        private void ApplyLocalization()
        {
            var loc = LocalizationService.Instance;
            string appTitle = loc["AppTitle"];
            string verTag = GetAppVersionTag();
            Title = appTitle.Contains("AlgoDZ")
                ? appTitle.Replace("AlgoDZ", $"AlgoDZ {verTag}")
                : $"{appTitle} ({verTag})";
            FlowDirection = loc.FlowDirection;

            MenuFile.Header = loc["MenuFile"];
            MenuNewTextual.Header = loc["MenuNewTextual"];
            MenuNewFlowchart.Header = loc["MenuNewFlowchart"];
            MenuOpen.Header = loc["MenuOpen"];
            MenuSave.Header = loc["MenuSave"];
            MenuSaveAs.Header = loc["MenuSaveAs"];
            MenuExportPng.Header = loc["MenuExportPng"];
            MenuExportPdf.Header = loc["MenuExportPdf"];
            MenuExit.Header = loc["MenuExit"];
            MenuMode.Header = loc["MenuMode"];

            BtnNewAlgo.Content = loc["BtnNewAlgo"];
            BtnNewFlow.Content = loc["BtnNewFlow"];
            BtnOpen.Content = loc["BtnOpen"];
            BtnSave.Content = loc["BtnSave"];
            BtnRun.Content = "▶ " + loc["BtnRun"];
            BtnStep.Content = "⏭ " + loc["BtnStep"];
            BtnStop.Content = "■ " + loc["BtnStop"];
            BtnCheck.Content = "✓ " + loc["BtnCheck"];
            BtnPng.Content = loc["BtnPng"];
            BtnPdf.Content = loc["BtnPdf"];

            LblUiLang.Text = loc["LblUiLang"];
            LblCodeLang.Text = loc["LblCodeLang"];
            LblAssignOp.Text = loc["LblAssignOp"];
            LblSpeed.Text = loc["LblSpeed"];
            UpdateSpeedLabel();
            LblConsoleHeader.Text = loc["ConsoleHeader"];
            LblWatchHeader.Text = loc["WatchHeader"];
            TabWatchVars.Header = loc["TabWatchVars"];
            TabTraceLog.Header = loc["TabTraceLog"];
            LblDiagnosticsHeader.Text = loc["DiagnosticsHeader"];
            BtnSendInput.Content = loc["BtnSendInput"];

            ColWatchName.Header = loc["ColName"];
            ColWatchType.Header = loc["ColType"];
            ColWatchValue.Header = loc["ColValue"];

            UpdateModeUi();
            RebuildPalette();
        }

        private void UpdateModeUi()
        {
            if (_document == null) return;
            var loc = LocalizationService.Instance;

            if (_document.Mode == ProjectMode.Textual)
            {
                LblModeBadge.Text = loc["ModeTextualBadge"];
                ModeBannerBorder.Background = new SolidColorBrush(Color.FromRgb(227, 242, 253));
                LblModeBadge.Foreground = new SolidColorBrush(Color.FromRgb(13, 71, 161));
                BtnConvert.Content = "⇄ " + loc["BtnConvertToFlowchart"];
                MenuConvertMode.Header = loc["BtnConvertToFlowchart"];
                LblPaletteTitle.Text = loc["PaletteTitle"];
                BtnPng.IsEnabled = false;
                MenuExportPng.IsEnabled = false;
                EditorHost.Content = _textualEditor;
            }
            else
            {
                LblModeBadge.Text = loc["ModeFlowchartBadge"];
                ModeBannerBorder.Background = new SolidColorBrush(Color.FromRgb(232, 245, 233));
                LblModeBadge.Foreground = new SolidColorBrush(Color.FromRgb(27, 94, 32));
                BtnConvert.Content = "⇄ " + loc["BtnConvertToTextual"];
                MenuConvertMode.Header = loc["BtnConvertToTextual"];
                LblPaletteTitle.Text = loc["FlowPaletteTitle"];
                BtnPng.IsEnabled = true;
                MenuExportPng.IsEnabled = true;
                EditorHost.Content = _flowchartEditor;
            }

            LblFilePath.Text = string.IsNullOrEmpty(_currentFilePath) ? $"{_document.Name}.algdz" : System.IO.Path.GetFileName(_currentFilePath);
            RebuildPalette();
        }

        private void RebuildPalette()
        {
            var loc = LocalizationService.Instance;
            PaletteStack.Children.Clear();

            if (_document != null && _document.Mode == ProjectMode.Flowchart)
            {
                BuildLarpShapePalette();
                return;
            }

            var items = new[]
            {
                ("Read", "▱  " + loc["InsRead"], Color.FromRgb(227, 242, 253), Color.FromRgb(13, 71, 161)),
                ("Write", "▱  " + loc["InsWrite"], Color.FromRgb(225, 245, 254), Color.FromRgb(1, 87, 155)),
                ("Assign", "▭  " + loc["InsAssign"], Color.FromRgb(232, 245, 233), Color.FromRgb(27, 94, 32)),
                ("If", "◇  " + loc["InsIf"], Color.FromRgb(243, 229, 245), Color.FromRgb(106, 27, 154)),
                ("IfElse", "◇  " + loc["InsIfElse"], Color.FromRgb(237, 231, 246), Color.FromRgb(74, 20, 140)),
                ("For", "⬡  " + loc["InsFor"], Color.FromRgb(255, 243, 224), Color.FromRgb(230, 81, 0)),
                ("While", "⟳  " + loc["InsWhile"], Color.FromRgb(255, 236, 179), Color.FromRgb(191, 54, 12)),
                ("Comment", "// " + loc["InsComment"], Color.FromRgb(255, 253, 231), Color.FromRgb(97, 97, 97))
            };

            foreach (var item in items)
            {
                var btn = new Button
                {
                    Content = item.Item2,
                    Tag = item.Item1,
                    Padding = new Thickness(10, 8, 10, 8),
                    Margin = new Thickness(0, 3, 0, 3),
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Background = new SolidColorBrush(item.Item3),
                    Foreground = new SolidColorBrush(item.Item4),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(190, 200, 212)),
                    FontWeight = FontWeights.SemiBold,
                    FontSize = 12,
                    Cursor = Cursors.Hand
                };

                AttachPaletteDragAndClick(btn, item.Item1);
                PaletteStack.Children.Add(btn);
            }
        }

        private void BuildLarpShapePalette()
        {
            // Faithful LARP 2-column Templates grid: pure flowchart shapes with NO text names
            var grid = new UniformGrid
            {
                Columns = 2,
                FlowDirection = FlowDirection.LeftToRight,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };

            grid.Children.Add(CreateLarpTemplateButton("Assign", DrawAssignIcon()));
            grid.Children.Add(CreateLarpTemplateButton("FlowIO", DrawIoParallelogramIcon()));
            grid.Children.Add(CreateLarpTemplateButton("IfElse", DrawIfDiamondIcon()));
            grid.Children.Add(CreateLarpTemplateButton("While", DrawWhileLoopIcon()));
            grid.Children.Add(CreateLarpTemplateButton("For", DrawForLoopIcon()));

            PaletteStack.Children.Add(grid);
        }

        private Button CreateLarpTemplateButton(string dragTag, UIElement iconCanvas)
        {
            var btn = new Button
            {
                Content = iconCanvas,
                Tag = dragTag,
                Height = 76,
                Margin = new Thickness(3),
                Padding = new Thickness(4),
                Background = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(196, 204, 214)),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand
            };
            AttachPaletteDragAndClick(btn, dragTag);
            return btn;
        }

        private void AttachPaletteDragAndClick(Button btn, string dragTag)
        {
            btn.PreviewMouseLeftButtonDown += (s, e) =>
            {
                _paletteDragStart = e.GetPosition(null);
                _paletteDragTag = dragTag;
            };

            btn.PreviewMouseMove += (s, e) =>
            {
                if (e.LeftButton == MouseButtonState.Pressed && _paletteDragTag == dragTag)
                {
                    var pos = e.GetPosition(null);
                    if (Math.Abs(pos.X - _paletteDragStart.X) > 6 || Math.Abs(pos.Y - _paletteDragStart.Y) > 6)
                    {
                        _paletteDragTag = null;
                        var data = new DataObject(TextualEditorControl.DragNewStatementFormat, dragTag);
                        DragDrop.DoDragDrop(btn, data, DragDropEffects.Copy);
                    }
                }
            };

            btn.Click += (s, e) =>
            {
                if (dragTag == "FlowIO")
                {
                    _flowchartEditor.InsertFlowchartIoFromPalette();
                    return;
                }
                bool forceElse = dragTag == "IfElse";
                string kindName = forceElse ? "If" : dragTag;
                if (Enum.TryParse(kindName, out StatementKind kind))
                {
                    if (_document.Mode == ProjectMode.Textual)
                        _textualEditor.InsertNewStatementFromPalette(kind, forceElse);
                    else
                        _flowchartEditor.InsertNewStatementFromPalette(kind, forceElse);
                }
            };
        }

        private static Canvas CreateIconCanvas() => new Canvas { Width = 62, Height = 62, FlowDirection = FlowDirection.LeftToRight };

        private static void AddIconLine(Canvas c, double x1, double y1, double x2, double y2)
        {
            c.Children.Add(new Line { X1 = x1, Y1 = y1, X2 = x2, Y2 = y2, Stroke = Brushes.Black, StrokeThickness = 1.2 });
        }

        private static void AddIconDownArrow(Canvas c, double x, double y1, double y2)
        {
            AddIconLine(c, x, y1, x, y2);
            c.Children.Add(new Polygon
            {
                Points = new PointCollection { new Point(x, y2), new Point(x - 3, y2 - 5), new Point(x + 3, y2 - 5) },
                Fill = Brushes.Black
            });
        }

        private static void AddIconLeftArrow(Canvas c, double x1, double x2, double y)
        {
            AddIconLine(c, x1, y, x2, y);
            c.Children.Add(new Polygon
            {
                Points = new PointCollection { new Point(x2, y), new Point(x2 + 5, y - 3), new Point(x2 + 5, y + 3) },
                Fill = Brushes.Black
            });
        }

        private static void AddIconLabel(Canvas c, string text, double x, double y)
        {
            var tb = new TextBlock { Text = text, FontSize = 9, FontWeight = FontWeights.Bold, Foreground = Brushes.Black };
            Canvas.SetLeft(tb, x);
            Canvas.SetTop(tb, y);
            c.Children.Add(tb);
        }

        private static Canvas DrawAssignIcon()
        {
            var c = CreateIconCanvas();
            AddIconDownArrow(c, 31, 4, 21);
            var rect = new Rectangle { Width = 28, Height = 18, Fill = Brushes.White, Stroke = Brushes.Black, StrokeThickness = 1.2 };
            Canvas.SetLeft(rect, 17);
            Canvas.SetTop(rect, 21);
            c.Children.Add(rect);
            AddIconLine(c, 31, 39, 31, 56);
            return c;
        }

        private static Canvas DrawIoParallelogramIcon()
        {
            var c = CreateIconCanvas();
            AddIconDownArrow(c, 31, 4, 21);
            c.Children.Add(new Polygon
            {
                Points = new PointCollection { new Point(20, 21), new Point(48, 21), new Point(42, 39), new Point(14, 39) },
                Fill = Brushes.White,
                Stroke = Brushes.Black,
                StrokeThickness = 1.2
            });
            AddIconLine(c, 31, 39, 31, 56);
            return c;
        }

        private static Canvas DrawIfDiamondIcon()
        {
            // LARP diamond with F on LEFT and T on RIGHT
            var c = CreateIconCanvas();
            AddIconDownArrow(c, 31, 4, 16);
            c.Children.Add(new Polygon
            {
                Points = new PointCollection { new Point(31, 16), new Point(43, 27), new Point(31, 38), new Point(19, 27) },
                Fill = Brushes.White,
                Stroke = Brushes.Black,
                StrokeThickness = 1.2
            });
            AddIconLabel(c, "F", 10, 15);
            AddIconLabel(c, "T", 45, 15);
            // Left F branch
            AddIconLine(c, 19, 27, 11, 27);
            AddIconLine(c, 11, 27, 11, 48);
            // Right T branch
            AddIconLine(c, 43, 27, 51, 27);
            AddIconLine(c, 51, 27, 51, 48);
            // Rejoin
            AddIconLine(c, 11, 48, 51, 48);
            AddIconLine(c, 31, 48, 31, 58);
            return c;
        }

        private static Canvas DrawWhileLoopIcon()
        {
            // LARP While loop: F exits LEFT, T goes DOWN and loops back on RIGHT
            var c = CreateIconCanvas();
            AddIconDownArrow(c, 31, 4, 15);
            c.Children.Add(new Polygon
            {
                Points = new PointCollection { new Point(31, 15), new Point(41, 25), new Point(31, 35), new Point(21, 25) },
                Fill = Brushes.White,
                Stroke = Brushes.Black,
                StrokeThickness = 1.2
            });
            AddIconLabel(c, "F", 13, 13);
            AddIconLabel(c, "T", 33, 34);
            // T down + loop back right
            AddIconLine(c, 31, 35, 31, 46);
            AddIconLine(c, 31, 46, 51, 46);
            AddIconLine(c, 51, 46, 51, 25);
            AddIconLeftArrow(c, 51, 41, 25);
            // F left exit down + rejoin
            AddIconLine(c, 21, 25, 11, 25);
            AddIconLine(c, 11, 25, 11, 53);
            AddIconLine(c, 11, 53, 31, 53);
            AddIconLine(c, 31, 53, 31, 59);
            return c;
        }

        private static Canvas DrawForLoopIcon()
        {
            // LARP For counted loop: hexagon header, F exits LEFT, T goes DOWN and loops back on RIGHT
            var c = CreateIconCanvas();
            AddIconDownArrow(c, 31, 4, 16);
            c.Children.Add(new Polygon
            {
                Points = new PointCollection
                {
                    new Point(23, 16), new Point(39, 16),
                    new Point(44, 24), new Point(39, 32),
                    new Point(23, 32), new Point(18, 24)
                },
                Fill = Brushes.White,
                Stroke = Brushes.Black,
                StrokeThickness = 1.2
            });
            // Top count notch line like LARP's For icon
            AddIconLine(c, 23, 20, 39, 20);
            AddIconLabel(c, "F", 11, 12);
            AddIconLabel(c, "T", 33, 32);
            // T down + loop back right
            AddIconLine(c, 31, 32, 31, 46);
            AddIconLine(c, 31, 46, 52, 46);
            AddIconLine(c, 52, 46, 52, 24);
            AddIconLeftArrow(c, 52, 44, 24);
            // F left exit down + rejoin
            AddIconLine(c, 18, 24, 10, 24);
            AddIconLine(c, 10, 24, 10, 53);
            AddIconLine(c, 10, 53, 31, 53);
            AddIconLine(c, 31, 53, 31, 59);
            return c;
        }

        private void LoadDocument(AlgorithmDocument doc, string filePath)
        {
            StopExecution();
            _document = doc;
            _currentFilePath = filePath;

            _textualEditor.SetDocument(_document, _keywordLanguage, _assignOp);
            _flowchartEditor.SetDocument(_document, _keywordLanguage, _assignOp);
            UpdateModeUi();
            DiagnosticsList.Items.Clear();
            ConsoleOutputBox.Clear();
            WatchGrid.ItemsSource = null;
            TraceGrid.ItemsSource = null;
        }

        private void OnDocumentEdited()
        {
            if (_interpreter != null)
            {
                StopExecution();
            }
        }

        private void OnUiLangChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ComboUiLang.SelectedItem is ComboBoxItem item && item.Tag is string tag)
            {
                if (Enum.TryParse(tag, out UiLanguage lang))
                {
                    LocalizationService.Instance.CurrentLanguage = lang;
                }
            }
        }

        private void OnCodeLangChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ComboCodeLang.SelectedItem is ComboBoxItem item && item.Tag is string tag)
            {
                if (Enum.TryParse(tag, out KeywordLanguage lang))
                {
                    _keywordLanguage = lang;
                    _textualEditor.SetFormatting(_keywordLanguage, _assignOp);
                    _flowchartEditor.SetFormatting(_keywordLanguage, _assignOp);
                }
            }
        }

        private void OnAssignOpChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ComboAssignOp.SelectedItem is ComboBoxItem item && item.Tag is string tag)
            {
                if (Enum.TryParse(tag, out AssignmentOperator op))
                {
                    _assignOp = op;
                    _textualEditor.SetFormatting(_keywordLanguage, _assignOp);
                    _flowchartEditor.SetFormatting(_keywordLanguage, _assignOp);
                }
            }
        }

        // File Actions
        private void OnNewTextualClick(object sender, RoutedEventArgs e)
        {
            LoadDocument(new AlgorithmDocument { Name = "test1", Mode = ProjectMode.Textual }, null);
        }

        private void OnNewFlowchartClick(object sender, RoutedEventArgs e)
        {
            LoadDocument(new AlgorithmDocument { Name = "test1", Mode = ProjectMode.Flowchart }, null);
        }

        private void OnOpenClick(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog
            {
                Filter = "AlgoDZ Project (*.algdz)|*.algdz|All files (*.*)|*.*"
            };
            if (dlg.ShowDialog(this) == true)
            {
                try
                {
                    var doc = ProjectSerializer.LoadFromFile(dlg.FileName);
                    LoadDocument(doc, dlg.FileName);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, ex.Message, Title, MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void OnSaveClick(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(_currentFilePath))
            {
                OnSaveAsClick(sender, e);
                return;
            }
            SaveToPath(_currentFilePath);
        }

        private void OnSaveAsClick(object sender, RoutedEventArgs e)
        {
            var dlg = new SaveFileDialog
            {
                Filter = "AlgoDZ Project (*.algdz)|*.algdz",
                FileName = $"{_document.Name}.algdz"
            };
            if (dlg.ShowDialog(this) == true)
            {
                SaveToPath(dlg.FileName);
            }
        }

        private void SaveToPath(string path)
        {
            if (_document.Mode == ProjectMode.Textual && !_textualEditor.SyncFromFreeTextIfActive()) return;
            try
            {
                ProjectSerializer.SaveToFile(path, _document);
                _currentFilePath = path;
                UpdateModeUi();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, Title, MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void OnExportPngClick(object sender, RoutedEventArgs e)
        {
            if (_document.Mode != ProjectMode.Flowchart) return;
            var dlg = new SaveFileDialog
            {
                Filter = "PNG Image (*.png)|*.png",
                FileName = $"{_document.Name}.png"
            };
            if (dlg.ShowDialog(this) == true)
            {
                try
                {
                    ExportService.ExportElementToPng(_flowchartEditor.PrintableVisual, dlg.FileName);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, ex.Message, Title, MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void OnExportPdfClick(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_document.Mode == ProjectMode.Textual)
                    ExportService.PrintOrExportPdfTextual(_document, _keywordLanguage, _assignOp);
                else
                    ExportService.PrintOrExportPdfVisual(_flowchartEditor.PrintableVisual, $"AlgoDZ - {_document.Name}");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, Title, MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void OnExitClick(object sender, RoutedEventArgs e) => Close();

        // Manual Conversion between Flowchart (LARP) and Textual Algorithm (Algobox)
        private void OnConvertModeClick(object sender, RoutedEventArgs e)
        {
            StopExecution();
            if (_document.Mode == ProjectMode.Flowchart)
            {
                NormalizeEmptyElseFlags(_document.Statements);
                var inferred = TypeChecker.InferVariablesFromFlowchart(_document);
                if (inferred.Count > 0)
                {
                    var dlg = new ConvertTypesDialog(inferred, _keywordLanguage) { Owner = this };
                    if (dlg.ShowDialog() != true) return;
                    _document.Variables = dlg.ConfirmedVariables;
                }
                _document.Mode = ProjectMode.Textual;
            }
            else
            {
                if (!_textualEditor.SyncFromFreeTextIfActive()) return;
                _document.Mode = ProjectMode.Flowchart;
            }

            _textualEditor.SetDocument(_document, _keywordLanguage, _assignOp);
            _flowchartEditor.SetDocument(_document, _keywordLanguage, _assignOp);
            UpdateModeUi();
        }

        private static void NormalizeEmptyElseFlags(List<StatementNode> list)
        {
            foreach (var stmt in list)
            {
                if (stmt is IfStatement ifs)
                {
                    ifs.HasElse = ifs.ElseBranch.Count > 0;
                    NormalizeEmptyElseFlags(ifs.ThenBranch);
                    NormalizeEmptyElseFlags(ifs.ElseBranch);
                }
                else if (stmt is ForStatement fors)
                {
                    NormalizeEmptyElseFlags(fors.Body);
                }
                else if (stmt is WhileStatement whiles)
                {
                    NormalizeEmptyElseFlags(whiles.Body);
                }
            }
        }

        // Validation & Execution
        private bool RunStaticCheck()
        {
            if (_document.Mode == ProjectMode.Textual && !_textualEditor.SyncFromFreeTextIfActive())
                return false;
            var diags = TypeChecker.Validate(_document);
            ShowDiagnostics(diags);
            return !diags.Any(d => d.Severity == DiagnosticSeverity.Error);
        }

        private void OnCheckClick(object sender, RoutedEventArgs e)
        {
            if (RunStaticCheck())
            {
                DiagnosticsList.Items.Clear();
                DiagnosticsList.Items.Add("✓ " + LocalizationService.Instance["MsgCheckOk"]);
            }
        }

        private async void OnRunClick(object sender, RoutedEventArgs e)
        {
            if (_interpreter == null || _interpreter.State == ExecutionState.Completed || _interpreter.State == ExecutionState.Error)
            {
                if (!StartInterpreter()) return;
            }
            else if (_isRunningContinuous && _interpreter.State != ExecutionState.WaitingForInput)
            {
                return;
            }

            if (_interpreter.State == ExecutionState.WaitingForInput)
            {
                _isRunningContinuous = true;
                TxtConsoleInput.Focus();
                return;
            }

            _isRunningContinuous = true;
            await ContinueInterpreterAsync();
        }

        private void OnStepClick(object sender, RoutedEventArgs e)
        {
            if (_interpreter == null || _interpreter.State == ExecutionState.Completed || _interpreter.State == ExecutionState.Error)
            {
                if (!StartInterpreter()) return;
                RefreshDebugUi();
                return;
            }

            _isRunningContinuous = false;
            _runCts?.Cancel();
            if (_interpreter.State == ExecutionState.WaitingForInput)
            {
                TxtConsoleInput.Focus();
                return;
            }

            _interpreter.Step();
            RefreshDebugUi();
            HandleEndOrInputState();
        }

        private void OnStopClick(object sender, RoutedEventArgs e)
        {
            if (_interpreter != null)
            {
                AppendConsole(LocalizationService.Instance["MsgExecStopped"]);
            }
            StopExecution();
        }

        private bool StartInterpreter()
        {
            if (!RunStaticCheck()) return false;

            _runCts?.Cancel();
            _runCts = null;
            _isBatchingConsole = false;
            _pendingConsoleBatch.Clear();
            ConsoleOutputBox.Clear();
            _consoleInlineOpen = false;
            AppendConsole(LocalizationService.Instance["MsgExecStarted"]);
            _interpreter = new StepInterpreter(_document, _keywordLanguage, _assignOp);
            _interpreter.OutputWritten += (text, addNewLine) =>
            {
                _wroteDuringCurrentStep = true;
                AppendConsoleWrite(text, addNewLine);
            };
            _traceColumnsSignature.Clear();
            _traceColumnsMode = null;
            WatchTabControl.SelectedItem = TabTraceLog;
            RefreshDebugUi();
            return true;
        }

        private void OnSpeedChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            _runSpeedLevel = Math.Max(1, Math.Min(5, (int)Math.Round(e.NewValue)));
            UpdateSpeedLabel();
        }

        private void UpdateSpeedLabel()
        {
            if (LblSpeedValue == null) return;
            switch (_runSpeedLevel)
            {
                case 1: LblSpeedValue.Text = "0.25x"; break;
                case 2: LblSpeedValue.Text = "0.5x"; break;
                case 3: LblSpeedValue.Text = "1x"; break;
                case 4: LblSpeedValue.Text = "4x"; break;
                default: LblSpeedValue.Text = "Max"; break;
            }
        }

        private async Task ContinueInterpreterAsync()
        {
            var interp = _interpreter;
            if (interp == null) return;

            _runCts?.Cancel();
            var cts = new CancellationTokenSource();
            _runCts = cts;
            var token = cts.Token;

            int writesInBatch = 0;
            int stepsSinceYield = 0;
            try
            {
                while (!token.IsCancellationRequested &&
                       _isRunningContinuous &&
                       ReferenceEquals(_interpreter, interp) &&
                       (interp.State == ExecutionState.Ready || interp.State == ExecutionState.Paused))
                {
                    int speed = _runSpeedLevel;
                    bool useBatch = speed >= 4;
                    _isBatchingConsole = useBatch;
                    _wroteDuringCurrentStep = false;
                    interp.Step();

                    if (_wroteDuringCurrentStep)
                    {
                        if (!useBatch)
                        {
                            RefreshDebugUi();
                            stepsSinceYield = 0;
                            int delayMs = speed == 1 ? 350 : (speed == 2 ? 150 : 35);
                            await Task.Delay(delayMs, token);
                        }
                        else
                        {
                            writesInBatch++;
                            int maxWritesPerTick = speed == 4 ? 15 : 120;
                            if (writesInBatch >= maxWritesPerTick)
                            {
                                FlushPendingConsoleBatch();
                                RefreshDebugUi();
                                writesInBatch = 0;
                                stepsSinceYield = 0;
                                await Task.Delay(15, token);
                            }
                        }
                    }
                    else
                    {
                        stepsSinceYield++;
                        int maxStepsPerTick = speed >= 5 ? 250 : (speed == 4 ? 60 : 25);
                        if (stepsSinceYield >= maxStepsPerTick)
                        {
                            FlushPendingConsoleBatch();
                            RefreshDebugUi();
                            writesInBatch = 0;
                            stepsSinceYield = 0;
                            await Task.Delay(15, token);
                        }
                    }
                }
            }
            catch (TaskCanceledException)
            {
                _isBatchingConsole = false;
                FlushPendingConsoleBatch();
                return;
            }

            _isBatchingConsole = false;
            FlushPendingConsoleBatch();

            if (!token.IsCancellationRequested && ReferenceEquals(_interpreter, interp))
            {
                if (interp.State != ExecutionState.WaitingForInput)
                {
                    _isRunningContinuous = false;
                }
                RefreshDebugUi();
                HandleEndOrInputState();
            }
        }

        private void HandleEndOrInputState()
        {
            if (_interpreter == null) return;
            var loc = LocalizationService.Instance;
            var kw = KeywordSet.Get(_keywordLanguage);

            if (_interpreter.State == ExecutionState.WaitingForInput)
            {
                LblInputPrompt.Text = string.Format(loc["PromptEnterValueNoType"], "\u200E" + _interpreter.PendingInputVariable + "\u200E");
                InputBarBorder.Visibility = Visibility.Visible;
                TxtConsoleInput.Clear();
                TxtConsoleInput.Focus();
            }
            else
            {
                InputBarBorder.Visibility = Visibility.Collapsed;
                if (_interpreter.State == ExecutionState.Completed)
                {
                    AppendConsole(loc["MsgExecFinished"]);
                    _textualEditor.HighlightDebugStatement(null);
                }
                else if (_interpreter.State == ExecutionState.Error && _interpreter.LastError != null)
                {
                    ShowDiagnostics(new List<DiagnosticMessage> { _interpreter.LastError });
                    AppendConsole(loc["ConsoleErrorPrefix"] + loc.FormatDiagnostic(_interpreter.LastError));
                }
            }
        }

        private void OnConsoleInputKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                OnSendInputClick(sender, e);
                e.Handled = true;
            }
        }

        private async void OnSendInputClick(object sender, RoutedEventArgs e)
        {
            if (_interpreter == null || _interpreter.State != ExecutionState.WaitingForInput) return;

            string raw = TxtConsoleInput.Text;
            string varName = _interpreter.PendingInputVariable;
            if (!_interpreter.ProvideInput(raw, out var err))
            {
                ShowDiagnostics(new List<DiagnosticMessage> { err });
                MessageBox.Show(this, LocalizationService.Instance.FormatDiagnostic(err), Title, MessageBoxButton.OK, MessageBoxImage.Warning);
                TxtConsoleInput.SelectAll();
                TxtConsoleInput.Focus();
                return;
            }

            AppendConsole($"\u200E> {varName} = {raw}");
            InputBarBorder.Visibility = Visibility.Collapsed;
            RefreshDebugUi();

            if (_isRunningContinuous)
            {
                await ContinueInterpreterAsync();
            }
            else
            {
                HandleEndOrInputState();
            }
        }

        private void StopExecution()
        {
            _runCts?.Cancel();
            _runCts = null;
            _isBatchingConsole = false;
            _pendingConsoleBatch.Clear();
            _interpreter = null;
            _isRunningContinuous = false;
            InputBarBorder.Visibility = Visibility.Collapsed;
            HighlightActive(null);
            _flowchartEditor.ClearExecutionPath();
        }

        private void RefreshDebugUi()
        {
            if (_interpreter == null) return;
            var kw = KeywordSet.Get(_keywordLanguage);

            _textualEditor.HighlightDebugStatement(_interpreter.ActiveStatementId);
            _flowchartEditor.SetExecutionPath(_interpreter.GetExecutionPathSnapshot());

            WatchGrid.ItemsSource = _interpreter.GetWatchSnapshot()
                .Select(w => new
                {
                    w.Name,
                    TypeLabel = w.Type == DataType.Unknown ? "—" : kw.FormatType(w.Type),
                    w.Value
                }).ToList();

            // Keep TraceGrid snappy even during very long / infinite loops
            RefreshTraceGrid();
        }

        private sealed class TraceCellData
        {
            public string Text { get; set; }
            public Brush Background { get; set; }
            public Brush Foreground { get; set; }
            public FontWeight FontWeight { get; set; }
        }

        private sealed class TraceRowData
        {
            public int StepNumber { get; set; }
            public string LineLabel { get; set; }
            public List<TraceCellData> Cells { get; set; } = new List<TraceCellData>();
        }

        private static readonly Brush TraceChangedBg = new SolidColorBrush(Color.FromRgb(220, 252, 231));
        private static readonly Brush TraceChangedFg = new SolidColorBrush(Color.FromRgb(22, 101, 52));
        private static readonly Brush TraceNormalFg = new SolidColorBrush(Color.FromRgb(30, 41, 59));

        private void EnsureTraceGridColumns(List<string> varNames, ProjectMode mode)
        {
            bool sameCols = _traceColumnsMode == mode &&
                            _traceColumnsSignature.Count == varNames.Count &&
                            _traceColumnsSignature.SequenceEqual(varNames, StringComparer.OrdinalIgnoreCase);
            if (sameCols && TraceGrid.Columns.Count > 0) return;

            _traceColumnsSignature = new List<string>(varNames);
            _traceColumnsMode = mode;
            TraceGrid.Columns.Clear();

            var centerTextStyle = new Style(typeof(TextBlock));
            centerTextStyle.Setters.Add(new Setter(TextBlock.HorizontalAlignmentProperty, HorizontalAlignment.Center));
            centerTextStyle.Setters.Add(new Setter(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center));
            centerTextStyle.Setters.Add(new Setter(TextBlock.PaddingProperty, new Thickness(4, 2, 4, 2)));

            var headerCenterStyle = new Style(typeof(DataGridColumnHeader));
            headerCenterStyle.Setters.Add(new Setter(HorizontalContentAlignmentProperty, HorizontalAlignment.Center));
            headerCenterStyle.Setters.Add(new Setter(FontWeightProperty, FontWeights.Bold));

            TraceGrid.Columns.Add(new DataGridTextColumn
            {
                Header = "#",
                Binding = new Binding("StepNumber"),
                Width = new DataGridLength(36),
                ElementStyle = centerTextStyle,
                HeaderStyle = headerCenterStyle
            });

            TraceGrid.Columns.Add(new DataGridTextColumn
            {
                Header = mode == ProjectMode.Textual ? "L" : LocalizationService.Instance["ColAction"],
                Binding = new Binding("LineLabel"),
                Width = mode == ProjectMode.Textual ? new DataGridLength(40) : new DataGridLength(96),
                ElementStyle = centerTextStyle,
                HeaderStyle = headerCenterStyle
            });

            for (int i = 0; i < varNames.Count; i++)
            {
                int colIndex = i;
                var borderFactory = new FrameworkElementFactory(typeof(Border));
                borderFactory.SetBinding(Border.BackgroundProperty, new Binding($"Cells[{colIndex}].Background"));
                borderFactory.SetValue(Border.PaddingProperty, new Thickness(4, 2, 4, 2));

                var textFactory = new FrameworkElementFactory(typeof(TextBlock));
                textFactory.SetBinding(TextBlock.TextProperty, new Binding($"Cells[{colIndex}].Text"));
                textFactory.SetBinding(TextBlock.ForegroundProperty, new Binding($"Cells[{colIndex}].Foreground"));
                textFactory.SetBinding(TextBlock.FontWeightProperty, new Binding($"Cells[{colIndex}].FontWeight"));
                textFactory.SetValue(TextBlock.HorizontalAlignmentProperty, HorizontalAlignment.Center);
                textFactory.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
                borderFactory.AppendChild(textFactory);

                var template = new DataTemplate { VisualTree = borderFactory };
                TraceGrid.Columns.Add(new DataGridTemplateColumn
                {
                    Header = varNames[i],
                    CellTemplate = template,
                    MinWidth = 48,
                    Width = new DataGridLength(1, DataGridLengthUnitType.Star),
                    HeaderStyle = headerCenterStyle
                });
            }
        }

        private void RefreshTraceGrid()
        {
            if (_interpreter == null || _document == null) return;

            var varNames = _interpreter.GetTrackedVariableNames();
            EnsureTraceGridColumns(varNames, _document.Mode);

            int total = _interpreter.Trace.Count;
            var entries = total > 300
                ? _interpreter.Trace.Skip(total - 300).ToList()
                : _interpreter.Trace;

            var rows = new List<TraceRowData>(entries.Count);
            foreach (var e in entries)
            {
                var row = new TraceRowData
                {
                    StepNumber = e.StepNumber,
                    LineLabel = _document.Mode == ProjectMode.Textual
                        ? (e.LineNumber.HasValue ? e.LineNumber.Value.ToString() : "")
                        : (e.FlowchartLabel ?? e.Action ?? "")
                };

                foreach (var vName in varNames)
                {
                    string val = null;
                    bool hasVal = e.VariableSnapshot != null && e.VariableSnapshot.TryGetValue(vName, out val);
                    bool changed = !string.IsNullOrEmpty(e.VariableName) &&
                                   e.VariableName.Equals(vName, StringComparison.OrdinalIgnoreCase);

                    row.Cells.Add(new TraceCellData
                    {
                        Text = hasVal ? val : string.Empty,
                        Background = changed ? TraceChangedBg : Brushes.Transparent,
                        Foreground = changed ? TraceChangedFg : TraceNormalFg,
                        FontWeight = changed ? FontWeights.Bold : FontWeights.Normal
                    });
                }
                rows.Add(row);
            }

            TraceGrid.ItemsSource = rows;
            if (rows.Count > 0)
            {
                TraceGrid.ScrollIntoView(rows[rows.Count - 1]);
            }
        }

        private void HighlightActive(string stmtId)
        {
            _textualEditor.HighlightDebugStatement(stmtId);
            _flowchartEditor.HighlightDebugStatement(stmtId);
        }

        private void AppendConsole(string text)
        {
            FlushPendingConsoleBatch();
            if (!string.IsNullOrEmpty(ConsoleOutputBox.Text))
                ConsoleOutputBox.AppendText(Environment.NewLine);
            ConsoleOutputBox.AppendText(text);
            _consoleInlineOpen = false;
            ConsoleOutputBox.ScrollToEnd();
        }

        private void AppendConsoleWrite(string text, bool addNewLine)
        {
            if (_isBatchingConsole)
            {
                bool hasExisting = _pendingConsoleBatch.Length > 0 || !string.IsNullOrEmpty(ConsoleOutputBox.Text);
                if (!_consoleInlineOpen && hasExisting)
                    _pendingConsoleBatch.Append(Environment.NewLine);
                _pendingConsoleBatch.Append(text);
                _consoleInlineOpen = !addNewLine;
                return;
            }

            if (ConsoleOutputBox.Text.Length > 40000)
            {
                ConsoleOutputBox.Text = ConsoleOutputBox.Text.Substring(ConsoleOutputBox.Text.Length - 20000);
            }
            if (!_consoleInlineOpen && !string.IsNullOrEmpty(ConsoleOutputBox.Text))
                ConsoleOutputBox.AppendText(Environment.NewLine);
            ConsoleOutputBox.AppendText(text);
            _consoleInlineOpen = !addNewLine;
            ConsoleOutputBox.ScrollToEnd();
        }

        private void FlushPendingConsoleBatch()
        {
            if (_pendingConsoleBatch.Length == 0) return;
            string chunk = _pendingConsoleBatch.ToString();
            _pendingConsoleBatch.Clear();
            if (ConsoleOutputBox.Text.Length + chunk.Length > 40000)
            {
                string combined = ConsoleOutputBox.Text + chunk;
                ConsoleOutputBox.Text = combined.Length > 20000
                    ? combined.Substring(combined.Length - 20000)
                    : combined;
            }
            else
            {
                ConsoleOutputBox.AppendText(chunk);
            }
            ConsoleOutputBox.ScrollToEnd();
        }

        private void ShowDiagnostics(List<DiagnosticMessage> diagnostics)
        {
            var loc = LocalizationService.Instance;
            DiagnosticsList.Items.Clear();

            // Resolve missing line numbers from StatementId in Textual mode
            Dictionary<string, int> stmtLineMap = null;
            if (_document != null && _document.Mode == ProjectMode.Textual)
            {
                stmtLineMap = new Dictionary<string, int>();
                foreach (var fl in AlgorithmFormatter.FormatLines(_document, _keywordLanguage, _assignOp))
                {
                    if (!string.IsNullOrEmpty(fl.StatementId) && !stmtLineMap.ContainsKey(fl.StatementId))
                    {
                        stmtLineMap[fl.StatementId] = fl.LineNumber;
                    }
                }
            }

            string firstErrorStmtId = null;
            foreach (var d in diagnostics)
            {
                if (!d.LineNumber.HasValue && !string.IsNullOrEmpty(d.StatementId) &&
                    stmtLineMap != null && stmtLineMap.TryGetValue(d.StatementId, out int ln))
                {
                    d.LineNumber = ln;
                }
                if (firstErrorStmtId == null && d.Severity == DiagnosticSeverity.Error && !string.IsNullOrEmpty(d.StatementId))
                {
                    firstErrorStmtId = d.StatementId;
                }

                string icon = d.Severity == DiagnosticSeverity.Error ? "✖ " : "⚠ ";
                var item = new ListBoxItem
                {
                    Content = icon + loc.FormatDiagnostic(d),
                    Tag = d,
                    Foreground = d.Severity == DiagnosticSeverity.Error
                        ? new SolidColorBrush(Color.FromRgb(185, 28, 28))
                        : new SolidColorBrush(Color.FromRgb(180, 83, 9)),
                    Cursor = !string.IsNullOrEmpty(d.StatementId) ? Cursors.Hand : Cursors.Arrow
                };
                DiagnosticsList.Items.Add(item);
            }

            if (_document != null && _document.Mode == ProjectMode.Textual)
            {
                _textualEditor.HighlightErrorStatement(firstErrorStmtId);
            }
            else if (_document != null && _document.Mode == ProjectMode.Flowchart && !string.IsNullOrEmpty(firstErrorStmtId))
            {
                _flowchartEditor.HighlightDebugStatement(firstErrorStmtId);
            }
        }

        private void OnDiagnosticSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (DiagnosticsList.SelectedItem is ListBoxItem item && item.Tag is DiagnosticMessage d && !string.IsNullOrEmpty(d.StatementId))
            {
                if (_document != null && _document.Mode == ProjectMode.Textual)
                    _textualEditor.HighlightErrorStatement(d.StatementId);
                else if (_document != null && _document.Mode == ProjectMode.Flowchart)
                    _flowchartEditor.HighlightDebugStatement(d.StatementId);
            }
        }

        private void OnDiagnosticDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (DiagnosticsList.SelectedItem is ListBoxItem item && item.Tag is DiagnosticMessage d && !string.IsNullOrEmpty(d.StatementId))
            {
                if (_document != null && _document.Mode == ProjectMode.Textual)
                    _textualEditor.EditStatementById(d.StatementId);
            }
        }
    }
}
