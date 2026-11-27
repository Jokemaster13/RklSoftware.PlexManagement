using FluentAssertions;
using RKLSoftware.PlexManagement.Core.Media;
using Xunit;

namespace RKLSoftware.PlexManagement.Tests;

public sealed class MediaDisplayTests
{
    [Fact]
    public void Movie_confirmation_includes_year_when_present()
    {
        MediaDisplay.MovieConfirmation("Dune", 2021).Should().Be("Dune (2021)");
        MediaDisplay.MovieConfirmation(" Heat ", null).Should().Be("Heat");
        MediaDisplay.MovieConfirmation("  ", 1995).Should().BeEmpty();
    }

    [Fact]
    public void Duration_formats_hours_and_minutes()
    {
        MediaDisplay.FormatDuration(9_300_000).Should().Be("2:35:00");
        MediaDisplay.FormatDuration(125_000).Should().Be("2:05");
        MediaDisplay.FormatDuration(null).Should().BeNull();
    }

    [Fact]
    public void Duration_long_formats_hours_and_minutes()
    {
        MediaDisplay.FormatDurationLong(9_300_000).Should().Be("2hr 35min");
        MediaDisplay.FormatDurationLong(125_000).Should().Be("2min");
        MediaDisplay.FormatDurationLong(null).Should().BeNull();
    }

    [Fact]
    public void Episode_confirmation_omits_missing_pieces()
    {
        MediaDisplay.EpisodeConfirmation("The Wire", 1, 1, "The Target")
            .Should().Be("The Wire - S01E01 - The Target");
        MediaDisplay.EpisodeConfirmation("The Wire", null, 2, "The Detail")
            .Should().Be("The Wire - E02 - The Detail");
        MediaDisplay.EpisodeConfirmation("  ", null, null, "  ").Should().BeEmpty();
    }

    [Fact]
    public void Size_formats_bytes_and_gib()
    {
        MediaDisplay.FormatSize(2_147_483_648).Should().Be("2,147,483,648 bytes (2 GiB)");
        MediaDisplay.FormatSize(null).Should().BeNull();
    }
}
