using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using PaperTodo;

internal static partial class Program
{
    private static void PaperOpacityBehavior()
    {
        Check(ExperimentalOpacityLevels.NormalizePaper(0, 0.7) == 0,
            "Paper opacity must accept 0% instead of clamping to the capsule floor.");
        Check(ExperimentalOpacityLevels.NormalizePaper(-0.2, 0.7) == 0,
            "Negative paper opacity must clamp to 0%.");
        Check(Math.Abs(ExperimentalOpacityLevels.NormalizePaper(0.734, 0.7) - 0.75) < 0.001,
            "Paper opacity still snaps to the 5% step.");
        Check(Math.Abs(ExperimentalOpacityLevels.Normalize(0, 0.7) - 0.3) < 0.001,
            "Capsule opacity must keep the upstream 30% floor.");

        var paper = new PaperData
        {
            PersistentPaperOpacityLevel = 0,
            PersistentTextOpacityLevel = 0.5
        };
        var json = JsonSerializer.Serialize(paper);
        var restored = JsonSerializer.Deserialize<PaperData>(json)!;
        Check(restored.PersistentPaperOpacityLevel == 0 &&
              restored.PersistentTextOpacityLevel == 0.5,
            "Per-paper 0% paper opacity must survive serialization separately from a null (follow-global) value.");
        Check(!json.Contains("persistentPaperOpacityLevel\":null", StringComparison.Ordinal),
            "Null per-paper opacity values must stay out of the persisted JSON.");

        var untouched = JsonSerializer.Deserialize<PaperData>("{}")!;
        Check(untouched.PersistentPaperOpacityLevel is null &&
              untouched.PersistentTextOpacityLevel is null,
            "Old data without per-paper opacity fields must load as follow-global.");

        var border = new PaperChromeBorder();
        var shadow = new DropShadowEffect { Opacity = 0.22 };
        border.Effect = shadow;
        border.SetSurfaceOpacity(0, milliseconds: 0);
        Check(border.SurfaceOpacity == 0 && Math.Abs(shadow.Opacity) < 0.001,
            "A fully transparent paper surface must also remove the paper shadow.");
        border.SetSurfaceOpacity(0.5, milliseconds: 0);
        Check(Math.Abs(border.SurfaceOpacity - 0.5) < 0.001 &&
              Math.Abs(shadow.Opacity - 0.11) < 0.001,
            "Restoring surface opacity must scale the shadow from its original strength.");
        Check(Math.Abs(border.Opacity - 1.0) < 0.001,
            "Surface-only opacity must leave the chrome element (and its text children) fully opaque.");

        // Render the real surface paint and its child text separately. At 0% the red
        // paper must disappear while the black glyph pixels remain.
        var surface = new PaperChromeBorder
        {
            Width = 120,
            Height = 80,
            Background = Brushes.Red,
            CornerRadius = new CornerRadius(8),
            Child = new TextBlock
            {
                Text = "X",
                FontSize = 48,
                Foreground = Brushes.Black,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        };
        surface.Measure(new Size(120, 80));
        surface.Arrange(new Rect(0, 0, 120, 80));
        surface.UpdateLayout();
        var opaque = CountSurfaceAndTextPixels(surface);
        Check(opaque.Red > 1000 && opaque.Dark > 0,
            "A fully opaque paper must render its red surface and the black child text.");
        surface.SetSurfaceOpacity(0, milliseconds: 0);
        surface.UpdateLayout();
        var transparent = CountSurfaceAndTextPixels(surface);
        Check(transparent.Red == 0,
            "A 0% paper surface must render no paper background pixels.");
        Check(transparent.Dark > 0,
            "A 0% paper surface must keep the child text pixels visible.");
    }

    private static (int Red, int Dark) CountSurfaceAndTextPixels(PaperChromeBorder surface)
    {
        var bitmap = new RenderTargetBitmap(
            (int)surface.Width,
            (int)surface.Height,
            96,
            96,
            PixelFormats.Pbgra32);
        bitmap.Render(surface);
        var stride = (int)surface.Width * 4;
        var pixels = new byte[stride * (int)surface.Height];
        bitmap.CopyPixels(pixels, stride, 0);
        var red = 0;
        var dark = 0;
        for (var index = 0; index < pixels.Length; index += 4)
        {
            var blue = pixels[index];
            var green = pixels[index + 1];
            var alpha = pixels[index + 3];
            var redChannel = pixels[index + 2];
            if (alpha == 0)
            {
                continue;
            }
            if (redChannel > 200 && green < 80 && blue < 80)
            {
                red++;
            }
            if (redChannel < 80 && green < 80 && blue < 80)
            {
                dark++;
            }
        }
        return (red, dark);
    }
}
