using Avalonia;
using global::Avalonia.Controls;
using global::Avalonia.Input;
using global::Avalonia.Interactivity;
using global::Avalonia.LogicalTree;
using global::Avalonia.Threading;
using global::Avalonia.VisualTree;

namespace MirrorsEdgeTweaks.Behaviors
{
    // Ported from WPF's DependencyProperty-based attached-property behavior. Avalonia has no
    // CompositionTarget.Rendering equivalent, so the per-frame animation tick is driven by a
    // ~60fps DispatcherTimer instead (see OnRenderTick) - a deliberate simplification, not a
    // faithful 1:1 port of the WPF render-thread hook.
    public class SmoothScrollBehavior
    {
        private static readonly Dictionary<ScrollViewer, double> _targetOffsets = new Dictionary<ScrollViewer, double>();
        private static readonly Dictionary<ScrollViewer, bool> _isAnimating = new Dictionary<ScrollViewer, bool>();
        private static readonly Dictionary<ScrollViewer, DispatcherTimer> _renderTimers = new Dictionary<ScrollViewer, DispatcherTimer>();
        private static readonly Dictionary<ScrollViewer, DateTime> _lastRenderTime = new Dictionary<ScrollViewer, DateTime>();

        private const double LerpPerFrame = 0.18;
        private const double ReferenceFps = 60.0;
        private static readonly TimeSpan FrameInterval = TimeSpan.FromSeconds(1.0 / ReferenceFps);

        public static readonly AttachedProperty<bool> SmoothScrollProperty =
            AvaloniaProperty.RegisterAttached<SmoothScrollBehavior, Control, bool>("SmoothScroll");

        public static readonly AttachedProperty<bool> FadeEdgesProperty =
            AvaloniaProperty.RegisterAttached<SmoothScrollBehavior, Control, bool>("FadeEdges");

        public static readonly AttachedProperty<bool> ShowTopFadeProperty =
            AvaloniaProperty.RegisterAttached<SmoothScrollBehavior, Control, bool>("ShowTopFade");

        public static readonly AttachedProperty<bool> ShowBottomFadeProperty =
            AvaloniaProperty.RegisterAttached<SmoothScrollBehavior, Control, bool>("ShowBottomFade");

        static SmoothScrollBehavior()
        {
            SmoothScrollProperty.Changed.AddClassHandler<Control>(OnSmoothScrollChanged);
            FadeEdgesProperty.Changed.AddClassHandler<Control>(OnFadeEdgesChanged);
        }

        public static bool GetSmoothScroll(Control obj) => obj.GetValue(SmoothScrollProperty);
        public static void SetSmoothScroll(Control obj, bool value) => obj.SetValue(SmoothScrollProperty, value);

        public static bool GetFadeEdges(Control obj) => obj.GetValue(FadeEdgesProperty);
        public static void SetFadeEdges(Control obj, bool value) => obj.SetValue(FadeEdgesProperty, value);

        public static bool GetShowTopFade(Control obj) => obj.GetValue(ShowTopFadeProperty);
        public static void SetShowTopFade(Control obj, bool value) => obj.SetValue(ShowTopFadeProperty, value);
        public static bool GetShowBottomFade(Control obj) => obj.GetValue(ShowBottomFadeProperty);
        public static void SetShowBottomFade(Control obj, bool value) => obj.SetValue(ShowBottomFadeProperty, value);

        private static void OnFadeEdgesChanged(Control d, AvaloniaPropertyChangedEventArgs e)
        {
            if (d is ScrollViewer scrollViewer)
            {
                scrollViewer.Loaded -= ScrollViewer_LoadedForFade;
                scrollViewer.ScrollChanged -= ScrollViewer_ScrollChangedForFade;
                scrollViewer.SizeChanged -= ScrollViewer_SizeChanged;

                if (e.GetNewValue<bool>())
                {
                    scrollViewer.Loaded += ScrollViewer_LoadedForFade;
                    scrollViewer.ScrollChanged += ScrollViewer_ScrollChangedForFade;
                    scrollViewer.SizeChanged += ScrollViewer_SizeChanged;
                }
                else
                {
                    SetShowTopFade(scrollViewer, false);
                    SetShowBottomFade(scrollViewer, false);
                }
            }
        }

        private static void ScrollViewer_LoadedForFade(object? sender, RoutedEventArgs e)
        {
            if (sender is ScrollViewer scrollViewer)
            {
                UpdateFade(scrollViewer);
            }
        }

        private static void ScrollViewer_SizeChanged(object? sender, SizeChangedEventArgs e)
        {
            if (sender is ScrollViewer scrollViewer)
            {
                UpdateFade(scrollViewer);
            }
        }

        private static void ScrollViewer_ScrollChangedForFade(object? sender, ScrollChangedEventArgs e)
        {
            if (sender is ScrollViewer scrollViewer)
            {
                UpdateFade(scrollViewer);
            }
        }

        private static double GetScrollableHeight(ScrollViewer scrollViewer) =>
            Math.Max(0, scrollViewer.Extent.Height - scrollViewer.Viewport.Height);

        private static void UpdateFade(ScrollViewer scrollViewer)
        {
            double scrollableHeight = GetScrollableHeight(scrollViewer);
            if (scrollableHeight == 0)
            {
                SetShowTopFade(scrollViewer, false);
                SetShowBottomFade(scrollViewer, false);
                return;
            }

            double verticalOffset = scrollViewer.Offset.Y;
            bool atTop = verticalOffset <= 0.1;
            bool atBottom = verticalOffset >= scrollableHeight - 0.1;

            SetShowTopFade(scrollViewer, !atTop);
            SetShowBottomFade(scrollViewer, !atBottom);
        }

