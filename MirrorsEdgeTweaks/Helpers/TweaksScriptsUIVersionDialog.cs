using Avalonia;
using global::Avalonia.Controls;
using global::Avalonia.Layout;
using global::Avalonia.Media;
using DialogHostAvalonia;

namespace MirrorsEdgeTweaks.Helpers
{
    // Dialog asking the user which Tweaks Scripts UI variant to install
    // (Regular vs MEMM-Compatible). Returns true for MEMM, false for Regular, null on cancel.
    public class TweaksScriptsUIVersionDialog : UserControl
    {
        public TweaksScriptsUIVersionDialog()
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
                Text = "Select Version",
                FontSize = 18,
                FontWeight = FontWeight.Bold,
                Margin = new global::Avalonia.Thickness(0, 0, 0, 16)
            };

            var messageText = new TextBlock
            {
                Text = "Which version of Tweaks Scripts UI would you like to install?",
                TextWrapping = global::Avalonia.Media.TextWrapping.Wrap,
                Margin = new global::Avalonia.Thickness(0, 0, 0, 16),
                MaxWidth = 450
            };

            var buttonPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };

            var regularButton = new Button
            {
                Content = "Regular",
                Margin = new global::Avalonia.Thickness(0, 0, 8, 0)
            };
            regularButton.Click += (s, e) => DialogHost.Close("RootDialog", false);

            var memmButton = new Button
            {
                Content = "MEMM-Compatible",
                Margin = new global::Avalonia.Thickness(0, 0, 8, 0)
            };
            memmButton.Click += (s, e) => DialogHost.Close("RootDialog", true);

            var cancelButton = new Button
            {
                Content = "Cancel"
            };
            cancelButton.Classes.Add("Outline");
            cancelButton.Click += (s, e) => DialogHost.Close("RootDialog", null);

            buttonPanel.Children.Add(regularButton);
            buttonPanel.Children.Add(memmButton);
            buttonPanel.Children.Add(cancelButton);

            stackPanel.Children.Add(titleText);
            stackPanel.Children.Add(messageText);
            stackPanel.Children.Add(buttonPanel);

            border.Child = stackPanel;
            Content = border;
        }
    }
}
