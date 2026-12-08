using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace PaperTodo;

[Flags]
internal enum ExperimentalPassiveReason
{
    None = 0,
    CurrentPaper = 1,
    AllSurfaces = 2
}

public sealed partial class PaperWindow
{
    private const int ExperimentalOpacityTransitionMilliseconds = 120;
    // A non-zero alpha (1/255) keeps a layered window hit-testable when its visible
    // layers are fully transparent; alpha 0 pixels would pass clicks to the window below.
    private static readonly Brush OpacityInputShieldBrush = CreateOpacityInputShieldBrush();
    private readonly List<ScrollBar> _paperScrollBars = new();
    private double _appliedScrollBarOpacity = 1.0;

    private static Brush CreateOpacityInputShieldBrush()
    {
        var brush = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0));
        brush.Freeze();
        return brush;
    }
    private ExperimentalPassiveReason _experimentalPassiveReasons;
    private bool _experimentalPassiveNativeApplied;
    private bool _experimentalPassiveHadNoActivateStyle;
    private bool _experimentalPassiveNeedsZOrderRestore;
    private int _experimentalAutoCollapseGeneration;

    internal bool IsExperimentalPassive =>
        _experimentalPassiveReasons != ExperimentalPassiveReason.None;

    internal bool CanEnterCurrentExperimentalPassive =>
        !IsClosed &&
        IsVisible &&
        WindowState != WindowState.Minimized;

    internal void SetExperimentalPassiveReason(
        ExperimentalPassiveReason reason,
        bool enabled)
    {
        if (reason == ExperimentalPassiveReason.None)
        {
            return;
        }

        var previous = _experimentalPassiveReasons;
        var wasPassive = previous != ExperimentalPassiveReason.None;
        var next = enabled
            ? previous | reason
            : previous & ~reason;
        if (previous == next)
        {
            return;
        }
        // A queue proxy is controller-owned and cannot be demoted/raised with one paper's native
        // passive state. Handoff first; eligibility checks keep a retained retry non-interactive.
        _controller.CompleteEdgeCapsuleQueueCompositionProxyFor(this);
        _experimentalPassiveReasons = next;

        if (!wasPassive && IsExperimentalPassive)
        {
            CancelExperimentalAutoCollapse();
        }

        if (_experimentalPassiveReasons != ExperimentalPassiveReason.None)
        {
            AbortAllInteractions(InteractionAbortReason.Deactivated);
            if (IsActive)
            {
                WindowNative.ClearCurrentThreadKeyboardFocus();
            }
        }

        ApplyExperimentalPassiveNativeState();
        ApplyExperimentalAuxiliaryPassiveState();
        if (wasPassive && !IsExperimentalPassive)
        {
            _experimentalPassiveNeedsZOrderRestore = true;
        }
        RefreshEffectiveTopmost();
    }

    internal void SetExperimentalAllSurfacesPassive(bool enabled)
    {
        SetExperimentalPassiveReason(
            ExperimentalPassiveReason.AllSurfaces,
            enabled);
    }

    private void ApplyExperimentalAuxiliaryPassiveState()
    {
        var passive = IsExperimentalPassive;
        _edgeCapsuleHost?.SetExperimentalPassive(passive);
        _experimentalTetherCapsule?.SetExperimentalPassive(passive);
    }

    private void ApplyExperimentalPassiveNativeState()
    {
        var passive = _experimentalPassiveReasons != ExperimentalPassiveReason.None;
        if (passive)
        {
            if (!_experimentalPassiveNativeApplied)
            {
                _experimentalPassiveHadNoActivateStyle =
                    WindowNative.HasNoActivateStyle(this);
            }

            WindowNative.SetNoActivateStyle(this, enabled: true);
            WindowNative.SetInputPassthrough(this, enabled: true);
            _experimentalPassiveNativeApplied = true;
            return;
        }

        if (!_experimentalPassiveNativeApplied)
        {
            return;
        }

        WindowNative.SetInputPassthrough(this, enabled: false);
        if (!_experimentalPassiveHadNoActivateStyle)
        {
            WindowNative.SetNoActivateStyle(this, enabled: false);
        }

        _experimentalPassiveNativeApplied = false;
        _experimentalPassiveHadNoActivateStyle = false;
    }

    internal void UpdateExperimentalOpacitySettings(bool animate = true)
    {
        _experimentalTetherCapsule?.UpdateRestingOpacity(
            _controller.State.ExperimentalRestingCapsuleOpacity
                ? ExperimentalOpacityLevels.Normalize(
                    _controller.State.ExperimentalRestingCapsuleOpacityLevel,
                    ExperimentalOpacityLevels.DefaultRestingCapsule)
                : 1.0,
            _controller.State.ExperimentalRestingCapsuleOpacity &&
            _controller.State.ExperimentalRestingCapsuleOpacityAlways);
        if (_isShellBuilt)
        {
            if (_controller.State.ExperimentalRestingCapsuleOpacity ||
                _controller.IsAdvancedCapsuleTransparent(_paper))
            {
                AttachCapsuleShellToExperimentalOpacityHost();
            }
            else
            {
                AttachCapsuleShellDirectlyToWindowHost();
            }
        }

        RefreshExperimentalOpacity(animate);
        if (_edgeCapsuleHost != null || HasDeepCapsuleSlotPlacement)
        {
            RequestEdgeCapsulePresentation(
                animate,
                EdgeCapsuleTransitionReason.State);
        }
    }

    private void RefreshExperimentalOpacity(bool animate = true)
    {
        if (!_isShellBuilt)
        {
            return;
        }

        var ownMenuOpen = HasOpenOwnedContextMenu();
        var expandedPaperInteractive =
            IsActive ||
            IsBuiltInFindOpen ||
            ownMenuOpen ||
            _titleBarDragSession != null ||
            _todoDrag?.IsDragging == true ||
            _topBarDrag?.IsDragging == true;
        // Custom patch (dev branch): the paper surface and its text have independent
        // opacity channels, so text can stay opaque (or 0% while the surface remains).
        double paperOpacity;
        double textOpacity;
        if (_controller.IsAdvancedPaperTransparent(_paper))
        {
            paperOpacity = _controller.AdvancedShortcutPaperOpacity;
            textOpacity = paperOpacity;
        }
        else if (_controller.State.ExperimentalPersistentPaperOpacity && !_paper.IsCollapsed)
        {
            paperOpacity = ExperimentalOpacityLevels.NormalizePaper(
                // A paper tuned by the wheel keeps its own level; untouched papers
                // follow the global default.
                _paper.PersistentPaperOpacityLevel ??
                    _controller.State.ExperimentalPersistentPaperOpacityLevel,
                ExperimentalOpacityLevels.DefaultPersistentPaper);
            textOpacity = _controller.State.ExperimentalPersistentPaperOpacitySeparate
                ? ExperimentalOpacityLevels.NormalizePaper(
                    _paper.PersistentTextOpacityLevel ??
                        _controller.State.ExperimentalPersistentPaperTextOpacityLevel,
                    ExperimentalOpacityLevels.DefaultPersistentPaper)
                : _paper.PersistentTextOpacityLevel is { } splitText
                    // Alt+wheel can split one paper while the global mode stays combined.
                    ? ExperimentalOpacityLevels.NormalizePaper(
                        splitText,
                        ExperimentalOpacityLevels.DefaultPersistentPaper)
                    : paperOpacity;
        }
        else if (!_controller.State.ExperimentalInactivePaperOpacity ||
                 _paper.IsCollapsed ||
                 expandedPaperInteractive)
        {
            paperOpacity = 1.0;
            textOpacity = 1.0;
        }
        else
        {
            paperOpacity = ExperimentalOpacityLevels.NormalizePaper(
                _controller.State.ExperimentalInactivePaperOpacityLevel,
                ExperimentalOpacityLevels.DefaultInactivePaper);
            textOpacity = paperOpacity;
        }

        // Custom patch (dev branch): layered windows let clicks fall through pixels
        // whose alpha is zero. At 0% paper+text the window would become unreachable,
        // so keep a 1/255 input shield across the window whenever either layer is
        // faded. It is visually imperceptible and keeps wheel/click recovery alive.
        _windowHost.Background = paperOpacity < 0.999 || textOpacity < 0.999
            ? OpacityInputShieldBrush
            : Brushes.Transparent;
        _paperChrome.SetSurfaceOpacity(
            paperOpacity,
            animate && _controller.State.EnableAnimations
                ? ExperimentalOpacityTransitionMilliseconds
                : 0);
        SetExperimentalVisualOpacity(_formContentHost, textOpacity, animate);
        // Custom patch (dev branch): the scrollbar is paper chrome, not text. The content
        // host already multiplies text opacity, so divide it out to make the bar follow
        // the paper channel (or whichever channel is lower).
        ApplyScrollBarPaperOpacity(paperOpacity, textOpacity);

        if ((_controller.State.ExperimentalRestingCapsuleOpacity ||
             _controller.IsAdvancedCapsuleTransparent(_paper)) &&
            _capsuleOpacityHost != null)
        {
            var ordinaryCapsuleInteractive =
                _capsuleOpacityHost.IsMouseOver ||
                _capsulePointerState != CapsulePointerState.Idle ||
                ownMenuOpen;
            var capsuleOpacity = _controller.IsAdvancedCapsuleTransparent(_paper)
                ? _controller.AdvancedShortcutOpacity
                : !_paper.IsCollapsed ||
                  (ordinaryCapsuleInteractive &&
                   !_controller.State.ExperimentalRestingCapsuleOpacityAlways)
                    ? 1.0
                    : ExperimentalOpacityLevels.Normalize(
                        _controller.State.ExperimentalRestingCapsuleOpacityLevel,
                        ExperimentalOpacityLevels.DefaultRestingCapsule);
            SetExperimentalVisualOpacity(
                _capsuleOpacityHost,
                capsuleOpacity,
                animate);
        }

        RefreshExperimentalFocusPresentation(animate);
    }

    private bool HasOpenOwnedContextMenu()
    {
        for (var i = _themedContextMenus.Count - 1; i >= 0; i--)
        {
            if (_themedContextMenus[i].TryGetTarget(out var menu))
            {
                if (menu.IsOpen || menu is MaterialContextMenu { IsOpening: true })
                {
                    return true;
                }
            }
            else
            {
                _themedContextMenus.RemoveAt(i);
            }
        }

        return false;
    }

    private void CancelExperimentalAutoCollapse()
    {
        _experimentalAutoCollapseGeneration++;
    }

    private void ScheduleExperimentalAutoCollapse(bool blockedAtDeactivation)
    {
        var generation = ++_experimentalAutoCollapseGeneration;
        if (blockedAtDeactivation ||
            !_controller.State.ExperimentalCollapsePaperOnDeactivate ||
            !_controller.State.UseCapsuleMode ||
            _paper.IsCollapsed)
        {
            return;
        }

        var timer = new DispatcherTimer(
            DispatcherPriority.ContextIdle,
            Dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(140)
        };
        EventHandler? tick = null;
        tick = (_, _) =>
        {
            timer.Stop();
            if (tick != null)
            {
                timer.Tick -= tick;
            }

            if (generation != _experimentalAutoCollapseGeneration ||
                !CanAutomaticallyCollapseNow())
            {
                return;
            }

            SetCollapsedState(true);
        };
        timer.Tick += tick;
        timer.Start();
    }

    private bool CanAutomaticallyCollapseNow() =>
        _windowLifecycle == PaperWindowLifecycleState.Alive &&
        _controller.State.ExperimentalCollapsePaperOnDeactivate &&
        _controller.State.UseCapsuleMode &&
        !IsActive &&
        IsVisible &&
        _paper.IsVisible &&
        !_paper.IsCollapsed &&
        WindowState != WindowState.Minimized &&
        !HasExperimentalAutoCollapseBlocker() &&
        CanDisplayAsCapsule();

    private bool HasExperimentalAutoCollapseBlocker() =>
        IsExperimentalPassive ||
        _advancedInteractionLocked ||
        IsBuiltInFindOpen ||
        _isEditingTitle ||
        _titleBarDragSession != null ||
        _todoDrag?.IsDragging == true ||
        _topBarDrag?.IsDragging == true ||
        (Mouse.Captured is DependencyObject captured &&
            IsDescendantOf(captured, this)) ||
        HasOpenOwnedContextMenu() ||
        HasOpenComboBox(_paperChrome);

    private static bool HasOpenComboBox(DependencyObject? root)
    {
        if (root == null)
        {
            return false;
        }
        if (root is ComboBox { IsDropDownOpen: true })
        {
            return true;
        }

        var childCount = VisualTreeHelper.GetChildrenCount(root);
        for (var index = 0; index < childCount; index++)
        {
            if (HasOpenComboBox(VisualTreeHelper.GetChild(root, index)))
            {
                return true;
            }
        }
        return false;
    }

    private void SetExperimentalVisualOpacity(
        UIElement? element,
        double target,
        bool animate)
    {
        if (element == null)
        {
            return;
        }

        target = Math.Clamp(target, 0, 1);
        var opacityBase = (double)element.GetAnimationBaseValue(
            UIElement.OpacityProperty);
        if (Math.Abs(element.Opacity - target) < 0.001 &&
            Math.Abs(opacityBase - target) < 0.001)
        {
            return;
        }

        if (animate &&
            _controller.State.EnableAnimations &&
            IsVisible)
        {
            AnimationHelper.FadeTo(
                element,
                target,
                ExperimentalOpacityTransitionMilliseconds,
                AnimationHelper.QuickEase);
            return;
        }

        element.BeginAnimation(UIElement.OpacityProperty, null);
        element.Opacity = target;
    }

    // Custom patch (dev branch): scrollbars are chrome. Apply the paper channel to them
    // without letting the content host's text opacity multiply twice: the bar's own
    // opacity is paper/text, so its effective value is min(paper, text).
    private void ApplyScrollBarPaperOpacity(double paperOpacity, double textOpacity)
    {
        var ratio = textOpacity > 0.001
            ? Math.Clamp(paperOpacity / textOpacity, 0, 1)
            : 1.0;
        if (ratio >= 0.999 && _appliedScrollBarOpacity >= 0.999)
        {
            return;
        }

        _paperScrollBars.Clear();
        CollectPaperScrollBars(_formContentHost, _paperScrollBars);
        foreach (var bar in _paperScrollBars)
        {
            bar.BeginAnimation(UIElement.OpacityProperty, null);
            bar.Opacity = ratio;
        }
        _appliedScrollBarOpacity = ratio;
    }

    private static void CollectPaperScrollBars(
        DependencyObject root,
        List<ScrollBar> bars)
    {
        var childCount = VisualTreeHelper.GetChildrenCount(root);
        for (var index = 0; index < childCount; index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if (child is ScrollBar bar && !bars.Contains(bar))
            {
                bars.Add(bar);
            }
            CollectPaperScrollBars(child, bars);
        }
    }
}
