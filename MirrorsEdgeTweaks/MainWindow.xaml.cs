using global::Avalonia.Controls;
using global::Avalonia.Controls.Primitives;
using global::Avalonia.Input;
using global::Avalonia.Interactivity;
using MirrorsEdgeTweaks.ViewModels;

namespace MirrorsEdgeTweaks
{
    // Thin View shell: resolves the MainViewModel DataContext via DI and hosts the few interactions
    // that genuinely belong to the View - the render-resolution slider Thumb drag events and the
    // name-based keybind-field capture click. All orchestration lives in the view model layer.
    //
    // NOTE: the WPF version also installed a class handler
    // (EventManager.RegisterClassHandler(typeof(ComboBoxItem), Mouse.PreviewMouseUpEvent, ...)) that
    // worked around WPF ComboBoxes not re-raising a selection-changed notification when the
    // already-selected item was re-clicked (it briefly cleared and restored SelectedIndex to force a
    // re-apply). Avalonia has no EventManager.RegisterClassHandler equivalent, and it isn't known
    // whether Avalonia's ComboBox has the same re-click quirk, so this workaround was dropped rather
    // than reinvented. If re-clicking an already-selected combo item needs to force a re-apply again,
    // it should be revisited as a per-ComboBox attached behavior.
    public partial class MainWindow : Window
    {
        private readonly MainViewModel? _viewModel;

        // Parameterless constructor required so Avalonia's XAML tooling (design-time previewer,
        // AvaloniaResource reachability check) can instantiate this window. The running app never
        // uses it directly - DI always resolves the constructor below, since MainViewModel is a
        // registered service and the container prefers the constructor with more resolvable
        // parameters.
        public MainWindow() : this(null)
        {
        }

        public MainWindow(MainViewModel? viewModel)
        {
            _viewModel = viewModel;

            InitializeComponent();

            RenderResolutionSlider.AddHandler(
                Thumb.DragStartedEvent,
                new System.EventHandler<VectorEventArgs>(RenderResolutionSlider_DragStarted));
            RenderResolutionSlider.AddHandler(
                Thumb.DragCompletedEvent,
                new System.EventHandler<VectorEventArgs>(RenderResolutionSlider_DragCompleted));

            if (viewModel != null)
            {
                DataContext = viewModel;
                Loaded += Window_Loaded;
            }
        }

        private void Window_Loaded(object? sender, RoutedEventArgs e) => _ = _viewModel!.InitializeAsync();

        // Forward the render-resolution slider's Thumb drag events to the GraphicsTweaksViewModel,
        // which owns the drag-deferred apply logic.
        private void RenderResolutionSlider_DragStarted(object? sender, VectorEventArgs e)
            => _viewModel?.Graphics.BeginRenderResolutionDrag();

        private void RenderResolutionSlider_DragCompleted(object? sender, VectorEventArgs e)
            => _viewModel?.Graphics.EndRenderResolutionDrag();

        // Forwards a keybind field click to the KeybindsViewModel's capture flow (the entry is
        // identified by the read-only TextBox's x:Name).
        private void KeybindField_Click(object? sender, PointerPressedEventArgs e)
        {
            if (sender is TextBox textBox)
                _ = _viewModel?.Keybinds.CaptureByFieldName(textBox.Name ?? string.Empty);
        }
    }
}
