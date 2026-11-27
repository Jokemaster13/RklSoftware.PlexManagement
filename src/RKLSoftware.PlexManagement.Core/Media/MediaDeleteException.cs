namespace RKLSoftware.PlexManagement.Core.Media;

public sealed class MediaDeleteException : Exception
{
    public MediaDeleteException(string error, int statusCode)
        : base(error)
    {
        Error = error;
        StatusCode = statusCode;
    }

    public string Error { get; }

    public int StatusCode { get; }

    public static MediaDeleteException InvalidBody()
        => new("invalid_body", Status400);

    public static MediaDeleteException InvalidMode()
        => new("invalid_mode", Status400);

    public static MediaDeleteException ConfirmationMismatch()
        => new("confirmation_mismatch", Status400);

    public static MediaDeleteException MediaIdRequired()
        => new("media_id_required", Status400);

    public static MediaDeleteException TypeNotDeletable()
        => new("type_not_deletable", Status400);

    public static MediaDeleteException DeleteDisabled()
        => new("delete_disabled", Status403);

    public static MediaDeleteException SectionNotFound()
        => new("section_not_found", Status404);

    private const int Status400 = 400;
    private const int Status403 = 403;
    private const int Status404 = 404;
}
