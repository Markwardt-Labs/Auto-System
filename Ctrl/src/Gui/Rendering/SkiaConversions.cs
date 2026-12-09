namespace Markwardt.ControlScript;

/// <summary>
/// Conversions from the scene model's plain types to Skia types.
/// </summary>
internal static class SkiaConversions
{
    extension(SceneColor color)
    {
        /// <summary>
        /// Converts the color.
        /// </summary>
        /// <returns>The Skia color.</returns>
        public SKColor ToSkia()
            => new(color.R, color.G, color.B, color.A);
    }

    extension(SceneRect rect)
    {
        /// <summary>
        /// Converts the rectangle.
        /// </summary>
        /// <returns>The Skia rectangle.</returns>
        public SKRect ToSkia()
            => new((float)rect.X, (float)rect.Y, (float)rect.Right, (float)rect.Bottom);
    }

    extension(SceneCornerRadii radii)
    {
        /// <summary>
        /// Builds a rounded rectangle, optionally shrinking every radius for an inset border or padding box.
        /// </summary>
        /// <param name="rect">The rectangle.</param>
        /// <param name="inset">The amount to subtract from each radius.</param>
        /// <returns>The rounded rectangle.</returns>
        public SKRoundRect ToRoundRect(SKRect rect, double inset = 0)
        {
            SKPoint Radius(double value)
            {
                float radius = (float)Math.Max(0, value - inset);
                return new SKPoint(radius, radius);
            }

            SKRoundRect result = new();
            result.SetRectRadii(rect, [Radius(radii.TopLeft), Radius(radii.TopRight), Radius(radii.BottomRight), Radius(radii.BottomLeft)]);
            return result;
        }
    }
}
