using Avalonia;
using global::Avalonia.Controls;
using global::Avalonia.Controls.Documents;
using global::Avalonia.Input;
using global::Avalonia.Layout;
using global::Avalonia.Media;
using DialogHostAvalonia;
using MirrorsEdgeTweaks.Services;
using System.Text.RegularExpressions;

namespace MirrorsEdgeTweaks.Helpers
{
    public class MessageDialog : UserControl
    {
        public MessageDialog(string title, string message, DialogMessageType messageType)
        {
            var border = new Border
            {
                BorderBrush = Brushes.LightGray,
                BorderThickness = new global::Avalonia.Thickness(1),
                CornerRadius = new CornerRadius(8),
                Background = Brushes.White,
                Padding = new global::Avalonia.Thickness(20),
                MaxWidth = 500,
                MinWidth = 300
            };

            var stackPanel = new StackPanel();

            var titleText = new TextBlock
            {
                Text = title,
                FontSize = 18,
                FontWeight = FontWeight.Bold,
                Margin = new global::Avalonia.Thickness(0, 0, 0, 16)
            };

            var messageText = new TextBlock
            {
                TextWrapping = global::Avalonia.Media.TextWrapping.Wrap,
                Margin = new global::Avalonia.Thickness(0, 0, 0, 16),
                MaxWidth = 450
            };

            ParseAndAddInlines(messageText, message);

            var okButton = new Button
            {
                Content = "OK",
                HorizontalAlignment = HorizontalAlignment.Right
            };
            okButton.Click += (s, e) => DialogHost.Close("RootDialog", null);

            stackPanel.Children.Add(titleText);
            stackPanel.Children.Add(messageText);
            stackPanel.Children.Add(okButton);

            border.Child = stackPanel;
            Content = border;
        }

        // NOTE: Avalonia has no Documents.Hyperlink type (unlike WPF), so clickable URLs are
        // reimplemented via an InlineUIContainer hosting a small clickable TextBlock (blue,
        // underlined, hand cursor) that opens the link on PointerPressed - a simplification of the
        // WPF Hyperlink/RequestNavigate approach rather than a literal port.
        private static void ParseAndAddInlines(TextBlock textBlock, string message)
        {
            string urlPattern = @"(https?://[^\s]+)";
            var matches = Regex.Matches(message, urlPattern);

            if (matches.Count == 0)
            {
                textBlock.Text = message;
                return;
            }

            int lastIndex = 0;
            foreach (Match match in matches)
            {
                if (match.Index > lastIndex)
                {
                    string textBefore = message.Substring(lastIndex, match.Index - lastIndex);
                    textBlock.Inlines!.Add(new Run(textBefore));
                }

                string url = match.Value;
                var linkText = new TextBlock
                {
                    Text = url,
                    Foreground = Brushes.RoyalBlue,
                    TextDecorations = global::Avalonia.Media.TextDecorations.Underline,
                    Cursor = new Cursor(StandardCursorType.Hand)
                };
                linkText.PointerPressed += (s, e) =>
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = url,
                        UseShellExecute = true
                    });
                    e.Handled = true;
                };
                textBlock.Inlines!.Add(new InlineUIContainer(linkText));

                lastIndex = match.Index + match.Length;
            }

            if (lastIndex < message.Length)
            {
                string textAfter = message.Substring(lastIndex);
                textBlock.Inlines!.Add(new Run(textAfter));
            }
        }
    }
}
