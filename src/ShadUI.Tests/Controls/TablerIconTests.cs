using Avalonia;
using Avalonia.Media;
using Tabler.Avalonia;
using Tabler.Avalonia.Internal;
using Xunit;

namespace ShadUI.Tests.Controls;

public class TablerIconTests : AvaloniaTestFixture
{
    [Fact]
    public void OutlineAndFilledEnums_AllMembers_ShareExactValuesWithTablerIconKind()
    {
        foreach (var outlineKind in Enum.GetValues<TablerOutlineIconKind>())
        {
            var unified = (TablerIconKind)outlineKind;
            Assert.True(Enum.IsDefined(unified));
            Assert.Equal(unified.ToString(), outlineKind.ToString());
        }

        foreach (var filledKind in Enum.GetValues<TablerFilledIconKind>())
        {
            var unified = (TablerIconKind)filledKind;
            Assert.True(Enum.IsDefined(unified));
            Assert.Equal(unified.ToString(), filledKind.ToString());
        }
    }

    [Fact]
    public void HasOutlineAndHasFilled_AcrossAllEnumValues_MatchSubsetEnums()
    {
        var outlineSet = Enum.GetValues<TablerOutlineIconKind>().Select(x => (int)x).ToHashSet();
        var filledSet = Enum.GetValues<TablerFilledIconKind>().Select(x => (int)x).ToHashSet();

        foreach (var kind in Enum.GetValues<TablerIconKind>())
        {
            Assert.Equal(outlineSet.Contains((int)kind), kind.HasOutline());
            Assert.Equal(filledSet.Contains((int)kind), kind.HasFilled());
        }

        Assert.Equal(5491, outlineSet.Count);
        Assert.Equal(1054, filledSet.Count);
    }

    [Fact]
    public void LucideMappedSlots_KnownSerializedValues_PreserveOriginalIntegerIds()
    {
        Assert.Equal(5, (int)TablerIconKind.AirConditioning);
        Assert.Equal(124, (int)TablerIconKind.Trolley);
        Assert.Equal(1283, (int)TablerIconKind.Search);
        Assert.Equal(318, (int)TablerIconKind.Check);
        Assert.Equal(1166, (int)TablerIconKind.Plus);
        Assert.Equal(812, (int)TablerIconKind.Home);
        Assert.Equal(215, (int)TablerIconKind.Robot);
        Assert.Equal(349, (int)TablerIconKind.AlertCircle);
        Assert.Equal(740, (int)TablerIconKind.BrandGithub);
        Assert.Equal(1510, (int)TablerIconKind.AlignLeftJustified);
        Assert.Equal(1556, (int)TablerIconKind.Trash);
        Assert.Equal(1681, (int)TablerIconKind.Tool);
        Assert.Equal(1516, (int)TablerIconKind.ListSearch);
        Assert.Equal(221, (int)TablerIconKind.Packages);
        Assert.Equal(705, (int)TablerIconKind.ArrowsMaximize);
        Assert.Equal(893, (int)TablerIconKind.Checklist);
        Assert.Equal(898, (int)TablerIconKind.Filter);
        Assert.True((int)TablerIconKind.BellRinging >= 1702);
    }

    [Fact]
    public void LegacyAliasedSlots_SharedOffsets_ResolveIdenticalArtworkWithoutEnumPollution()
    {
        RunOnUIThread(() =>
        {
            for (var id = 0; id < 1702; id++)
            {
                Assert.True(((TablerIconKind)id).HasOutline());
            }

            Assert.False(Enum.IsDefined((TablerIconKind)359));
            Assert.False(Enum.IsDefined((TablerIconKind)1557));
            Assert.False(Enum.IsDefined((TablerIconKind)1685));
            Assert.False(Enum.IsDefined((TablerIconKind)750));

            Assert.True(((TablerIconKind)359).HasOutline());
            Assert.True(((TablerIconKind)359).HasFilled());
            Assert.Same(
                TablerIconData.GetArtwork(TablerIconKind.CircleCheck, isFilled: false),
                TablerIconData.GetArtwork((TablerIconKind)359, isFilled: false));
            Assert.Same(
                TablerIconData.GetArtwork(TablerIconKind.CircleCheck, isFilled: true),
                TablerIconData.GetArtwork((TablerIconKind)359, isFilled: true));

            Assert.Same(
                TablerIconData.GetArtwork(TablerIconKind.Trash, isFilled: false),
                TablerIconData.GetArtwork((TablerIconKind)1557, isFilled: false));
            Assert.Same(
                TablerIconData.GetArtwork(TablerIconKind.Bolt, isFilled: false),
                TablerIconData.GetArtwork((TablerIconKind)1685, isFilled: false));
            Assert.Same(
                TablerIconData.GetArtwork(TablerIconKind.DeviceGamepad3, isFilled: false),
                TablerIconData.GetArtwork((TablerIconKind)716, isFilled: false));
            Assert.Same(
                TablerIconData.GetArtwork(TablerIconKind.LayoutGrid, isFilled: false),
                TablerIconData.GetArtwork((TablerIconKind)752, isFilled: false));
            Assert.Same(
                TablerIconData.GetArtwork(TablerIconKind.HandGrab, isFilled: false),
                TablerIconData.GetArtwork((TablerIconKind)768, isFilled: false));
            Assert.Same(
                TablerIconData.GetArtwork(TablerIconKind.Gizmo, isFilled: false),
                TablerIconData.GetArtwork((TablerIconKind)1041, isFilled: false));
            Assert.Same(
                TablerIconData.GetArtwork(TablerIconKind.Bath, isFilled: false),
                TablerIconData.GetArtwork((TablerIconKind)1326, isFilled: false));
            Assert.Same(
                TablerIconData.GetArtwork(TablerIconKind.Route, isFilled: false),
                TablerIconData.GetArtwork((TablerIconKind)1658, isFilled: false));

            Assert.Equal(TablerIconKind.CircleCheck, ((TablerIconKind)359).Normalize());
            Assert.Equal(TablerIconKind.Trash, ((TablerIconKind)1557).Normalize());
            Assert.Equal(TablerIconKind.Bolt, ((TablerIconKind)1685).Normalize());
            Assert.Equal(TablerIconKind.School, ((TablerIconKind)750).Normalize());
            Assert.Equal(TablerIconKind.DeviceGamepad3, ((TablerIconKind)716).Normalize());
            Assert.Equal(TablerIconKind.Home, TablerIconKind.Home.Normalize());
            Assert.Equal((TablerIconKind)(-1), ((TablerIconKind)(-1)).Normalize());
        });
    }

