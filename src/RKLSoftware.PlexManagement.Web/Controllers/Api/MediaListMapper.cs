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
}
