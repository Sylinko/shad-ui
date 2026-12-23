using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Themes.Simple;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Xunit;

namespace ShadUI.Tests.Controls;

public sealed class MorphingToolTipTests
{
    internal sealed class TestShadWindow : ShadWindow;

    private sealed class TipViewModel : AvaloniaObject
    {
        public static readonly StyledProperty<string> LabelProperty =
            AvaloniaProperty.Register<TipViewModel, string>(nameof(Label), string.Empty);

        public string Label
        {
            get => GetValue(LabelProperty);
            set => SetValue(LabelProperty, value);
        }
    }

    public MorphingToolTipTests()
    {
        AvaloniaTestFixture.EnsureInitialized();
    }

    [Fact]
    public void ShadWindow_WhenMorphingEnabledToggledOrClosed_ManagesNativeServiceAndDisablesPopupAssist()
    {
        AvaloniaTestFixture.RunOnUIThread(() =>
        {
            Panel? toolTipHost = null;
            var window = CreateTestShadWindow(host => toolTipHost = host);

            window.Show();
            try
            {
                FlushLayout(window);
                Assert.True(window.IsMorphingToolTipEnabled);
                Assert.False(ToolTip.GetServiceEnabled(window));

                var popup = Assert.Single(Assert.IsType<Panel>(toolTipHost).Children.OfType<Popup>());
                Assert.False(PopupAssist.GetIsOpenAnimationEnabled(popup));

                window.IsMorphingToolTipEnabled = false;
                Assert.True(ToolTip.GetServiceEnabled(window));

                window.IsMorphingToolTipEnabled = true;
                Assert.False(ToolTip.GetServiceEnabled(window));
            }
            finally
            {
                window.Close();
            }

            Assert.True(ToolTip.GetServiceEnabled(window));
        });
    }

    [Fact]
    public void ToolTipAssistIsHitTestVisibleFalse_OnNativeToolTip_BindsPopupHitTestVisibleFalse()
    {
        AvaloniaTestFixture.RunOnUIThread(() =>
        {
            var toolTip = new ToolTip { Content = "Fallback tip" };
            var popup = new Popup { Child = toolTip };
            var window = new Window
            {
                Width = 300,
                Height = 200,
                Content = new Panel { Children = { popup } },
            };
            window.Styles.Add(new SimpleTheme());

            window.Show();
            try
            {
                ToolTipAssist.SetIsHitTestVisible(toolTip, false);
                popup.IsOpen = true;
                FlushLayout(window);
                Assert.False(popup.IsHitTestVisible);

                ToolTipAssist.SetIsHitTestVisible(toolTip, true);
                FlushLayout(window);
                Assert.True(popup.IsHitTestVisible);
            }
            finally
            {
                popup.IsOpen = false;
                window.Close();
            }
        });
    }

    [Fact]
    public void MorphingToolTip_WhenSwitchingBetweenVisualTips_DoesNotThrowDuplicateParentError()
    {
        WithHostedShadWindow((window, canvas, hostPanel) =>
        {
            var btnA = CreateButton("A", 30, 120, 50, 24, new TextBlock { Text = "First visual tip" });
            var btnB = CreateButton("B", 160, 120, 50, 24, new TextBlock { Text = "Second visual tip" });
            ToolTip.SetShowDelay(btnA, 0);
            ToolTip.SetShowDelay(btnB, 0);
            canvas.Children.Add(btnA);
            canvas.Children.Add(btnB);
            FlushLayout(window);

            var popup = Assert.Single(hostPanel.Children.OfType<Popup>());

            window.MouseMove(new Point(55, 132));
            FlushLayout(window);
            Assert.True(popup.IsOpen);

            window.MouseMove(new Point(185, 132));
            FlushLayout(window);
            Assert.True(popup.IsOpen);

            window.MouseMove(new Point(55, 132));
            FlushLayout(window);
            Assert.True(popup.IsOpen);
        });
    }

