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
    /// <summary>
    /// Dialog for the LARP Parallelogram (Input/Output) template:
    /// lets the student pick READ or WRITE and enter/select the variable or expression.
    /// </summary>
    public sealed class FlowchartIoDialog : Window
    {
        private readonly RadioButton _readRadio;
        private readonly RadioButton _writeRadio;
        private readonly StackPanel _readPanel;
        private readonly StackPanel _writePanel;
        private readonly ComboBox _readVarCombo;
        private readonly ObservableCollection<string> _writeItems = new ObservableCollection<string>();
        private readonly ListBox _writeListBox;
        private readonly TextBox _writeInputBox;
        private readonly CheckBox _writeAddNewLineCheck;
        private readonly List<string> _availableVars;
        private int _editingWriteIndex = -1;

        public StatementNode ResultStatement { get; private set; }

        public FlowchartIoDialog(IEnumerable<string> availableVars, KeywordLanguage kwLang)
        {
            _availableVars = (availableVars ?? Enumerable.Empty<string>()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var loc = LocalizationService.Instance;
            var kw = KeywordSet.Get(kwLang);

            Title = $"{kw.Read.ToUpperInvariant()} / {kw.Write.ToUpperInvariant()}";
            Width = 560;
            SizeToContent = SizeToContent.Height;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ResizeMode = ResizeMode.NoResize;
            FlowDirection = loc.FlowDirection;
            Background = new SolidColorBrush(Color.FromRgb(246, 248, 250));

            var root = new StackPanel { Margin = new Thickness(16) };

            // Mode toggle: READ vs WRITE
            var togglePanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 0, 0, 12)
            };

            _readRadio = new RadioButton
            {
                Content = $"{kw.Read.ToUpperInvariant()} — {loc["InsRead"]}",
                IsChecked = true,
                FontWeight = FontWeights.SemiBold,
                FontSize = 13,
                Margin = new Thickness(0, 0, 20, 0)
            };
            _writeRadio = new RadioButton
            {
                Content = $"{kw.Write.ToUpperInvariant()} — {loc["InsWrite"]}",
                FontWeight = FontWeights.SemiBold,
                FontSize = 13
            };
            togglePanel.Children.Add(_readRadio);
            togglePanel.Children.Add(_writeRadio);
            root.Children.Add(togglePanel);

            // READ panel
            _readPanel = new StackPanel();
            _readPanel.Children.Add(new TextBlock
            {
                Text = loc["LblVarName"],
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 4)
            });
            _readVarCombo = new ComboBox
            {
                IsEditable = true,
                FontSize = 14,
                FontFamily = new FontFamily("Consolas"),
                Padding = new Thickness(6, 4, 6, 4),
                FlowDirection = FlowDirection.LeftToRight
            };
            foreach (var v in _availableVars) _readVarCombo.Items.Add(v);
            _readVarCombo.Text = _availableVars.FirstOrDefault() ?? "x";
            _readPanel.Children.Add(_readVarCombo);
            root.Children.Add(_readPanel);

            // WRITE panel
            _writePanel = new StackPanel { Visibility = Visibility.Collapsed };
            _writePanel.Children.Add(new TextBlock
            {
                Text = loc["LblWriteItems"],
                FontWeight = FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 6)
            });

            _writeListBox = new ListBox
            {
                ItemsSource = _writeItems,
                Height = 85,
                FontFamily = new FontFamily("Consolas"),
                FontSize = 13,
                FlowDirection = FlowDirection.LeftToRight,
                Margin = new Thickness(0, 0, 0, 8)
            };
            _writePanel.Children.Add(_writeListBox);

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

            _writeInputBox = new TextBox
            {
                FontFamily = new FontFamily("Consolas"),
                FontSize = 13,
                Padding = new Thickness(6, 4, 6, 4),
                FlowDirection = FlowDirection.LeftToRight
            };
            _writeInputBox.KeyDown += (s, e) =>
            {
                if (e.Key == System.Windows.Input.Key.Enter && _editingWriteIndex >= 0)
                {
                    commitEdit();
                    e.Handled = true;
                }
            };
            inputRow.Children.Add(_writeInputBox);
            _writePanel.Children.Add(inputRow);

            // Variable chips for quick click in WRITE
            if (_availableVars.Count > 0)
            {
                var chips = new WrapPanel { FlowDirection = FlowDirection.LeftToRight, Margin = new Thickness(0, 2, 0, 4) };
                foreach (var v in _availableVars)
                {
                    var chip = new Button
                    {
                        Content = v,
                        FontFamily = new FontFamily("Consolas"),
                        FontSize = 12,
                        Padding = new Thickness(7, 2, 7, 2),
                        Margin = new Thickness(2),
                        Background = new SolidColorBrush(Color.FromRgb(227, 242, 253)),
                        Foreground = new SolidColorBrush(Color.FromRgb(13, 71, 161))
                    };
                    chip.Click += (s, e) =>
                    {
                        _writeInputBox.Text += v;
                        _writeInputBox.CaretIndex = _writeInputBox.Text.Length;
                        _writeInputBox.Focus();
                    };
                    chips.Children.Add(chip);
                }
                _writePanel.Children.Add(chips);
            }

            _writeAddNewLineCheck = new CheckBox
            {
                Content = loc["LblAddNewLine"],
                IsChecked = true,
                Margin = new Thickness(0, 8, 0, 0),
                FontSize = 13
            };
            _writePanel.Children.Add(_writeAddNewLineCheck);

            root.Children.Add(_writePanel);

            _readRadio.Checked += (s, e) =>
            {
                _readPanel.Visibility = Visibility.Visible;
                _writePanel.Visibility = Visibility.Collapsed;
            };
            _writeRadio.Checked += (s, e) =>
            {
                _readPanel.Visibility = Visibility.Collapsed;
                _writePanel.Visibility = Visibility.Visible;
            };

            // OK / Cancel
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
                if (_readRadio.IsChecked == true)
                {
                    string v = _readVarCombo.Text.Trim();
                    var validation = IdentifierValidator.Validate(v);
                    if (!validation.IsValid)
                    {
                        string msg = loc.FormatMessage(validation.MessageKey, validation.FallbackMessage, validation.Args);
                        MessageBox.Show(this, msg, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
                        _readVarCombo.Focus();
                        return;
                    }
                    ResultStatement = new ReadStatement { VariableName = v };
                    DialogResult = true;
                }
                else
                {
                    if (!string.IsNullOrWhiteSpace(_writeInputBox.Text))
                    {
                        string pending = _writeInputBox.Text.Trim();
                        if (_editingWriteIndex >= 0 && _editingWriteIndex < _writeItems.Count)
                            _writeItems[_editingWriteIndex] = pending;
                        else
                            _writeItems.Add(pending);
                    }
                    if (_writeItems.Count == 0) return;
                    ResultStatement = new WriteStatement
                    {
                        Expressions = _writeItems.ToList(),
                        AddNewLine = _writeAddNewLineCheck.IsChecked == true
                    };
                    DialogResult = true;
                }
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
    }
}
