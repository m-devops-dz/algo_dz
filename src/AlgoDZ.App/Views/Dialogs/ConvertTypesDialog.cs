using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AlgoDZ.App.Localization;
using AlgoDZ.Core.Ast;
using AlgoDZ.Core.Syntax;

namespace AlgoDZ.App.Views.Dialogs
{
    public sealed class ConvertTypesDialog : Window
    {
        private readonly List<(VariableDeclaration Decl, ComboBox Combo)> _rows = new List<(VariableDeclaration, ComboBox)>();

        public List<VariableDeclaration> ConfirmedVariables =>
            _rows.Select(r => new VariableDeclaration
            {
                Id = r.Decl.Id,
                Name = r.Decl.Name,
                Type = (DataType)r.Combo.SelectedValue
            }).ToList();

        public ConvertTypesDialog(List<VariableDeclaration> inferredVars, KeywordLanguage kwLang)
        {
            var loc = LocalizationService.Instance;
            var kw = KeywordSet.Get(kwLang);

            Title = loc["DlgConvertTitle"];
            Width = 460;
            SizeToContent = SizeToContent.Height;
            MaxHeight = 520;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            FlowDirection = loc.FlowDirection;
            Background = Brushes.WhiteSmoke;

            var root = new DockPanel { Margin = new Thickness(16) };

            var hint = new TextBlock
            {
                Text = loc["DlgConvertHint"],
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 12),
                FontSize = 13
            };
            DockPanel.SetDock(hint, Dock.Top);
            root.Children.Add(hint);

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 12, 0, 0)
            };
            var okBtn = new Button { Content = loc["BtnOk"], Width = 96, Height = 32, IsDefault = true, Margin = new Thickness(4, 0, 4, 0) };
            okBtn.Click += (s, e) => DialogResult = true;
            var cancelBtn = new Button { Content = loc["BtnCancel"], Width = 96, Height = 32, IsCancel = true, Margin = new Thickness(4, 0, 4, 0) };
            buttons.Children.Add(okBtn);
            buttons.Children.Add(cancelBtn);
            DockPanel.SetDock(buttons, Dock.Bottom);
            root.Children.Add(buttons);

            var typeOptions = new[]
            {
                new { Type = DataType.Integer, Label = $"{kw.TypeInteger} (صحيح)" },
                new { Type = DataType.Real, Label = $"{kw.TypeReal} (حقيقي)" },
                new { Type = DataType.String, Label = $"{kw.TypeString} (سلسلة)" },
                new { Type = DataType.Char, Label = $"{kw.TypeChar} (حرف)" },
                new { Type = DataType.Boolean, Label = $"{kw.TypeBoolean} (منطقي)" }
            };

            var listPanel = new StackPanel();
            foreach (var v in inferredVars)
            {
                var row = new Grid { Margin = new Thickness(0, 4, 0, 4) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(140) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                var nameLbl = new TextBlock
                {
                    Text = v.Name,
                    FontFamily = new FontFamily("Consolas"),
                    FontWeight = FontWeights.Bold,
                    FontSize = 14,
                    VerticalAlignment = VerticalAlignment.Center,
                    FlowDirection = FlowDirection.LeftToRight
                };
                Grid.SetColumn(nameLbl, 0);
                row.Children.Add(nameLbl);

                var cb = new ComboBox
                {
                    ItemsSource = typeOptions,
                    DisplayMemberPath = "Label",
                    SelectedValuePath = "Type",
                    SelectedValue = v.Type == DataType.Unknown ? DataType.Real : v.Type,
                    FontSize = 13,
                    Padding = new Thickness(6, 4, 6, 4)
                };
                Grid.SetColumn(cb, 1);
                row.Children.Add(cb);

                _rows.Add((v, cb));
                listPanel.Children.Add(row);
            }

            var scroll = new ScrollViewer
            {
                Content = listPanel,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                MaxHeight = 280
            };
            root.Children.Add(scroll);

            Content = root;
        }
    }
}
