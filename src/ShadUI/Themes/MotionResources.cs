using Avalonia.Controls;

namespace ShadUI.Themes;

/// <summary>
/// A <see cref="ResourceDictionary"/> that mirrors <see cref="MotionAssist.IsReducedMotion"/> into
/// <see cref="MotionAssist.IsReducedMotionResourceKey"/> for runtime AXAML propagation.
/// Supports multiple instances so headless tests and nested theme scopes never throw or leak.
/// </summary>
public sealed class MotionResources : ResourceDictionary
{
    private static readonly List<WeakReference<MotionResources>> Instances = [];
    private static readonly Lock SyncRoot = new();

    public MotionResources()
    {
        this[MotionAssist.IsReducedMotionResourceKey] = MotionAssist.IsReducedMotion;
        lock (SyncRoot)
        {
            Instances.Add(new WeakReference<MotionResources>(this));
        }
    }

    internal static void NotifyChanged(bool isReducedMotion)
    {
        List<MotionResources>? liveInstances = null;
        lock (SyncRoot)
        {
            for (var index = Instances.Count - 1; index >= 0; index--)
            {
                if (Instances[index].TryGetTarget(out var instance))
                {
                    liveInstances ??= [];
                    liveInstances.Add(instance);
                }
                else
                {
                    Instances.RemoveAt(index);
                }
            }
        }

        if (liveInstances is null) return;
        foreach (var instance in liveInstances)
        {
            instance[MotionAssist.IsReducedMotionResourceKey] = isReducedMotion;
        }
    }
}
