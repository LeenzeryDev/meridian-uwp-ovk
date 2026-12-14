using System;
using System.Numerics;
using Windows.UI.Composition;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Hosting;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Animation;

namespace Meridian.Utils.Helpers
{
    /// <summary>
    /// Authentic Metro / Fluent GPU-accelerated animations (100% UAP 10.0.14393.0 & Lumia safe).
    /// Uses XAML independent RenderTransform/Opacity Storyboards with ExponentialEase(Exponent=6)
    /// so XAML layout Margin/Grid Visual.Offset is never overwritten or shifted.
    /// </summary>
    public static class MetroAnimationHelper
    {
        private static ExponentialEase CreateMetroEase()
        {
            return new ExponentialEase
            {
                EasingMode = EasingMode.EaseOut,
                Exponent = 6
            };
        }

        private static CompositeTransform EnsureCompositeTransform(UIElement element)
        {
            if (element.RenderTransform is CompositeTransform existing)
                return existing;

            var transform = new CompositeTransform();
            element.RenderTransform = transform;
            return transform;
        }

        public static void AnimateSlideInX(UIElement element, double fromX = 24.0, int durationMs = 460)
        {
            if (element == null)
                return;

            try
            {
                EnsureCompositeTransform(element);

                var sb = new Storyboard();

                var xAnim = new DoubleAnimation
                {
                    From = fromX,
                    To = 0.0,
                    Duration = TimeSpan.FromMilliseconds(durationMs),
                    EasingFunction = CreateMetroEase()
                };
                Storyboard.SetTarget(xAnim, element);
                Storyboard.SetTargetProperty(xAnim, "(UIElement.RenderTransform).(CompositeTransform.TranslateX)");
                sb.Children.Add(xAnim);

                var opacityAnim = new DoubleAnimation
                {
                    From = 0.0,
                    To = 1.0,
                    Duration = TimeSpan.FromMilliseconds(Math.Min(240, durationMs)),
                    EasingFunction = CreateMetroEase()
                };
                Storyboard.SetTarget(opacityAnim, element);
                Storyboard.SetTargetProperty(opacityAnim, "Opacity");
                sb.Children.Add(opacityAnim);

                sb.Begin();
            }
            catch
            {
            }
        }

        public static void AnimateSlideInY(UIElement element, double fromY = 22.0, int durationMs = 360)
        {
            if (element == null)
                return;

            try
            {
                EnsureCompositeTransform(element);

                var sb = new Storyboard();

                var yAnim = new DoubleAnimation
                {
                    From = fromY,
                    To = 0.0,
                    Duration = TimeSpan.FromMilliseconds(durationMs),
                    EasingFunction = CreateMetroEase()
                };
                Storyboard.SetTarget(yAnim, element);
                Storyboard.SetTargetProperty(yAnim, "(UIElement.RenderTransform).(CompositeTransform.TranslateY)");
                sb.Children.Add(yAnim);

                var opacityAnim = new DoubleAnimation
                {
                    From = 0.0,
                    To = 1.0,
                    Duration = TimeSpan.FromMilliseconds(Math.Min(220, durationMs)),
                    EasingFunction = CreateMetroEase()
                };
                Storyboard.SetTarget(opacityAnim, element);
                Storyboard.SetTargetProperty(opacityAnim, "Opacity");
                sb.Children.Add(opacityAnim);

                sb.Begin();
            }
            catch
            {
            }
        }

        public static void AnimateScaleFadeIn(UIElement element, double fromScale = 0.94, int durationMs = 420)
        {
            if (element == null)
                return;

            try
            {
                element.RenderTransformOrigin = new Windows.Foundation.Point(0.5, 0.5);
                EnsureCompositeTransform(element);

                var sb = new Storyboard();
                var dur = TimeSpan.FromMilliseconds(durationMs);

                var scaleX = new DoubleAnimation { From = fromScale, To = 1.0, Duration = dur, EasingFunction = CreateMetroEase() };
                Storyboard.SetTarget(scaleX, element);
                Storyboard.SetTargetProperty(scaleX, "(UIElement.RenderTransform).(CompositeTransform.ScaleX)");
                sb.Children.Add(scaleX);

                var scaleY = new DoubleAnimation { From = fromScale, To = 1.0, Duration = dur, EasingFunction = CreateMetroEase() };
                Storyboard.SetTarget(scaleY, element);
                Storyboard.SetTargetProperty(scaleY, "(UIElement.RenderTransform).(CompositeTransform.ScaleY)");
                sb.Children.Add(scaleY);

                var opacity = new DoubleAnimation { From = 0.0, To = 1.0, Duration = TimeSpan.FromMilliseconds(Math.Min(260, durationMs)), EasingFunction = CreateMetroEase() };
                Storyboard.SetTarget(opacity, element);
                Storyboard.SetTargetProperty(opacity, "Opacity");
                sb.Children.Add(opacity);

                sb.Begin();
            }
            catch
            {
            }
        }

