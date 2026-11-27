using FluentAssertions;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using RKLSoftware.PlexManagement.Core.Audit;
using RKLSoftware.PlexManagement.Core.Dto;
using RKLSoftware.PlexManagement.Core.Media;
using RKLSoftware.PlexManagement.Core.Options;
using RKLSoftware.PlexManagement.Core.Plex;
using RKLSoftware.PlexManagement.Services.Audit;
using RKLSoftware.PlexManagement.Services.Media;
using Xunit;

namespace RKLSoftware.PlexManagement.Tests;

public sealed class MediaDeleteServiceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "plexmgmt-delete-tests", Guid.NewGuid().ToString("N"));
    private readonly FakePlexClient _plex = new();
    private readonly JsonlFileAuditStore _audit;

    public MediaDeleteServiceTests()
    {
        _audit = new JsonlFileAuditStore(
            Options.Create(new DataOptions { Root = _root }),
            new StubHostEnvironment());
    }

    [Fact]
    public async Task Disabled_flag_does_not_call_plex_and_writes_audit()
    {
        var service = CreateService(enableDelete: false);
        var act = async () => await service.DeleteAsync(
            ValidMovieRequest(), "1416", "admin", "Test Admin", "127.0.0.1", CancellationToken.None);

        var ex = await act.Should().ThrowAsync<MediaDeleteException>();
        ex.Which.Error.Should().Be("delete_disabled");
        _plex.DeleteMetadataCount.Should().Be(0);
        _plex.LastMetadataKey.Should().BeNull();
        var row = await LastAuditAsync();
        row.Success.Should().BeFalse();
        row.ErrorMessage.Should().Be("delete_disabled");
        row.Username.Should().Be("admin");
        row.RatingKey.Should().Be("1416");
        row.Action.Should().Be("MediaAndMetadata");
    }

    [Fact]
    public async Task Omitted_mode_deletes_media_and_metadata()
    {
        var service = CreateService();
        var result = await service.DeleteAsync(
            new DeleteMediaRequest(),
            "1416", "admin", "Admin", null, CancellationToken.None);

        result.Mode.Should().Be(DeleteMode.MediaAndMetadata);
        _plex.DeleteMetadataCount.Should().Be(1);
        _plex.LastDeleteMetadataKey.Should().Be("1416");
        _plex.DeleteMediaCount.Should().Be(0);
        (await LastAuditAsync()).Action.Should().Be("MediaAndMetadata");
    }

    [Fact]
    public async Task Null_body_is_invalid_body()
    {
        var service = CreateService();
        var act = async () => await service.DeleteAsync(null, "1416", "admin", "Admin", null, CancellationToken.None);
        var ex = await act.Should().ThrowAsync<MediaDeleteException>();
        ex.Which.Error.Should().Be("invalid_body");
        _plex.DeleteMetadataCount.Should().Be(0);
        (await LastAuditAsync()).ErrorMessage.Should().Be("invalid_body");
    }

    [Fact]
    public async Task Confirmation_title_is_not_required()
    {
        var service = CreateService();
        var result = await service.DeleteAsync(
            new DeleteMediaRequest { Mode = DeleteMode.MediaAndMetadata, ConfirmationTitle = "not-dune" },
            "1416", "admin", "Admin", null, CancellationToken.None);

        result.Ok.Should().BeTrue();
        _plex.DeleteMetadataCount.Should().Be(1);
        (await LastAuditAsync()).Success.Should().BeTrue();
    }

    [Fact]
    public async Task Show_is_deletable()
    {
        var service = CreateService();
        var result = await service.DeleteAsync(
            new DeleteMediaRequest(),
            "5", "admin", "Admin", null, CancellationToken.None);

        result.Ok.Should().BeTrue();
        result.RatingKey.Should().Be("5");
        _plex.DeleteMetadataCount.Should().Be(1);
        _plex.LastDeleteMetadataKey.Should().Be("5");
        var row = await LastAuditAsync();
        row.Success.Should().BeTrue();
        row.MediaType.Should().Be("show");
        row.Action.Should().Be("MediaAndMetadata");
    }

    [Fact]
    public async Task Season_is_deletable()
    {
        var service = CreateService();
        var result = await service.DeleteAsync(
            new DeleteMediaRequest(),
            "12", "admin", "Admin", null, CancellationToken.None);

        result.Ok.Should().BeTrue();
        result.RatingKey.Should().Be("12");
        _plex.DeleteMetadataCount.Should().Be(1);
        _plex.LastDeleteMetadataKey.Should().Be("12");
        var row = await LastAuditAsync();
        row.Success.Should().BeTrue();
        row.MediaType.Should().Be("season");
        row.Action.Should().Be("MediaAndMetadata");
    }

    [Fact]
    public async Task Deletes_item_and_writes_success_audit()
    {
        var service = CreateService();
        var result = await service.DeleteAsync(
            ValidMovieRequest(), "1416", "admin", "Test Admin", "10.0.0.8", CancellationToken.None);

        result.Ok.Should().BeTrue();
        result.Mode.Should().Be(DeleteMode.MediaAndMetadata);
        result.RatingKey.Should().Be("1416");
        _plex.DeleteMetadataCount.Should().Be(1);
        _plex.LastDeleteMetadataKey.Should().Be("1416");
        var row = await LastAuditAsync();
        row.Success.Should().BeTrue();
        row.Action.Should().Be("MediaAndMetadata");
        row.Title.Should().Be("Dune (2021)");
        row.MediaType.Should().Be("movie");
        row.FilePaths.Should().Contain(@"M:\Movies\Dune (2021)\Dune.mkv");
        row.Reason.Should().Be("Duplicate rip");
        row.ErrorMessage.Should().BeNull();
    }

    [Fact]
    public async Task Version_mode_still_deletes_media_and_metadata()
    {
        var service = CreateService();
        var result = await service.DeleteAsync(
            new DeleteMediaRequest
            {
                Mode = DeleteMode.MediaVersion,
                MediaId = "9"
            },
            "1416", "admin", "Admin", null, CancellationToken.None);

        result.Mode.Should().Be(DeleteMode.MediaAndMetadata);
        _plex.DeleteMetadataCount.Should().Be(1);
        _plex.LastDeleteMetadataKey.Should().Be("1416");
        _plex.DeleteMediaCount.Should().Be(0);
        (await LastAuditAsync()).Action.Should().Be("MediaAndMetadata");
    }

    [Fact]
    public async Task Empty_trash_disabled_does_not_call_plex_and_writes_audit()
    {
        var service = CreateService(enableDelete: false);
        var act = async () => await service.EmptyTrashAsync(
            ValidEmptyTrashRequest(), "1", "admin", "Test Admin", "127.0.0.1", CancellationToken.None);

        var ex = await act.Should().ThrowAsync<MediaDeleteException>();
        ex.Which.Error.Should().Be("delete_disabled");
        _plex.EmptyTrashCount.Should().Be(0);
        _plex.RefreshSectionCount.Should().Be(0);
        var row = await LastAuditAsync();
        row.Success.Should().BeFalse();
        row.Action.Should().Be("EmptyTrash");
        row.ErrorMessage.Should().Be("delete_disabled");
        row.RatingKey.Should().Be("1");
    }

    [Fact]
    public async Task Empty_trash_null_body_is_invalid_body()
    {
        var service = CreateService();
        var act = async () => await service.EmptyTrashAsync(
            null, "1", "admin", "Admin", null, CancellationToken.None);

        var ex = await act.Should().ThrowAsync<MediaDeleteException>();
        ex.Which.Error.Should().Be("invalid_body");
        _plex.EmptyTrashCount.Should().Be(0);
        (await LastAuditAsync()).ErrorMessage.Should().Be("invalid_body");
    }

    [Fact]
    public async Task Empty_trash_confirmation_mismatch_is_audited()
    {
        var service = CreateService();
        var act = async () => await service.EmptyTrashAsync(
            new EmptyTrashRequest { ConfirmationTitle = "not-movies" },
            "1", "admin", "Admin", null, CancellationToken.None);

        var ex = await act.Should().ThrowAsync<MediaDeleteException>();
        ex.Which.Error.Should().Be("confirmation_mismatch");
        _plex.EmptyTrashCount.Should().Be(0);
        var row = await LastAuditAsync();
        row.ErrorMessage.Should().Be("confirmation_mismatch");
        row.Title.Should().Be("Movies");
        row.LibrarySectionId.Should().Be("1");
        row.Success.Should().BeFalse();
    }

    [Fact]
    public async Task Empty_trash_unknown_or_music_section_is_not_found()
    {
        var service = CreateService();
        var missing = async () => await service.EmptyTrashAsync(
            ValidEmptyTrashRequest(), "99", "admin", "Admin", null, CancellationToken.None);
        (await missing.Should().ThrowAsync<MediaDeleteException>()).Which.Error.Should().Be("section_not_found");

        var music = async () => await service.EmptyTrashAsync(
            new EmptyTrashRequest { ConfirmationTitle = "Music" },
            "3", "admin", "Admin", null, CancellationToken.None);
        (await music.Should().ThrowAsync<MediaDeleteException>()).Which.Error.Should().Be("section_not_found");
        _plex.EmptyTrashCount.Should().Be(0);
    }

    [Fact]
    public async Task Empty_trash_succeeds_without_refresh()
    {
        var service = CreateService();
        var result = await service.EmptyTrashAsync(
            ValidEmptyTrashRequest(), "1", "admin", "Test Admin", "10.0.0.8", CancellationToken.None);

        result.Ok.Should().BeTrue();
        result.SectionKey.Should().Be("1");
        result.Refreshed.Should().BeFalse();
        _plex.EmptyTrashCount.Should().Be(1);
        _plex.LastEmptyTrashKey.Should().Be("1");
        _plex.RefreshSectionCount.Should().Be(0);
        var row = await LastAuditAsync();
        row.Success.Should().BeTrue();
        row.Action.Should().Be("EmptyTrash");
        row.Title.Should().Be("Movies");
        row.MediaType.Should().Be("movie");
        row.LibrarySectionId.Should().Be("1");
        row.RatingKey.Should().Be("1");
        row.Reason.Should().Be("Files already gone");
        row.ErrorMessage.Should().BeNull();
    }

    [Fact]
    public async Task Empty_trash_refresh_failure_still_empties()
    {
        _plex.RefreshError = new PlexClientException(PlexClientErrorKind.Unreachable, "scan down");
        var service = CreateService();
        var result = await service.EmptyTrashAsync(
            new EmptyTrashRequest { ConfirmationTitle = "movies", RefreshFirst = true },
            "1", "admin", "Admin", null, CancellationToken.None);

        result.Refreshed.Should().BeFalse();
        _plex.RefreshSectionCount.Should().Be(1);
        _plex.EmptyTrashCount.Should().Be(1);
        (await LastAuditAsync()).Success.Should().BeTrue();
    }

    [Fact]
    public async Task Empty_trash_refresh_success_sets_refreshed()
    {
        var service = CreateService();
        var result = await service.EmptyTrashAsync(
            new EmptyTrashRequest { ConfirmationTitle = "Movies", RefreshFirst = true },
            "1", "admin", "Admin", null, CancellationToken.None);

        result.Refreshed.Should().BeTrue();
        _plex.LastRefreshKey.Should().Be("1");
        _plex.EmptyTrashCount.Should().Be(1);
    }

    [Fact]
    public async Task Empty_trash_plex_failure_is_audited()
    {
        _plex.EmptyTrashError = new PlexClientException(PlexClientErrorKind.DeleteFailed, "nope", 500);
        var service = CreateService();
        var act = async () => await service.EmptyTrashAsync(
            ValidEmptyTrashRequest(), "1", "admin", "Admin", null, CancellationToken.None);

        var ex = await act.Should().ThrowAsync<PlexClientException>();
        ex.Which.Kind.Should().Be(PlexClientErrorKind.DeleteFailed);
        _plex.EmptyTrashCount.Should().Be(1);
        var row = await LastAuditAsync();
        row.Success.Should().BeFalse();
        row.ErrorMessage.Should().Be("plex_delete_failed");
        row.PlexStatusCode.Should().Be(500);
        row.Action.Should().Be("EmptyTrash");
    }

    [Fact]
    public async Task Plex_delete_failure_is_audited()
    {
        _plex.DeleteError = new PlexClientException(PlexClientErrorKind.DeleteFailed, "nope", 403);
        var service = CreateService();
        var act = async () => await service.DeleteAsync(
            ValidMovieRequest(), "1416", "admin", "Admin", null, CancellationToken.None);

        var ex = await act.Should().ThrowAsync<PlexClientException>();
        ex.Which.Kind.Should().Be(PlexClientErrorKind.DeleteFailed);
        _plex.DeleteMetadataCount.Should().Be(1);
        var row = await LastAuditAsync();
        row.Success.Should().BeFalse();
        row.ErrorMessage.Should().Be("plex_delete_failed");
        row.PlexStatusCode.Should().Be(403);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private MediaDeleteService CreateService(bool enableDelete = true)
        => new(
            _plex,
            _audit,
            Options.Create(new FeatureOptions { EnableDelete = enableDelete }));

    private async Task<DeleteAuditEntry> LastAuditAsync()
    {
        var (total, items) = await _audit.ListAsync(0, 10);
        total.Should().BeGreaterThan(0);
        return items[0];
    }

    private static DeleteMediaRequest ValidMovieRequest()
        => new()
        {
            Mode = DeleteMode.MediaAndMetadata,
            ConfirmationTitle = "Dune (2021)",
            Reason = "Duplicate rip"
        };

    private static EmptyTrashRequest ValidEmptyTrashRequest()
        => new()
        {
            ConfirmationTitle = "Movies",
            Reason = "Files already gone"
        };

    private sealed class StubHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "tests";
        public string ContentRootPath { get; set; } = Path.GetTempPath();
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