    [Fact]
    public void MorphingToolTip_WhenTipUsesDataContextBindingAndResizesDynamically_InheritsTargetDataContextAndAdaptsSize()
    {
        WithHostedShadWindow((window, canvas, hostPanel) =>
        {
            window.DataContext = new TipViewModel { Label = "Window scope" };
            var targetVm = new TipViewModel { Label = "Hi" };

            var tipTextBlock = new TextBlock();
            tipTextBlock.Bind(TextBlock.TextProperty, new Binding(nameof(TipViewModel.Label)));

            var button = CreateButton("Item", 120, 160, 60, 24, tipTextBlock);
            button.DataContext = targetVm;
            ToolTip.SetShowDelay(button, 0);
            canvas.Children.Add(button);
            FlushLayout(window);

            var popup = Assert.Single(hostPanel.Children.OfType<Popup>());
            window.MouseMove(new Point(150, 172));
            FlushLayout(window);

            Assert.True(popup.IsOpen);
            Assert.Equal("Hi", tipTextBlock.Text);

            var popupChild = Assert.IsAssignableFrom<Visual>(popup.Child);
            var card = popupChild.GetVisualDescendants().OfType<SmoothBorder>().First(b => b.Classes.Contains("morphing-tooltip-shadow"));
            var initialWidth = card.Width;

            targetVm.Label = "Much longer dynamically updated tooltip text value";
            FlushUntilSettled(window);

            Assert.Equal(targetVm.Label, tipTextBlock.Text);
            Assert.True(card.Width > initialWidth + 40);
        });
    }

    [Fact]
    public void MorphingToolTip_WhenContentResizesDuringWarmMorph_RetargetsAndSettlesToUpdatedSize()
    {
        WithHostedShadWindow((window, canvas, hostPanel) =>
        {
            var targetVm = new TipViewModel { Label = "B" };
            var tipB = new TextBlock();
            tipB.Bind(TextBlock.TextProperty, new Binding(nameof(TipViewModel.Label)));

            var btnA = CreateButton("A", 80, 160, 50, 24, "A");
            var btnB = CreateButton("B", 160, 160, 50, 24, tipB);
            btnB.DataContext = targetVm;
            ToolTip.SetShowDelay(btnA, 0);
            ToolTip.SetShowDelay(btnB, 0);
            canvas.Children.Add(btnA);
            canvas.Children.Add(btnB);
            FlushLayout(window);

            var popup = Assert.Single(hostPanel.Children.OfType<Popup>());
            window.MouseMove(new Point(105, 172));
            FlushLayout(window);

            var popupChild = Assert.IsAssignableFrom<Visual>(popup.Child);
            var card = popupChild.GetVisualDescendants().OfType<SmoothBorder>().First(b => b.Classes.Contains("morphing-tooltip-shadow"));
            var initialWidth = card.Width;

            window.MouseMove(new Point(185, 172));
            FlushLayout(window);
            targetVm.Label = "Expanded content arriving while morph animation is still running";
            FlushUntilSettled(window);

            Assert.Equal(targetVm.Label, tipB.Text);
            Assert.True(card.Width > initialWidth + 80);
        });
    }

    [Fact]
    public void MorphingToolTip_WhenContentTemplateIsSharedAcrossTargets_RendersTemplateAndSwitchesCleanly()
    {
        WithHostedShadWindow((window, canvas, hostPanel) =>
        {
            var sharedTemplate = new FuncDataTemplate<TipViewModel>((vm, _) => new TextBlock { Text = vm?.Label });
            var vmA = new TipViewModel { Label = "Template A" };
            var vmB = new TipViewModel { Label = "Template B" };

            var btnA = CreateButton("A", 60, 160, 50, 24, vmA);
            var btnB = CreateButton("B", 130, 160, 50, 24, vmB);
            var btnC = CreateButton("C", 200, 160, 50, 24, "Plain C");
            ToolTipAssist.SetContentTemplate(btnA, sharedTemplate);
            ToolTipAssist.SetContentTemplate(btnB, sharedTemplate);
            ToolTip.SetShowDelay(btnA, 0);
            ToolTip.SetShowDelay(btnB, 0);
            ToolTip.SetShowDelay(btnC, 0);
            canvas.Children.Add(btnA);
            canvas.Children.Add(btnB);
            canvas.Children.Add(btnC);
            FlushLayout(window);

            var popup = Assert.Single(hostPanel.Children.OfType<Popup>());
            var popupChild = Assert.IsAssignableFrom<Visual>(popup.Child);

            window.MouseMove(new Point(85, 172));
            FlushLayout(window);
            Assert.True(popup.IsOpen);
            Assert.Contains(popupChild.GetVisualDescendants().OfType<TextBlock>(), tb => tb.Text == "Template A");

            window.MouseMove(new Point(155, 172));
            FlushUntilSettled(window);
            Assert.Contains(popupChild.GetVisualDescendants().OfType<TextBlock>(), tb => tb.Text == "Template B");

            window.MouseMove(new Point(225, 172));
            FlushUntilSettled(window);
            Assert.Contains(popupChild.GetVisualDescendants().OfType<TextBlock>(), tb => tb.Text == "Plain C");
            Assert.DoesNotContain(popupChild.GetVisualDescendants().OfType<TextBlock>(), tb => tb.Text == "Template B");

            window.MouseMove(new Point(500, 350));
            FlushUntilSettled(window);
        });
    }