        public static void AnimateHoverOverlay(UIElement element, bool visible)
        {
            if (element == null)
                return;

            try
            {
                element.RenderTransformOrigin = new Windows.Foundation.Point(0.5, 0.5);
                EnsureCompositeTransform(element);

                var sb = new Storyboard();
                var dur = TimeSpan.FromMilliseconds(visible ? 260 : 180);
                double targetScale = visible ? 1.0 : 0.88;

                var scaleX = new DoubleAnimation { To = targetScale, Duration = dur, EasingFunction = CreateMetroEase() };
                Storyboard.SetTarget(scaleX, element);
                Storyboard.SetTargetProperty(scaleX, "(UIElement.RenderTransform).(CompositeTransform.ScaleX)");
                sb.Children.Add(scaleX);

                var scaleY = new DoubleAnimation { To = targetScale, Duration = dur, EasingFunction = CreateMetroEase() };
                Storyboard.SetTarget(scaleY, element);
                Storyboard.SetTargetProperty(scaleY, "(UIElement.RenderTransform).(CompositeTransform.ScaleY)");
                sb.Children.Add(scaleY);

                var opacity = new DoubleAnimation { To = visible ? 0.92 : 0.0, Duration = dur, EasingFunction = CreateMetroEase() };
                Storyboard.SetTarget(opacity, element);
                Storyboard.SetTargetProperty(opacity, "Opacity");
                sb.Children.Add(opacity);

                sb.Begin();
            }
            catch
            {
            }
        }

        public static void AnimateLyricLineState(FrameworkElement textElement, FrameworkElement barElement, bool isActive, bool isPast)
        {
            try
            {
                int stateCode = isActive ? 2 : (isPast ? 1 : 0);

                if (textElement != null)
                {
                    if (textElement.Tag is int prev && prev == stateCode)
                        return;

                    textElement.Tag = stateCode;
                    textElement.RenderTransformOrigin = new Windows.Foundation.Point(0.0, 0.5);
                    EnsureCompositeTransform(textElement);

                    var sb = new Storyboard();
                    var dur = TimeSpan.FromMilliseconds(isActive ? 380 : 300);
                    double targetScale = isActive ? 1.05 : 1.0;
                    double targetX = isActive ? 8.0 : 0.0;
                    double targetOpacity = isActive ? 1.0 : (isPast ? 0.34 : 0.62);

                    var scaleX = new DoubleAnimation { To = targetScale, Duration = dur, EasingFunction = CreateMetroEase() };
                    Storyboard.SetTarget(scaleX, textElement);
                    Storyboard.SetTargetProperty(scaleX, "(UIElement.RenderTransform).(CompositeTransform.ScaleX)");
                    sb.Children.Add(scaleX);

                    var scaleY = new DoubleAnimation { To = targetScale, Duration = dur, EasingFunction = CreateMetroEase() };
                    Storyboard.SetTarget(scaleY, textElement);
                    Storyboard.SetTargetProperty(scaleY, "(UIElement.RenderTransform).(CompositeTransform.ScaleY)");
                    sb.Children.Add(scaleY);

                    var translateX = new DoubleAnimation { To = targetX, Duration = dur, EasingFunction = CreateMetroEase() };
                    Storyboard.SetTarget(translateX, textElement);
                    Storyboard.SetTargetProperty(translateX, "(UIElement.RenderTransform).(CompositeTransform.TranslateX)");
                    sb.Children.Add(translateX);

                    var opacity = new DoubleAnimation { To = targetOpacity, Duration = TimeSpan.FromMilliseconds(300), EasingFunction = CreateMetroEase() };
                    Storyboard.SetTarget(opacity, textElement);
                    Storyboard.SetTargetProperty(opacity, "Opacity");
                    sb.Children.Add(opacity);

                    sb.Begin();
                }

                if (barElement != null)
                {
                    barElement.RenderTransformOrigin = new Windows.Foundation.Point(0.5, 0.5);
                    EnsureCompositeTransform(barElement);

                    var sb = new Storyboard();
                    var scaleY = new DoubleAnimation
                    {
                        To = isActive ? 1.0 : 0.05,
                        Duration = TimeSpan.FromMilliseconds(340),
                        EasingFunction = CreateMetroEase()
                    };
                    Storyboard.SetTarget(scaleY, barElement);
                    Storyboard.SetTargetProperty(scaleY, "(UIElement.RenderTransform).(CompositeTransform.ScaleY)");
                    sb.Children.Add(scaleY);

                    var opacity = new DoubleAnimation
                    {
                        To = isActive ? 1.0 : 0.0,
                        Duration = TimeSpan.FromMilliseconds(240),
                        EasingFunction = CreateMetroEase()
                    };
                    Storyboard.SetTarget(opacity, barElement);
                    Storyboard.SetTargetProperty(opacity, "Opacity");
                    sb.Children.Add(opacity);

                    sb.Begin();
                }
            }
            catch
            {
            }
        }

        public static void AttachImplicitLayoutOffset(Panel panel, int durationMs = 240)
        {
            if (panel == null)
                return;

            try
            {
                var compositor = ElementCompositionPreview.GetElementVisual(panel).Compositor;
                var ease = compositor.CreateCubicBezierEasingFunction(new Vector2(0.10f, 0.90f), new Vector2(0.20f, 1.00f));

                var offsetAnim = compositor.CreateVector3KeyFrameAnimation();
                offsetAnim.InsertExpressionKeyFrame(1.0f, "this.FinalValue", ease);
                offsetAnim.Duration = TimeSpan.FromMilliseconds(durationMs);
                offsetAnim.Target = nameof(Visual.Offset);

                var group = compositor.CreateAnimationGroup();
                group.Add(offsetAnim);

                var implicitAnims = compositor.CreateImplicitAnimationCollection();
                implicitAnims[nameof(Visual.Offset)] = group;

                foreach (var child in panel.Children)
                {
                    var childVisual = ElementCompositionPreview.GetElementVisual(child);
                    childVisual.ImplicitAnimations = implicitAnims;
                }
            }
            catch
            {
            }
        }
    }
}
