using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

namespace PaperTodo;

// The outer Border still owns the shell's original layout and shadow. Only the
// empty background Border is arranged shorter; the editor never changes size.
internal partial class PaperChromeBorder : Border
{
    private readonly Border _surface = new() { IsHitTestVisible = false, Visibility = Visibility.Collapsed };
    private Geometry? _contentClip;
    private int _animationGeneration;

    internal static readonly DependencyProperty HeaderOpacityProperty = DependencyProperty.Register(
        nameof(HeaderOpacity), typeof(double), typeof(PaperChromeBorder),
        new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender,
            (d, _) => ((PaperChromeBorder)d).UpdateSurface(((PaperChromeBorder)d).RenderSize)));

    // Custom patch (dev branch): paper-surface opacity. This paints the background,
    // border and shadow only; child content keeps its own opacity so text does not fade
    // together with the paper. 0 is a real value (fully transparent paper).
    internal static readonly DependencyProperty SurfaceOpacityProperty = DependencyProperty.Register(
        nameof(SurfaceOpacity), typeof(double), typeof(PaperChromeBorder),
        new FrameworkPropertyMetadata(
            1.0,
            FrameworkPropertyMetadataOptions.AffectsRender,
            (d, _) => ((PaperChromeBorder)d).OnSurfaceOpacityChanged()));

    internal PaperChromeBorder() => AddVisualChild(_surface);

    internal double HeaderOpacity => (double)GetValue(HeaderOpacityProperty);
    internal double HeaderExtent { get; private set; }
    internal double SurfaceOpacity => Math.Clamp((double)GetValue(SurfaceOpacityProperty), 0, 1);
    private bool _surfaceOpacityPushed;
    private double _effectBaseOpacity = double.NaN;

    protected override int VisualChildrenCount => base.VisualChildrenCount + 1;
    protected override Visual GetVisualChild(int index) =>
        index == 0 ? _surface : base.GetVisualChild(index - 1);

    protected override Size ArrangeOverride(Size arrangeSize)
    {
        var result = base.ArrangeOverride(arrangeSize);
        UpdateSurface(arrangeSize);
        return result;
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        var pushed = TryPushSurfaceOpacity(drawingContext);
        try
        {
            DrawMaterialShadow(drawingContext);
            if (_surface.Visibility != Visibility.Visible)
                base.OnRender(drawingContext);
        }
        finally
        {
            PopSurfaceOpacity(drawingContext, pushed);
        }
    }

    // Custom patch (dev branch): callers that paint the surface themselves (SkinBorder)
    // hold one push around their whole render pass; nested base.OnRender calls must not
    // push a second time.
    internal bool TryPushSurfaceOpacity(DrawingContext drawingContext)
    {
        if (_surfaceOpacityPushed || SurfaceOpacity >= 1)
        {
            return false;
        }

        _surfaceOpacityPushed = true;
        drawingContext.PushOpacity(SurfaceOpacity);
        return true;
    }

    internal void PopSurfaceOpacity(DrawingContext drawingContext, bool pushed)
    {
        if (!pushed)
        {
            return;
        }

        drawingContext.Pop();
        _surfaceOpacityPushed = false;
    }

    internal void SetSurfaceOpacity(double target, int milliseconds)
    {
        target = Math.Clamp(target, 0, 1);
        if (milliseconds > 0 &&
            Math.Abs((double)GetAnimationBaseValue(SurfaceOpacityProperty) - target) < 0.001)
        {
            return;
        }

        var from = SurfaceOpacity;
        BeginAnimation(SurfaceOpacityProperty, null);
        SetValue(SurfaceOpacityProperty, target);
        if (milliseconds <= 0 || Math.Abs(from - target) < 0.001)
        {
            return;
        }

        var animation = new DoubleAnimation(
            from,
            target,
            TimeSpan.FromMilliseconds(milliseconds))
        {
            EasingFunction = AnimationHelper.QuickEase,
            FillBehavior = FillBehavior.Stop
        };
        BeginAnimation(SurfaceOpacityProperty, animation);
    }

    private void OnSurfaceOpacityChanged()
    {
        ApplySurfaceOpacityToShadow();
        if (_surface != null)
        {
            _surface.Opacity = SurfaceOpacity;
        }
    }

    private void ApplySurfaceOpacityToShadow()
    {
        if (Effect is not DropShadowEffect shadow || shadow.IsFrozen)
        {
            return;
        }

        if (double.IsNaN(_effectBaseOpacity))
        {
            _effectBaseOpacity = shadow.Opacity;
        }

        shadow.Opacity = _effectBaseOpacity * SurfaceOpacity;
    }

    protected override HitTestResult? HitTestCore(PointHitTestParameters parameters)
    {
        if (_surface.Visibility != Visibility.Visible) return base.HitTestCore(parameters);
        // The helper is not an input element: keep border drag/menu gestures on this owner.
        var point = parameters.HitPoint - VisualTreeHelper.GetOffset(_surface);
        return VisualTreeHelper.HitTest(_surface, point) != null
            ? new PointHitTestResult(this, parameters.HitPoint) : null;
    }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (_surface == null) return;
        if (e.Property == EffectProperty)
        {
            if (!ReferenceEquals(e.OldValue, e.NewValue))
            {
                _effectBaseOpacity = double.NaN;
            }
            ApplySurfaceOpacityToShadow();
        }
        if (e.Property == BackgroundProperty || e.Property == BorderBrushProperty ||
            e.Property == BorderThicknessProperty || e.Property == CornerRadiusProperty ||
            e.Property == SnapsToDevicePixelsProperty || e.Property == UseLayoutRoundingProperty)
        {
            _surface.SetValue(e.Property, e.NewValue);
            if (e.Property == CornerRadiusProperty) UpdateSurface(RenderSize);
        }
    }

    internal void SetHeaderExtent(double extent)
    {
        if (!double.IsFinite(extent) || extent < 0 || HeaderExtent == extent) return;
        HeaderExtent = extent;
        UpdateSurface(RenderSize);
        InvalidateVisual();
    }

    private void UpdateSurface(Size size)
    {
        if (_surface == null) return;
        var inset = Math.Clamp(HeaderExtent * (1 - HeaderOpacity), 0, Math.Max(0, size.Height - 1));
        if (UseLayoutRounding)
        {
            var dpi = VisualTreeHelper.GetDpi(this).DpiScaleY;
            inset = Math.Round(inset * dpi) / dpi;
        }
        if (inset <= 0 || size.Width <= 0 || size.Height <= 0)
        {
            _surface.Visibility = Visibility.Collapsed;
            if (Child != null && ReferenceEquals(Child.Clip, _contentClip)) Child.Clip = null;
            _contentClip = null;
            return;
        }

        _surface.Visibility = Visibility.Visible;
        _surface.Opacity = SurfaceOpacity;
        var surfaceSize = new Size(size.Width, size.Height - inset);
        _surface.Measure(surfaceSize);
        _surface.Arrange(new Rect(new Point(0, inset), surfaceSize));

        // Clip content before the outer shadow is rendered. A mask outside the shadow
        // would cut off the new top edge again. This clip owns only the top corners.
        if (Child is not FrameworkElement child || child.RenderSize.Width <= 0) return;
        var width = child.RenderSize.Width;
        var bottom = child.RenderSize.Height;
        var top = Math.Min(inset, bottom);
        var maxRadius = Math.Min(width / 2, Math.Max(0, bottom - top));
        var left = Math.Clamp(CornerRadius.TopLeft - Math.Max(BorderThickness.Top, BorderThickness.Left) / 2, 0, maxRadius);
        var right = Math.Clamp(CornerRadius.TopRight - Math.Max(BorderThickness.Top, BorderThickness.Right) / 2, 0, maxRadius);
        var clip = new StreamGeometry();
        using (var context = clip.Open())
        {
            context.BeginFigure(new Point(left, top), isFilled: true, isClosed: true);
            context.LineTo(new Point(width - right, top), isStroked: false, isSmoothJoin: false);
            context.ArcTo(new Point(width, top + right), new Size(right, right), 0,
                isLargeArc: false, SweepDirection.Clockwise, isStroked: false, isSmoothJoin: false);
            context.LineTo(new Point(width, bottom), isStroked: false, isSmoothJoin: false);
            context.LineTo(new Point(0, bottom), isStroked: false, isSmoothJoin: false);
            context.LineTo(new Point(0, top + left), isStroked: false, isSmoothJoin: false);
            context.ArcTo(new Point(left, top), new Size(left, left), 0,
                isLargeArc: false, SweepDirection.Clockwise, isStroked: false, isSmoothJoin: false);
        }
        clip.Freeze();
        child.Clip = _contentClip = clip;
    }

    internal void SetHeaderOpacity(double target, double milliseconds, Action? completed = null)
    {
        if (milliseconds > 0 && (double)GetAnimationBaseValue(HeaderOpacityProperty) == target) return;
        var from = HeaderOpacity;
        var generation = ++_animationGeneration;
        BeginAnimation(HeaderOpacityProperty, null);
        SetValue(HeaderOpacityProperty, target);
        if (milliseconds <= 0 || from == target)
        {
            completed?.Invoke();
            return;
        }
        var animation = new DoubleAnimation(from, target, TimeSpan.FromMilliseconds(milliseconds))
        {
            EasingFunction = AnimationHelper.QuickEase,
            FillBehavior = FillBehavior.Stop
        };
        if (completed != null)
            animation.Completed += (_, _) =>
            {
                if (generation == _animationGeneration) completed();
            };
        BeginAnimation(HeaderOpacityProperty, animation);
    }
}
