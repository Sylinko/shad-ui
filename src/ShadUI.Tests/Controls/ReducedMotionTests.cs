using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ShadUI.Themes;
using Xunit;

namespace ShadUI.Tests.Controls;

public sealed class ReducedMotionTests
{
    public ReducedMotionTests()
    {
        AvaloniaTestFixture.EnsureInitialized();
    }

    [Fact]
    public void MotionAssist_WhenToggled_PropagatesToWindowDescendantsAndPopupRoot()
    {
        AvaloniaTestFixture.RunOnUIThread(() =>
        {
            EnsureShadTheme();
            MotionAssist.IsReducedMotion = false;
            var secondResources = new MotionResources();
            var child = new Border();
            var popupContent = new Border();
            var popup = new Popup { Child = popupContent };
            var rootPanel = new Panel { Children = { child, popup } };
            var window = new Window { Width = 300, Height = 200, Content = rootPanel };

            window.Show();
            try
            {
                popup.IsOpen = true;
                Dispatcher.UIThread.RunJobs();

                Assert.False(MotionAssist.GetIsReducedMotion(window));
                Assert.False(MotionAssist.GetIsReducedMotion(child));
                Assert.False(MotionAssist.GetIsReducedMotion(popupContent));
                Assert.Equal(false, secondResources[MotionAssist.IsReducedMotionResourceKey]);

                MotionAssist.IsReducedMotion = true;
                Dispatcher.UIThread.RunJobs();

                Assert.True(MotionAssist.GetIsReducedMotion(window));
                Assert.True(MotionAssist.GetIsReducedMotion(child));
                Assert.True(MotionAssist.GetIsReducedMotion(popupContent));
                Assert.Equal(true, secondResources[MotionAssist.IsReducedMotionResourceKey]);

                MotionAssist.IsReducedMotion = false;
                Dispatcher.UIThread.RunJobs();

                Assert.False(MotionAssist.GetIsReducedMotion(window));
                Assert.False(MotionAssist.GetIsReducedMotion(child));
                Assert.False(MotionAssist.GetIsReducedMotion(popupContent));
                Assert.Equal(false, secondResources[MotionAssist.IsReducedMotionResourceKey]);
            }
            finally
            {
                MotionAssist.IsReducedMotion = false;
                popup.IsOpen = false;
                window.Close();
            }
        });
    }

    [Fact]
    public void Menu_WhenReducedMotionEnabled_TogglesVisibilityAndOpacityOnIsEnabledChange()
    {
        AvaloniaTestFixture.RunOnUIThread(() =>
        {
            EnsureShadTheme();
            MotionAssist.IsReducedMotion = true;
            var menu = new Menu { IsEnabled = true };
            var window = new Window { Width = 300, Height = 200, Content = menu };

            window.Show();
            try
            {
                menu.ApplyTemplate();
                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();

                var layoutTransform = menu.GetVisualDescendants().OfType<LayoutTransformControl>().FirstOrDefault(x => x.Name == "LayoutTransform");
                Assert.NotNull(layoutTransform);
                Assert.True(layoutTransform.IsVisible);
                Assert.Equal(1d, layoutTransform.Opacity);

                menu.IsEnabled = false;
                Dispatcher.UIThread.RunJobs();

                Assert.False(layoutTransform.IsVisible);
                Assert.Equal(0d, layoutTransform.Opacity);

                menu.IsEnabled = true;
                Dispatcher.UIThread.RunJobs();

                Assert.True(layoutTransform.IsVisible);
                Assert.Equal(1d, layoutTransform.Opacity);
            }
            finally
            {
                MotionAssist.IsReducedMotion = false;
                window.Close();
            }
        });
    }

    [Fact]
    public void DialogHost_WhenReducedMotionEnabled_DismissesAndReleasesLayer()
    {
        AvaloniaTestFixture.RunOnUIThread(() =>
        {
            EnsureShadTheme();
            MotionAssist.IsReducedMotion = true;
            var host = new DialogHost();
            var window = new Window { Width = 400, Height = 300, Content = host };
            window.Show();
            try
            {
                host.ApplyTemplate();
                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();

                var layers = host.GetVisualDescendants().OfType<Panel>().FirstOrDefault(x => x.Name == "PART_Layers");
                Assert.NotNull(layers);

                DialogResult? result = null;
                var content = new SimpleDialog { Content = new TextBlock { Text = "Hello" } };
                Assert.True(host.Show(content, r => result = r, new DialogOptions()));
                Dispatcher.UIThread.RunJobs();

                Assert.True(host.IsDialogOpen);
                Assert.Single(layers.Children);

                host.CloseAll(DialogResult.Primary);
                Assert.Equal(DialogResult.Primary, result);

                if (layers.Children.Count > 0)
                {
                    var frame = new DispatcherFrame();
                    void HandleChildrenChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
                    {
                        if (layers.Children.Count == 0)
                        {
                            frame.Continue = false;
                        }
                    }

                    layers.Children.CollectionChanged += HandleChildrenChanged;
                    using var timeoutTimer = new Timer(
                        _ => Dispatcher.UIThread.Post(() => frame.Continue = false),
                        null,
                        TimeSpan.FromSeconds(2),
                        Timeout.InfiniteTimeSpan);
                    try
                    {
                        Dispatcher.UIThread.PushFrame(frame);
                    }
                    finally
                    {
                        layers.Children.CollectionChanged -= HandleChildrenChanged;
                    }
                }

                Assert.False(host.IsDialogOpen);
                Assert.Empty(layers.Children);
            }
            finally
            {
                MotionAssist.IsReducedMotion = false;
                window.Close();
            }
        });
    }

