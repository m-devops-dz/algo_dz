using System;
using System.Windows;
using System.Windows.Controls;
using AlgoDZ.App.Localization;
using AlgoDZ.Core.Ast;
using AlgoDZ.Core.Syntax;

namespace AlgoDZ.App.Views.Dialogs
{
    public sealed class DeclarationDialog : Window
    {
        private readonly TextBox _nameBox;
        private readonly ComboBox _typeCombo;
        private readonly TextBox _valueBox;
        private readonly bool _isConstant;

        public string DeclName => _nameBox.Text.Trim();
        public DataType SelectedType => (DataType)_typeCombo.SelectedValue;
        public string RawValue => _valueBox?.Text.Trim() ?? "0";

        public DeclarationDialog(bool isConstant, KeywordLanguage kwLang, string initialName = "", DataType initialType = DataType.Integer, string initialValue = "0")
        {
            _isConstant = isConstant;
            var loc = LocalizationService.Instance;
            var kw = KeywordSet.Get(kwLang);

            Title = isConstant ? loc["BtnAddConst"] : loc["BtnAddVar"];
            Width = 380;
            SizeToContent = SizeToContent.Height;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ResizeMode = ResizeMode.NoResize;
            FlowDirection = loc.FlowDirection;
            Background = System.Windows.Media.Brushes.WhiteSmoke;

            var root = new StackPanel { Margin = new Thickness(16) };

            root.Children.Add(new TextBlock
            {
                Text = isConstant ? loc["LblConstName"] : loc["LblVarName"],
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 4)
            });

            _nameBox = new TextBox
            {
                Text = initialName,
                FontSize = 14,
                Padding = new Thickness(6, 4, 6, 4),
                FlowDirection = FlowDirection.LeftToRight,
                Margin = new Thickness(0, 0, 0, 12)
            };
            root.Children.Add(_nameBox);

            root.Children.Add(new TextBlock
            {
                Text = loc["LblVarType"],
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 4)
            });

            _typeCombo = new ComboBox
            {
                DisplayMemberPath = "Label",
                SelectedValuePath = "Type",
                FontSize = 13,
                Padding = new Thickness(6, 4, 6, 4),
                Margin = new Thickness(0, 0, 0, 12)
            };
            _typeCombo.ItemsSource = new[]
            {
                new { Type = DataType.Integer, Label = $"{kw.TypeInteger} (صحيح / Integer)" },
                new { Type = DataType.Real, Label = $"{kw.TypeReal} (حقيقي / Real)" },
                new { Type = DataType.String, Label = $"{kw.TypeString} (سلسلة / String)" },
                new { Type = DataType.Char, Label = $"{kw.TypeChar} (حرف / Char)" },
                new { Type = DataType.Boolean, Label = $"{kw.TypeBoolean} (منطقي / Boolean)" }
            };
            _typeCombo.SelectedValue = initialType;
            root.Children.Add(_typeCombo);

            if (isConstant)
            {
                root.Children.Add(new TextBlock
                {
                    Text = loc["LblExpression"],
                    FontWeight = FontWeights.SemiBold,
                    Margin = new Thickness(0, 0, 0, 4)
                });
                _valueBox = new TextBox
                {
                    Text = initialValue,
                    FontSize = 14,
                    Padding = new Thickness(6, 4, 6, 4),
                    FlowDirection = FlowDirection.LeftToRight,
                    Margin = new Thickness(0, 0, 0, 12)
                };
                root.Children.Add(_valueBox);
            }

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 8, 0, 0)
            };

            var okBtn = new Button
            {
                Content = loc["BtnOk"],
                Width = 90,
                Height = 30,
                IsDefault = true,
                Margin = new Thickness(4, 0, 4, 0)
            };
            okBtn.Click += (s, e) =>
            {
                var validation = IdentifierValidator.Validate(_nameBox.Text);
                if (!validation.IsValid)
                {
                    string msg = loc.FormatMessage(validation.MessageKey, validation.FallbackMessage, validation.Args);
                    MessageBox.Show(this, msg, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
                    _nameBox.Focus();
                    _nameBox.SelectAll();
                    return;
                }
                DialogResult = true;
            };

            var cancelBtn = new Button
            {
                Content = loc["BtnCancel"],
                Width = 90,
                Height = 30,
                IsCancel = true,
                Margin = new Thickness(4, 0, 4, 0)
            };

            buttons.Children.Add(okBtn);
            buttons.Children.Add(cancelBtn);
            root.Children.Add(buttons);

            Content = root;
            Loaded += (s, e) => { _nameBox.Focus(); _nameBox.SelectAll(); };
        }
    }
}
