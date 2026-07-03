using Avalonia;
using global::Avalonia.Controls;
using global::Avalonia.Layout;
using global::Avalonia.Media;
using DialogHostAvalonia;

namespace MirrorsEdgeTweaks.Helpers
{
    // NOTE: WPF's DialogHost.CloseDialogCommand was a static RoutedCommand executed against any
    // element in the dialog's visual tree. DialogHost.Avalonia's CloseDialogCommand is an instance
    // property on the DialogHost control itself, which these code-behind-only dialogs (built up in
    // pure C#, with no XAML/RelativeSource binding available) have no direct reference to. Ported to
    // the equivalent static DialogHost.Close("RootDialog", result) call instead - functionally
    // identical, since DialogService always shows these against the single "RootDialog" identifier.
    public class ConfirmationDialog : UserControl
    {
        public ConfirmationDialog(string title, string message)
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
                Text = message,
                TextWrapping = global::Avalonia.Media.TextWrapping.Wrap,
                Margin = new global::Avalonia.Thickness(0, 0, 0, 16),
                MaxWidth = 450
            };

            var buttonPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };

            var yesButton = new Button
            {
                Content = "Yes",
                Margin = new global::Avalonia.Thickness(0, 0, 8, 0)
            };
            yesButton.Click += (s, e) => DialogHost.Close("RootDialog", true);

            var noButton = new Button
            {
                Content = "No"
            };
            noButton.Classes.Add("Outline");
            noButton.Click += (s, e) => DialogHost.Close("RootDialog", false);

            buttonPanel.Children.Add(yesButton);
            buttonPanel.Children.Add(noButton);

            stackPanel.Children.Add(titleText);
            stackPanel.Children.Add(messageText);
            stackPanel.Children.Add(buttonPanel);

            border.Child = stackPanel;
            Content = border;
        }
    }
}
