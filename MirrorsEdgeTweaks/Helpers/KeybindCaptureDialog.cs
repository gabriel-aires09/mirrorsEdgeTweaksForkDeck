using Avalonia;
using global::Avalonia.Controls;
using global::Avalonia.Input;
using global::Avalonia.Interactivity;
using global::Avalonia.Layout;
using global::Avalonia.Media;
using global::Avalonia.Threading;
using global::Avalonia.VisualTree;
using DialogHostAvalonia;

namespace MirrorsEdgeTweaks.Helpers
{
    public class KeybindCaptureDialog : UserControl
    {
        private readonly Dictionary<string, string> _ue3KeyMap;

        public KeybindCaptureDialog(Dictionary<string, string> ue3KeyMap)
        {
            _ue3KeyMap = ue3KeyMap;
            Focusable = true;

            var rootBorder = new Border
            {
                BorderBrush = Brushes.LightGray,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Background = Brushes.White,
                Padding = new Thickness(20),
                MaxWidth = 500,
                MinWidth = 300
            };

            var stack = new StackPanel();

            var title = new TextBlock
            {
                Text = "Set Keybind",
                FontSize = 18,
                FontWeight = FontWeight.Bold,
                Margin = new Thickness(0, 0, 0, 16)
            };

            var instruction = new TextBlock
            {
                Text = "Press any key, mouse button, or scrollwheel.\n\nPress Escape to cancel.\n\nPress Backspace or Delete to clear.",
                TextWrapping = global::Avalonia.Media.TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 16),
                MaxWidth = 450
            };

            var buttonPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };

            var clearButton = new Button
            {
                Content = "Clear",
                Margin = new Thickness(0, 0, 8, 0)
            };
            clearButton.Click += (s, e) => DialogHost.Close("RootDialog", "");

            var cancelButton = new Button
            {
                Content = "Cancel"
            };
            cancelButton.Classes.Add("Outline");
            cancelButton.Click += (s, e) => DialogHost.Close("RootDialog", null);

            buttonPanel.Children.Add(clearButton);
            buttonPanel.Children.Add(cancelButton);

            stack.Children.Add(title);
            stack.Children.Add(instruction);
            stack.Children.Add(buttonPanel);

            rootBorder.Child = stack;
            Content = rootBorder;

            // NOTE: WPF's version captured the mouse to this control on Loaded
            // (Mouse.Capture(this, CaptureMode.SubTree)) so all mouse input anywhere in the window
            // would route here even before the dialog got focus. Avalonia's pointer capture API only
            // works from within an active pointer event, so there is no direct equivalent for an
            // unconditional capture-on-load. This is dropped as a simplification - DialogHost.Avalonia
            // already dims/disables the underlying content while a dialog is open, so background
            // clicks/keys are not expected to reach anything else in practice.
            Loaded += (s, e) =>
            {
                Dispatcher.UIThread.Post(() => Focus(), DispatcherPriority.Input);
            };

            AddHandler(KeyDownEvent, OnPreviewKeyDown, RoutingStrategies.Tunnel);
            AddHandler(PointerPressedEvent, OnPreviewPointerPressed, RoutingStrategies.Tunnel);
            AddHandler(PointerWheelChangedEvent, OnPreviewPointerWheelChanged, RoutingStrategies.Tunnel);
        }

        private void OnPreviewKeyDown(object? sender, KeyEventArgs e)
        {
            e.Handled = true;

            // NOTE: WPF distinguished Key.System (Alt-chorded keys) from e.SystemKey to recover the
            // "real" key. Avalonia's KeyEventArgs has no equivalent SystemKey property, so e.Key is
            // used directly - a simplification that only matters for Alt-combinations, which are not
            // expected among the UE3 keybind values this dialog captures.
            var key = e.Key;

            if (key == Key.Escape)
            {
                DialogHost.Close("RootDialog", null);
                return;
            }

            if (key == Key.Back || key == Key.Delete)
            {
                DialogHost.Close("RootDialog", "");
                return;
            }

            if (key == Key.LeftCtrl || key == Key.RightCtrl ||
                key == Key.LeftAlt || key == Key.RightAlt ||
                key == Key.LeftShift || key == Key.RightShift ||
                key == Key.LWin || key == Key.RWin)
            {
                return;
            }

            string keyString = key.ToString();
            string ue3Key;

            if (_ue3KeyMap.TryGetValue(keyString, out ue3Key!))
            {
            }
            else if (keyString.Length == 1 && char.IsLetter(keyString[0]))
            {
                ue3Key = keyString.ToUpper();
            }
            else
            {
                return;
            }

            DialogHost.Close("RootDialog", ue3Key);
        }

        private void OnPreviewPointerPressed(object? sender, PointerPressedEventArgs e)
        {
            if (IsWithinButton(e.Source as Visual))
                return;

            e.Handled = true;

            var updateKind = e.GetCurrentPoint(this).Properties.PointerUpdateKind;
            string ue3Key;
            switch (updateKind)
            {
                case PointerUpdateKind.LeftButtonPressed:
                    ue3Key = "LeftMouseButton";
                    break;
                case PointerUpdateKind.RightButtonPressed:
                    ue3Key = "RightMouseButton";
                    break;
                case PointerUpdateKind.MiddleButtonPressed:
                    ue3Key = "MiddleMouseButton";
                    break;
                case PointerUpdateKind.XButton1Pressed:
                    ue3Key = "ThumbMouseButton";
                    break;
                case PointerUpdateKind.XButton2Pressed:
                    ue3Key = "ThumbMouseButton2";
                    break;
                default:
                    return;
            }

            DialogHost.Close("RootDialog", ue3Key);
        }

        private void OnPreviewPointerWheelChanged(object? sender, PointerWheelEventArgs e)
        {
            e.Handled = true;
            string ue3Key = e.Delta.Y > 0 ? "MouseScrollUp" : "MouseScrollDown";
            DialogHost.Close("RootDialog", ue3Key);
        }

        private static bool IsWithinButton(Visual? source)
        {
            Visual? current = source;
            while (current != null)
            {
                if (current is Button)
                    return true;
                current = current.GetVisualParent();
            }
            return false;
        }
    }
}
