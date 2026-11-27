import { useEffect, useState } from 'react';
import { createRoot } from 'react-dom/client';
import { apiGet } from '../../shared/api';
import { ConfirmDeleteModal } from '../../shared/ConfirmDeleteModal';
import { FileInfoModal } from '../../shared/FileInfoModal';
import type { MediaDetailDto } from '../../shared/media';
import { statusErrorCopy } from '../../shared/status';

function isLeaf(type: string): boolean {
  return type === 'movie' || type === 'episode';
}

function canRemove(type: string): boolean {
  return type === 'movie' || type === 'episode' || type === 'season' || type === 'show';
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
  const [fileInfoOpen, setFileInfoOpen] = useState(false);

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
                  <div className="plex-actions">
                    {removable ? (
                      <button
                        type="button"
                        className="plex-cta"
                        disabled={!item.canDelete || !item.allowMediaDeletion}
                        onClick={() => setDeleteOpen(true)}
                      >
                        <i className="bi bi-trash-fill" aria-hidden="true"></i>
                        Delete
                      </button>
                    ) : null}
                    <button
                      type="button"
                      className="plex-cta-secondary"
                      onClick={() => setFileInfoOpen(true)}
                    >
                      <i className="bi bi-info-circle" aria-hidden="true"></i>
                      View File Info
                    </button>
                  </div>
                  {removable && !item.allowMediaDeletion ? (
                    <p className="text-body-secondary">
                      Plex has Allow media deletion turned off (Settings → Library). This app will not call DELETE.
                    </p>
                  ) : removable && !item.canDelete ? (
                    <p className="text-body-secondary">
                      Deletes are turned off in this app (Features:EnableDelete).
                    </p>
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
          {deleteOpen ? (
            <ConfirmDeleteModal item={item} onClose={() => setDeleteOpen(false)} />
          ) : null}
          {fileInfoOpen ? (
            <FileInfoModal item={item} onClose={() => setFileInfoOpen(false)} />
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
