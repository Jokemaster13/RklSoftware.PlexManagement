import { useEffect, useState } from 'react';
import { createRoot } from 'react-dom/client';
import { apiGet } from '../../shared/api';
import { statusErrorCopy } from '../../shared/status';
import { ConfirmDeleteModal } from '../../shared/ConfirmDeleteModal';

type MediaStreamDto = {
  streamId?: string | null;
  streamType: number;
  streamTypeName?: string | null;
  codec?: string | null;
  language?: string | null;
  displayTitle?: string | null;
  selected: boolean;
};

type MediaPartDto = {
  partId: string;
  filePath?: string | null;
  sizeBytes?: number | null;
  sizeDisplay?: string | null;
  container?: string | null;
  streams: MediaStreamDto[];
};

type MediaVersionDto = {
  mediaId: string;
  container?: string | null;
  videoCodec?: string | null;
  videoProfile?: string | null;
  videoFrameRate?: string | null;
  audioCodec?: string | null;
  resolution?: string | null;
  width?: number | null;
  height?: number | null;
  audioChannels?: number | null;
  bitrate?: number | null;
  duration?: string | null;
  parts: MediaPartDto[];
};

type MediaDetailDto = {
  ratingKey: string;
  type: string;
  title: string;
  year?: number | null;
  confirmationDisplay: string;
  libraryTitle?: string | null;
  librarySectionId?: number | null;
  guid?: string | null;
  duration?: string | null;
  durationLabel?: string | null;
  summary?: string | null;
  contentRating?: string | null;
  studio?: string | null;
  directors: string[];
  genres: string[];
  cast: string[];
  videoSummary?: string | null;
  audioSummary?: string | null;
  subtitleSummary?: string | null;
  showTitle?: string | null;
  seasonTitle?: string | null;
  seasonIndex?: number | null;
  episodeIndex?: number | null;
  childCount?: number | null;
  episodeCount?: number | null;
  parentRatingKey?: string | null;
  grandparentRatingKey?: string | null;
  canDelete: boolean;
  allowMediaDeletion: boolean;
  versions: MediaVersionDto[];
};

function isLeaf(type: string): boolean {
  return type === 'movie' || type === 'episode';
}

function canRemove(type: string): boolean {
  return type === 'movie' || type === 'episode' || type === 'season';
}

function libraryKind(type: string): string {
  if (type === 'movie') {
    return 'Movies';
  }
  return 'TV Shows';
}

function SummaryBlock({ text }: { text: string }) {
  const [open, setOpen] = useState(false);
  const long = text.length > 280;
  const shown = !long || open ? text : `${text.slice(0, 280).trimEnd()}…`;
  return (
    <div className="plex-summary">
      <p>{shown}</p>
      {long ? (
        <button type="button" className="plex-more" onClick={() => setOpen((value) => !value)}>
          {open ? 'Less' : 'More'}
        </button>
      ) : null}
    </div>
  );
}

