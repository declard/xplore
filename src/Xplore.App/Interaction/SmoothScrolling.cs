using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Xplore.App.Interaction;

// WPF scrolls a fixed step per wheel event whatever its delta. A precision touchpad sends many small events, so each one made a jump; here the offset follows the delta (120 is one wheel notch).
public static class SmoothScrolling
{
    private const double LinePixels = 16;
    private const double NotchDelta = 120;

    public static readonly DependencyProperty EnabledProperty =
        DependencyProperty.RegisterAttached("Enabled", typeof(bool), typeof(SmoothScrolling), new(false, OnEnabledChanged));

    public static bool GetEnabled(DependencyObject d) => (bool)d.GetValue(EnabledProperty);

    public static void SetEnabled(DependencyObject d, bool value) => d.SetValue(EnabledProperty, value);

    private static void OnEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not UIElement element)
            return;

        element.PreviewMouseWheel -= OnWheel;
        if ((bool)e.NewValue)
        {
            element.PreviewMouseWheel += OnWheel;
        }
    }

    private static void OnWheel(object sender, MouseWheelEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.None || VisualTree.FindDescendant<ScrollViewer>((DependencyObject)sender) is not { ScrollableHeight: > 0 } viewer)
            return;

        e.Handled = true;
        viewer.ScrollToVerticalOffset(viewer.VerticalOffset - e.Delta / NotchDelta * SystemParameters.WheelScrollLines * LinePixels);
    }
}
