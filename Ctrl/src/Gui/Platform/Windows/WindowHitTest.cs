namespace Markwardt.ControlScript;

/// <summary>
/// Tells the platform which parts of an undecorated window drag or resize it, so the window system handles them natively.
/// </summary>
internal interface IWindowHitTest
{
    /// <summary>
    /// Classifies a point of the window.
    /// </summary>
    /// <param name="x">The horizontal logical coordinate.</param>
    /// <param name="y">The vertical logical coordinate.</param>
    /// <returns>The area the point belongs to.</returns>
    WindowHitArea HitTest(double x, double y);
}