function MediaDetailPage({ ratingKey }: { ratingKey: string }) {
  const [item, setItem] = useState<MediaDetailDto | null>(null);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [loading, setLoading] = useState(true);
  const [thumbFailed, setThumbFailed] = useState(false);
  const [deleteOpen, setDeleteOpen] = useState(false);

  useEffect(() => {
    if (!ratingKey) {
      setLoading(false);
      setLoadError('That item was not found.');
      return;
    }

    let cancelled = false;
    setLoading(true);
    apiGet<MediaDetailDto>(`/api/metadata/${encodeURIComponent(ratingKey)}`)
      .then((response) => {
        if (cancelled) {
          return;
        }
        setItem(response);
        setLoadError(null);
        setThumbFailed(false);
      })
      .catch((err: unknown) => {
        if (cancelled) {
          return;
        }
        const message = err instanceof Error ? err.message : 'Unable to load media.';
        if (message === 'unauthenticated') {
          window.location.assign('/Account/Login');
          return;
        }
        setLoadError(statusErrorCopy(message) ?? message);
        setItem(null);
      })
      .finally(() => {
        if (!cancelled) {
          setLoading(false);
        }
      });
    return () => {
      cancelled = true;
    };
  }, [ratingKey]);

  const leaf = item ? isLeaf(item.type) : false;
  const removable = item ? canRemove(item.type) : false;
  const thumbSrc = `/api/metadata/${encodeURIComponent(ratingKey)}/thumb`;
  const directors = item?.directors?.filter(Boolean) ?? [];
  const genres = item?.genres?.filter(Boolean) ?? [];
  const cast = (item?.cast ?? []).filter(Boolean).slice(0, 12);

  return (
    <section className="plex-detail">
      {loadError ? (
        <div className="plex-page">
          <div className="alert alert-danger" role="alert">{loadError}</div>
        </div>
      ) : null}
      {loading ? (
        <div className="plex-page">
          <p className="text-body-secondary">Loading media…</p>
        </div>
      ) : null}
      {!loading && !loadError && item ? (
        <>
          {!thumbFailed ? <div className="plex-hero-art" style={{ backgroundImage: `url(${thumbSrc})` }} /> : null}
          <div className="plex-hero">
            <div className="plex-hero-inner">
              <header className="plex-library-heading">
                <div>
                  <h1>{libraryKind(item.type)}</h1>
                  {item.libraryTitle ? <p>{item.libraryTitle}</p> : null}
                </div>
              </header>
              <div className="plex-hero-body">
                {thumbFailed ? (
                  <div className="plex-poster plex-poster-placeholder" aria-hidden="true">No poster</div>
                ) : (
                  <img
                    className="plex-poster"
                    src={thumbSrc}
                    alt=""
                    onError={() => setThumbFailed(true)}
                  />
                )}
                <div className="plex-hero-meta">
                  <h2 className="plex-title">{item.title || item.confirmationDisplay}</h2>
                  {directors.length > 0 ? (
                    <p className="plex-directed">Directed by {directors.join(', ')}</p>
                  ) : item.type === 'episode' && item.showTitle ? (
                    <p className="plex-directed">{item.showTitle}{item.seasonTitle ? ` · ${item.seasonTitle}` : ''}</p>
                  ) : null}
                  <div className="plex-facts">
                    {item.contentRating ? <span className="plex-rating-pill">{item.contentRating}</span> : null}
                    {item.year != null ? <span>{item.year}</span> : null}
                    {item.durationLabel || item.duration ? <span>{item.durationLabel || item.duration}</span> : null}
                    {genres.length > 0 ? <span>{genres.join(', ')}</span> : null}
                  </div>
                  {removable ? (
                    <div className="plex-actions">
                      <button
                        type="button"
                        className="plex-cta"
                        disabled={!item.canDelete || !item.allowMediaDeletion}
                        onClick={() => setDeleteOpen(true)}
                      >
                        <i className="bi bi-trash-fill" aria-hidden="true"></i>
                        Delete
                      </button>
                    </div>
                  ) : null}
                  {item.summary ? <SummaryBlock text={item.summary} /> : null}
                  {leaf ? (
                    <dl className="plex-tech">
                      <dt>Video</dt>
                      <dd>{item.videoSummary || '—'}</dd>
                      <dt>Audio</dt>
                      <dd>{item.audioSummary || '—'}</dd>
                      <dt>Subtitles</dt>
                      <dd>{item.subtitleSummary || '—'}</dd>
                    </dl>
                  ) : (
                    <p className="text-body-secondary">
                      {item.type === 'show' ? (
                        <>
                          {item.childCount != null ? `${item.childCount} seasons. ` : null}
                          {item.episodeCount != null ? `${item.episodeCount} episodes. ` : null}
                          <a href={`/Shows/${encodeURIComponent(item.ratingKey)}`}>Open seasons</a>
                        </>
                      ) : item.type === 'season' && item.parentRatingKey ? (
                        <>
                          {item.episodeCount != null ? `${item.episodeCount} episodes. ` : null}
                          <a href={`/Shows/${encodeURIComponent(item.parentRatingKey)}/Season/${encodeURIComponent(item.ratingKey)}`}>
                            Open episodes
                          </a>
                        </>
                      ) : (
                        'This item has no media files in this view.'
                      )}
                    </p>
                  )}
                  {cast.length > 0 ? (
                    <div className="plex-cast">
                      <h2>Cast &amp; Crew</h2>
                      <div className="plex-cast-list">
                        {cast.map((name) => (
                          <span key={name}>{name}</span>
                        ))}
                      </div>
                    </div>
                  ) : null}
                </div>
              </div>
            </div>
          </div>
          {leaf ? (
            <div className="plex-files">
              <div className="alert alert-info" role="note">
                Paths are on the Plex server, not this web server.
              </div>
              {item.versions.length === 0 ? (
                <p className="text-body-secondary">No media files on this item.</p>
              ) : item.versions.map((version, versionIndex) => (
                <article className="card mb-3" key={version.mediaId || String(versionIndex)}>
                  <div className="card-header">Version {version.mediaId || versionIndex + 1}</div>
                  <div className="card-body">
                    <dl className="row">
                      <dt className="col-sm-3">Container</dt>
                      <dd className="col-sm-9">{version.container || '—'}</dd>
                      <dt className="col-sm-3">Video</dt>
                      <dd className="col-sm-9">
                        {[version.videoCodec, version.videoProfile].filter(Boolean).join(' / ') || '—'}
                      </dd>
                      <dt className="col-sm-3">Resolution</dt>
                      <dd className="col-sm-9">{version.resolution || '—'}</dd>
                      <dt className="col-sm-3">Frame rate</dt>
                      <dd className="col-sm-9">{version.videoFrameRate || '—'}</dd>
                      <dt className="col-sm-3">Audio</dt>
                      <dd className="col-sm-9">
                        {version.audioCodec || '—'}
                        {version.audioChannels != null ? ` (${version.audioChannels} ch)` : ''}
                      </dd>
                      <dt className="col-sm-3">Bitrate</dt>
                      <dd className="col-sm-9">{version.bitrate ?? '—'}</dd>
                      <dt className="col-sm-3">Duration</dt>
                      <dd className="col-sm-9">{version.duration ?? '—'}</dd>
                    </dl>
                    {version.parts.map((part, partIndex) => (
                      <div key={part.partId || String(partIndex)}>
                        <h3 className="h6">Part {part.partId || partIndex + 1}</h3>
                        <p className="mono mb-1">{part.filePath || '—'}</p>
                        <p className="text-body-secondary">{part.sizeDisplay || '—'} · {part.container || 'container unknown'}</p>
                        {part.streams.length > 0 ? (
                          <div className="table-responsive">
                            <table className="table table-sm table-hover align-middle">
                              <thead>
                                <tr>
                                  <th>Type</th>
                                  <th>Codec</th>
                                  <th>Language</th>
                                  <th>Title</th>
                                  <th>Selected</th>
                                </tr>
                              </thead>
                              <tbody>
                                {part.streams.map((stream, streamIndex) => (
                                  <tr key={stream.streamId || String(streamIndex)}>
                                    <td>{stream.streamTypeName || stream.streamType}</td>
                                    <td>{stream.codec || '—'}</td>
                                    <td>{stream.language || '—'}</td>
                                    <td>{stream.displayTitle || '—'}</td>
                                    <td>{stream.selected ? 'Yes' : 'No'}</td>
                                  </tr>
                                ))}
                              </tbody>
                            </table>
                          </div>
                        ) : null}
                      </div>
                    ))}
                  </div>
                </article>
              ))}
            </div>
          ) : null}
          {removable && !item.allowMediaDeletion ? (
            <p className="plex-files text-body-secondary">
              Plex has Allow media deletion turned off (Settings → Library). This app will not call DELETE.
            </p>
          ) : removable && !item.canDelete ? (
            <p className="plex-files text-body-secondary">
              Deletes are turned off in this app (Features:EnableDelete).
            </p>
          ) : null}
          {deleteOpen ? (
            <ConfirmDeleteModal item={item} onClose={() => setDeleteOpen(false)} />
          ) : null}
        </>
      ) : null}
    </section>
  );
}

const el = document.getElementById('react-media-detail');
if (el) {
  createRoot(el).render(<MediaDetailPage ratingKey={el.dataset.ratingKey ?? ''} />);
}