    [Fact]
    public void ToastHost_WhenReducedMotionEnabled_DismissesWithinReducedDuration()
    {
        AvaloniaTestFixture.RunOnUIThread(() =>
        {
            EnsureShadTheme();
            MotionAssist.IsReducedMotion = true;
            var host = new ToastHost();
            var window = new Window { Width = 400, Height = 300, Content = host };
            window.Show();
            try
            {
                host.ApplyTemplate();
                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();

                ToastResult? result = null;
                var previousContext = SynchronizationContext.Current;
                SynchronizationContext.SetSynchronizationContext(new AvaloniaSynchronizationContext());
                try
                {
                    var toast = host.CreateToast("Test").ShowInfo();
                    toast.CloseRequested += (_, args) => result = args;
                    Dispatcher.UIThread.RunJobs();
                    AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                    Dispatcher.UIThread.RunJobs();

                    host.DismissToast(toast, ToastResult.Dismissed);
                    Assert.Equal(ToastResult.Dismissed, result);

                    WaitOnDispatcher(() => !host.GetVisualDescendants().OfType<Toast>().Any(), TimeSpan.FromSeconds(2));
                    Assert.False(host.GetVisualDescendants().OfType<Toast>().Any());
                }
                finally
                {
                    SynchronizationContext.SetSynchronizationContext(previousContext);
                }
            }
            finally
            {
                MotionAssist.IsReducedMotion = false;
                window.Close();
            }
        });
    }

    private static void WaitOnDispatcher(Func<bool> condition, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (!condition() && DateTime.UtcNow < deadline)
        {
            Thread.Sleep(15);
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
        }
    }

    [Fact]
    public void Button_WithIcon_PreservesRenderTransformTransitionAndDisablesUnderReducedMotion()
    {
        AvaloniaTestFixture.RunOnUIThread(() =>
        {
            EnsureShadTheme();
            MotionAssist.IsReducedMotion = false;
            var button = new Button { Content = "Click" };
            ButtonAssist.SetIcon(button, new Border());
            var reducedButton = new Button { Content = "Reduced" };
            ButtonAssist.SetIcon(reducedButton, new Border());
            var window = new Window { Width = 300, Height = 200, Content = button };

            window.Show();
            try
            {
                button.ApplyTemplate();
                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();

                var container = button.GetVisualDescendants().OfType<ButtonContentPresenter>().FirstOrDefault(x => x.Name == "PART_Container");
                Assert.NotNull(container);
                Assert.NotNull(container.Transitions);
                Assert.Equal(2, container.Transitions.Count);
                Assert.Contains(container.Transitions, t => t is TransformOperationsTransition transform && transform.Property == Visual.RenderTransformProperty);
                Assert.Contains(container.Transitions, t => t is DoubleTransition);

                MotionAssist.IsReducedMotion = true;
                Dispatcher.UIThread.RunJobs();
                Assert.Null(container.Transitions);

                MotionAssist.IsReducedMotion = false;
                Dispatcher.UIThread.RunJobs();
                Assert.NotNull(container.Transitions);
                Assert.Equal(2, container.Transitions.Count);
                Assert.Contains(container.Transitions, t => t is TransformOperationsTransition transform && transform.Property == Visual.RenderTransformProperty);

                MotionAssist.IsReducedMotion = true;
                window.Content = reducedButton;
                reducedButton.ApplyTemplate();
                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();

                var reducedContainer = reducedButton.GetVisualDescendants().OfType<ButtonContentPresenter>().FirstOrDefault(x => x.Name == "PART_Container");
                Assert.NotNull(reducedContainer);
                Assert.Null(reducedContainer.Transitions);

                MotionAssist.IsReducedMotion = false;
                Dispatcher.UIThread.RunJobs();
                Assert.NotNull(reducedContainer.Transitions);
                Assert.Equal(2, reducedContainer.Transitions.Count);
                Assert.Contains(reducedContainer.Transitions, t => t is TransformOperationsTransition transform && transform.Property == Visual.RenderTransformProperty);
            }
            finally
            {
                MotionAssist.IsReducedMotion = false;
                window.Close();
            }
        });
    }

    private static void EnsureShadTheme()
    {
        if (Application.Current is { Styles: var appStyles } && !appStyles.OfType<ShadTheme>().Any())
        {
            appStyles.Add(new ShadTheme());
        }
    }
}
