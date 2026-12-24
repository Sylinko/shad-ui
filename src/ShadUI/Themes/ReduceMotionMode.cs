// ReSharper disable once CheckNamespace

namespace ShadUI;

/// <summary>
/// Represents how the application responds to reduced-motion accessibility preferences.
/// </summary>
public enum ReduceMotionMode
{
    /// <summary>
    /// Follows the operating system reduced-motion or animation setting.
    /// </summary>
    System = 0,

    /// <summary>
    /// Always reduces interface animations.
    /// </summary>
    On,

    /// <summary>
    /// Always plays full interface animations regardless of the operating system setting.
    /// </summary>
    Off,
}
