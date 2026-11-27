using RKLSoftware.PlexManagement.Core.Dto;
using RKLSoftware.PlexManagement.Core.Media;
using RKLSoftware.PlexManagement.Core.Plex;

namespace RKLSoftware.PlexManagement.Web.Controllers.Api;

internal static class MediaListMapper
{
    public static MovieListItemDto Map(PlexMetadataSummary item)
    {
        var ratingKey = item.RatingKey ?? "";
        return new MovieListItemDto
        {
            RatingKey = ratingKey,
            Title = item.Title?.Trim() ?? "",
            Year = item.Year,
            Index = item.Index,
            LeafCount = item.LeafCount,
            Type = item.Type,
            Duration = MediaDisplay.FormatDuration(item.DurationMs),
            ThumbUrl = ratingKey.Length == 0 ? null : $"/api/metadata/{Uri.EscapeDataString(ratingKey)}/thumb",
            ConfirmationDisplay = MediaDisplay.MovieConfirmation(item.Title, item.Year),
            ParentRatingKey = item.ParentRatingKey,
            ParentTitle = item.ParentTitle,
            GrandparentRatingKey = item.GrandparentRatingKey,
            GrandparentTitle = item.GrandparentTitle
        };
    }

    public static IList<MovieListItemDto> MapRecentMovies(IEnumerable<PlexMetadataSummary> items, int take)
    {
        var result = new List<MovieListItemDto>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in items.OrderByDescending(i => i.AddedAtUnix ?? 0))
        {
            if (!string.Equals(item.Type, "movie", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var key = item.RatingKey ?? "";
            if (key.Length == 0 || !seen.Add(key))
            {
                continue;
            }

            result.Add(Map(item));
            if (result.Count >= take)
            {
                break;
            }
        }

        return result;
    }

    public static IList<MovieListItemDto> MapRecentShows(IEnumerable<PlexMetadataSummary> items, int take)
    {
        var result = new List<MovieListItemDto>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in items.OrderByDescending(i => i.AddedAtUnix ?? 0))
        {
            var show = AsShow(item);
            if (show is null)
            {
                continue;
            }

            var key = show.RatingKey ?? "";
            if (key.Length == 0 || !seen.Add(key))
            {
                continue;
            }

            result.Add(Map(show));
            if (result.Count >= take)
            {
                break;
            }
        }

        return result;
    }

    private static PlexMetadataSummary? AsShow(PlexMetadataSummary item)
    {
        if (string.Equals(item.Type, "show", StringComparison.OrdinalIgnoreCase))
        {
            return item;
        }

        if (!string.IsNullOrWhiteSpace(item.GrandparentRatingKey))
        {
            return new PlexMetadataSummary
            {
                RatingKey = item.GrandparentRatingKey,
                Title = item.GrandparentTitle,
                Type = "show",
                Year = item.Year
            };
        }

        if (string.Equals(item.Type, "season", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(item.ParentRatingKey))
        {
            return new PlexMetadataSummary
            {
                RatingKey = item.ParentRatingKey,
                Title = item.ParentTitle,
                Type = "show",
                Year = item.Year
            };
        }

        return null;
    }
}
