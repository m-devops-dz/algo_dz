using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AlgoDZ.Core.Ast;
using AlgoDZ.Core.Syntax;

namespace AlgoDZ.App.Services
{
    public static class ExportService
    {
        public static void ExportElementToPng(FrameworkElement element, string filePath)
        {
            if (element == null) throw new ArgumentNullException(nameof(element));

            element.UpdateLayout();
            double width = Math.Max(element.ActualWidth, element.Width);
            double height = Math.Max(element.ActualHeight, element.Height);
            if (double.IsNaN(width) || width < 10) width = 800;
            if (double.IsNaN(height) || height < 10) height = 600;

            // WPF attaches an internal horizontal mirror transform when a child switches FlowDirection
            // relative to its parent (e.g. LTR flowchart canvas inside an RTL Arabic window).
            // VisualBrush captures that mirror transform, so cancel it out when rendering standalone.
            bool isMirroredByFlowFlip = false;
            if (VisualTreeHelper.GetParent(element) is FrameworkElement parentFe)
            {
                isMirroredByFlowFlip = parentFe.FlowDirection != element.FlowDirection;
            }

            var rtb = new RenderTargetBitmap((int)Math.Ceiling(width * 2), (int)Math.Ceiling(height * 2), 192, 192, PixelFormats.Pbgra32);
            var dv = new DrawingVisual();
            using (var ctx = dv.RenderOpen())
            {
                ctx.DrawRectangle(Brushes.White, null, new Rect(0, 0, width, height));
                if (isMirroredByFlowFlip)
                {
                    ctx.PushTransform(new ScaleTransform(-1, 1, width / 2.0, 0));
                }
                ctx.DrawRectangle(new VisualBrush(element), null, new Rect(0, 0, width, height));
                if (isMirroredByFlowFlip)
                {
                    ctx.Pop();
                }
            }
            rtb.Render(dv);

            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(rtb));
            using (var fs = File.Create(filePath))
            {
                encoder.Save(fs);
            }
        }

        public static void PrintOrExportPdfTextual(AlgorithmDocument doc, KeywordLanguage lang, AssignmentOperator assignOp)
        {
            var dlg = new PrintDialog();
            if (dlg.ShowDialog() != true) return;

            var flowDoc = new FlowDocument
            {
                PagePadding = new Thickness(48),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 13,
                ColumnWidth = double.PositiveInfinity
            };

            var titlePara = new Paragraph(new Run($"AlgoDZ — {doc.Name}"))
            {
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 18,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(30, 90, 168)),
                Margin = new Thickness(0, 0, 0, 16)
            };
            flowDoc.Blocks.Add(titlePara);

            string formatted = AlgorithmFormatter.FormatDocument(doc, lang, assignOp);
            var codePara = new Paragraph(new Run(formatted))
            {
                Background = new SolidColorBrush(Color.FromRgb(248, 250, 252)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(200, 210, 220)),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(14)
            };
            flowDoc.Blocks.Add(codePara);

            IDocumentPaginatorSource idp = flowDoc;
            dlg.PrintDocument(idp.DocumentPaginator, $"AlgoDZ - {doc.Name}");
        }

        public static void PrintOrExportPdfVisual(FrameworkElement visual, string jobTitle)
        {
            var dlg = new PrintDialog();
            if (dlg.ShowDialog() != true) return;
            dlg.PrintVisual(visual, jobTitle);
        }
    }
}