    [Fact]
    public void BinaryCatalog_DecodeEveryOutlineAndFilledIcon_SucceedsWithoutError()
    {
        RunOnUIThread(() =>
        {
            foreach (var outlineKind in Enum.GetValues<TablerOutlineIconKind>())
            {
                var artwork = TablerIconData.GetArtwork((TablerIconKind)outlineKind, isFilled: false);
                Assert.NotNull(artwork);
                Assert.True(
                    artwork.Stroke is not null ||
                    artwork.Fill is not null ||
                    artwork.FillAndStroke is not null ||
                    artwork.HalfOpacityStroke is not null);
            }

            foreach (var filledKind in Enum.GetValues<TablerFilledIconKind>())
            {
                var artwork = TablerIconData.GetArtwork((TablerIconKind)filledKind, isFilled: true);
                Assert.NotNull(artwork);
                Assert.NotNull(artwork.Fill);
            }

            var dice = TablerIconData.GetArtwork(TablerIconKind.Dice5, isFilled: false);
            Assert.NotNull(dice);
            Assert.NotNull(dice.Stroke);
            Assert.NotNull(dice.FillAndStroke);

            var pct = TablerIconData.GetArtwork(TablerIconKind.Percentage60, isFilled: false);
            Assert.NotNull(pct);
            Assert.NotNull(pct.Stroke);
            Assert.NotNull(pct.Fill);

            var parsinta = TablerIconData.GetArtwork(TablerIconKind.BrandParsinta, isFilled: false);
            Assert.NotNull(parsinta);
            Assert.NotNull(parsinta.Stroke);
            Assert.NotNull(parsinta.HalfOpacityStroke);
        });
    }

    [Fact]
    public void TablerIcon_UnsupportedFilledOrUnknownSlot_ResolvesNullArtworkAndRendersSafely()
    {
        RunOnUIThread(() =>
        {
            Assert.False(TablerIconKind.Robot.HasFilled());
            Assert.Null(TablerIconData.GetArtwork(TablerIconKind.Robot, isFilled: true));
            Assert.Same(
                TablerIconData.GetArtwork(TablerIconKind.Robot, isFilled: false),
                TablerIconData.GetArtwork(TablerIconKind.Robot, isFilled: true, canFallbackToOutline: true));
            Assert.Null(TablerIconData.GetArtwork((TablerIconKind)(-1), isFilled: false));
            Assert.Null(TablerIconData.GetArtwork((TablerIconKind)999_999, isFilled: true));

            var icon = new TablerIcon
            {
                Kind = TablerIconKind.Robot,
                IsFilled = true,
                Foreground = Brushes.Black
            };
            Assert.True(icon.CanFallbackToOutline);
            Assert.Equal(1.8d, icon.StrokeWidth);
            icon.Measure(new Size(48, 48));
            Assert.Equal(new Size(24, 24), icon.DesiredSize);

            icon.CanFallbackToOutline = false;
            icon.Measure(new Size(48, 48));
            Assert.Equal(new Size(24, 24), icon.DesiredSize);

            var outlineIcon = new TablerOutlineIcon
            {
                Kind = TablerOutlineIconKind.Heart,
                Size = 18
            };
            outlineIcon.Measure(new Size(48, 48));
            Assert.Equal(new Size(18, 18), outlineIcon.DesiredSize);

            var filledIcon = new TablerFilledIcon
            {
                Kind = TablerFilledIconKind.Heart,
                Size = 32
            };
            filledIcon.Measure(new Size(48, 48));
            Assert.Equal(new Size(32, 32), filledIcon.DesiredSize);
        });
    }
}