        private static void OnSmoothScrollChanged(Control d, AvaloniaPropertyChangedEventArgs e)
        {
            if (d is ScrollViewer scrollViewer)
            {
                scrollViewer.RemoveHandler(InputElement.PointerWheelChangedEvent, ScrollViewer_PreviewPointerWheelChanged);
                scrollViewer.ScrollChanged -= ScrollViewer_ScrollChanged;

                if (e.GetNewValue<bool>())
                {
                    scrollViewer.AddHandler(InputElement.PointerWheelChangedEvent, ScrollViewer_PreviewPointerWheelChanged, RoutingStrategies.Tunnel);
                    scrollViewer.ScrollChanged += ScrollViewer_ScrollChanged;
                }
                else
                {
                    _targetOffsets.Remove(scrollViewer);
                    _isAnimating.Remove(scrollViewer);

                    if (_renderTimers.TryGetValue(scrollViewer, out var timer))
                    {
                        timer.Stop();
                        _renderTimers.Remove(scrollViewer);
                    }
                }
            }
        }

        private static void ScrollViewer_ScrollChanged(object? sender, ScrollChangedEventArgs e)
        {
            if (sender is ScrollViewer scrollViewer)
            {
                if (!_isAnimating.ContainsKey(scrollViewer) || !_isAnimating[scrollViewer])
                {
                    if (e.OffsetDelta.Y != 0)
                    {
                        _targetOffsets[scrollViewer] = scrollViewer.Offset.Y;
                    }
                }
            }
        }

        // NOTE: WPF's MouseWheelEventArgs.Delta is +/-120 per notch; Avalonia's
        // PointerWheelEventArgs.Delta.Y is a small normalized value (commonly +/-1 to +/-3), so the
        // multiplier below was rescaled (0.5 -> 60) to produce a comparable per-notch scroll amount.
        // This is an approximation rather than a verified 1:1 feel match.
        private const double WheelDeltaScale = 60.0;

        private static void ScrollViewer_PreviewPointerWheelChanged(object? sender, PointerWheelEventArgs e)
        {
            if (sender is ScrollViewer scrollViewer)
            {
                if (ShouldIgnoreMouseWheel(e.Source as AvaloniaObject, scrollViewer))
                {
                    return;
                }

                if (!_targetOffsets.ContainsKey(scrollViewer))
                {
                    _targetOffsets[scrollViewer] = scrollViewer.Offset.Y;
                }

                double scrollableHeight = GetScrollableHeight(scrollViewer);
                double newTargetOffset = _targetOffsets[scrollViewer] - (e.Delta.Y * WheelDeltaScale);
                newTargetOffset = Math.Max(0, Math.Min(scrollableHeight, newTargetOffset));
                _targetOffsets[scrollViewer] = newTargetOffset;

                if (!_renderTimers.ContainsKey(scrollViewer))
                {
                    var timer = new DispatcherTimer { Interval = FrameInterval };
                    timer.Tick += (s, args) => OnRenderTick(scrollViewer);
                    _renderTimers[scrollViewer] = timer;
                    _isAnimating[scrollViewer] = true;
                    timer.Start();
                }
                else if (!_isAnimating.ContainsKey(scrollViewer) || !_isAnimating[scrollViewer])
                {
                    _isAnimating[scrollViewer] = true;
                    _renderTimers[scrollViewer].Start();
                }

                e.Handled = true;
            }
        }

        private static void OnRenderTick(ScrollViewer scrollViewer)
        {
            if (!_targetOffsets.ContainsKey(scrollViewer))
            {
                StopAnimation(scrollViewer);
                return;
            }

            double deltaSeconds = 1.0 / ReferenceFps;
            var now = DateTime.UtcNow;
            if (_lastRenderTime.TryGetValue(scrollViewer, out var last))
                deltaSeconds = Math.Min((now - last).TotalSeconds, 0.1);
            _lastRenderTime[scrollViewer] = now;

            double current = scrollViewer.Offset.Y;
            double target = _targetOffsets[scrollViewer];
            double difference = target - current;

            if (Math.Abs(difference) < 0.5)
            {
                scrollViewer.Offset = new Vector(scrollViewer.Offset.X, target);
                StopAnimation(scrollViewer);
                return;
            }

            double factor = 1.0 - Math.Pow(1.0 - LerpPerFrame, deltaSeconds * ReferenceFps);
            double newOffset = current + (difference * factor);
            scrollViewer.Offset = new Vector(scrollViewer.Offset.X, newOffset);
        }

        private static void StopAnimation(ScrollViewer scrollViewer)
        {
            if (_renderTimers.TryGetValue(scrollViewer, out var timer))
            {
                timer.Stop();
            }
            _isAnimating[scrollViewer] = false;
            _lastRenderTime.Remove(scrollViewer);
        }

        private static bool ShouldIgnoreMouseWheel(AvaloniaObject? originalSource, ScrollViewer mainScrollViewer)
        {
            AvaloniaObject? current = originalSource;

            while (current != null)
            {
                if (current == mainScrollViewer)
                    return false;

                if (current is ComboBox combo && combo.IsDropDownOpen)
                    return true;

                if (current is ScrollViewer nested && nested != mainScrollViewer
                    && GetScrollableHeight(nested) > 0
                    && !(nested.TemplatedParent is TextBox))
                    return true;

                current = GetParent(current);
            }

            return false;
        }

        private static AvaloniaObject? GetParent(AvaloniaObject child)
        {
            if (child is Visual visual)
            {
                var visualParent = visual.GetVisualParent();
                if (visualParent != null) return visualParent;
            }

            if (child is ILogical logical)
            {
                return logical.LogicalParent as AvaloniaObject;
            }

            return null;
        }
    }
}