    [Fact]
    public void Geometry_NearWorkAreaEdges_FlipsAndClampsWithinBounds()
    {
        var workArea = new Rect(0, 0, 800, 600);
        var cardSize = new Size(120, 32);

        foreach (var anchor in new[]
                 {
                     new Rect(0, 0, 24, 24),
                     new Rect(776, 0, 24, 24),
                     new Rect(0, 576, 24, 24),
                     new Rect(776, 576, 24, 24),
                 })
        {
            var result = MorphingToolTipGeometry.ComputeTargetPlacement(
                anchor,
                anchor.Center,
                cardSize,
                explicitPlacement: null,
                horizontalOffset: 0,
                verticalOffset: 0,
                workArea: workArea);
            var placed = new Rect(result.VisualTopLeft, cardSize);

            Assert.True(placed.Left >= workArea.Left);
            Assert.True(placed.Top >= workArea.Top);
            Assert.True(placed.Right <= workArea.Right);
            Assert.True(placed.Bottom <= workArea.Bottom);
        }
    }

    private static TestShadWindow CreateTestShadWindow(Action<Panel> onHostCreated)
    {
        var window = new TestShadWindow
        {
            Width = 600,
            Height = 400,
            Template = new FuncControlTemplate<ShadWindow>((target, scope) =>
            {
                var presenter = new ContentPresenter { Name = "PART_ContentPresenter" };
                presenter.Bind(ContentPresenter.ContentProperty, target.GetObservable(ContentControl.ContentProperty));
                var host = new Panel { Name = "PART_ToolTipHost", IsHitTestVisible = false };
                scope.Register("PART_ContentPresenter", presenter);
                scope.Register("PART_ToolTipHost", host);
                onHostCreated(host);
                var vlm = new VisualLayerManager
                {
                    Name = "PART_VisualLayerManager",
                    EnableOverlayLayer = true,
                    Child = new Panel { Children = { presenter, host } },
                };
                scope.Register("PART_VisualLayerManager", vlm);
                return vlm;
            }),
        };
        window.Styles.Add(new SimpleTheme());
        return window;
    }

    private static void WithHostedShadWindow(Action<TestShadWindow, Canvas, Panel> test)
    {
        AvaloniaTestFixture.RunOnUIThread(() =>
        {
            Panel? toolTipHost = null;
            var canvas = new Canvas { Width = 600, Height = 400 };
            var window = CreateTestShadWindow(host => toolTipHost = host);
            window.Content = canvas;

            window.Show();
            try
            {
                FlushLayout(window);
                test(window, canvas, Assert.IsType<Panel>(toolTipHost));
            }
            finally
            {
                window.Close();
            }
        });
    }

    private static Button CreateButton(string text, double left, double top, double width, double height, object tip)
    {
        var button = new Button
        {
            Content = text,
            Width = width,
            Height = height,
            Background = Brushes.Transparent,
        };
        Canvas.SetLeft(button, left);
        Canvas.SetTop(button, top);
        ToolTip.SetTip(button, tip);
        return button;
    }

    private static void FlushLayout(Window window)
    {
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }

    private static void FlushUntilSettled(Window window)
    {
        for (var i = 0; i < 8; i++)
        {
            Thread.Sleep(35);
            FlushLayout(window);
        }
    }
}
