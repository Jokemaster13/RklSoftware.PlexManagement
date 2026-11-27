import { useEffect, useState } from 'react';
import { createRoot } from 'react-dom/client';
import { apiGet } from '../../shared/api';
import { ConfirmDeleteModal } from '../../shared/ConfirmDeleteModal';
import { FileInfoModal } from '../../shared/FileInfoModal';
import type { MediaDetailDto } from '../../shared/media';
import { Pager } from '../../shared/Pager';
import { PosterCard } from '../../shared/PosterCard';
import { statusErrorCopy } from '../../shared/status';

type EpisodeItemDto = {
  ratingKey: string;
  title: string;
  index?: number | null;
  duration?: string | null;
  parentTitle?: string | null;
  grandparentTitle?: string | null;
  thumbUrl?: string | null;
  confirmationDisplay: string;
};

type ChildrenResponse = {
  total: number;
  start: number;
  size: number;
  items: EpisodeItemDto[];
};

const pageSize = 50;

function SeasonDetailPage({ showKey, seasonKey }: { showKey: string; seasonKey: string }) {
  const [start, setStart] = useState(0);
  const [page, setPage] = useState<ChildrenResponse | null>(null);
  const [season, setSeason] = useState<MediaDetailDto | null>(null);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [loading, setLoading] = useState(true);
  const [thumbFailed, setThumbFailed] = useState(false);
  const [deleteOpen, setDeleteOpen] = useState(false);
  const [fileInfoOpen, setFileInfoOpen] = useState(false);
  const [hiddenKeys, setHiddenKeys] = useState<string[]>([]);

  useEffect(() => {
    if (!seasonKey) {
      setLoading(false);
      setLoadError('That item was not found.');
      return;
    }

    let cancelled = false;
    setLoading(true);
    const params = new URLSearchParams({
      start: String(start),
      size: String(pageSize)
    });
    Promise.all([
      apiGet<MediaDetailDto>(`/api/metadata/${encodeURIComponent(seasonKey)}`),
      apiGet<ChildrenResponse>(`/api/metadata/${encodeURIComponent(seasonKey)}/children?${params.toString()}`)
    ])
      .then(([hero, children]) => {
        if (cancelled) {
          return;
        }
        setSeason(hero);
        setPage(children);
        setLoadError(null);
        setThumbFailed(false);
      })
      .catch((err: unknown) => {
        if (cancelled) {
          return;
        }
        const message = err instanceof Error ? err.message : 'Unable to load episodes.';
        if (message === 'unauthenticated') {
          window.location.assign('/Account/Login');
          return;
        }
        setLoadError(statusErrorCopy(message) ?? message);
        setPage(null);
      })
      .finally(() => {
        if (!cancelled) {
          setLoading(false);
        }
      });
    return () => {
      cancelled = true;
    };
  }, [seasonKey, start]);

  const items = (page?.items ?? []).filter((item) => !hiddenKeys.includes(item.ratingKey));
  const total = Math.max(0, (page?.total ?? 0) - hiddenKeys.length);
  const showTitle = season?.showTitle || items[0]?.grandparentTitle || 'Show';
  const seasonTitle = season?.title || items[0]?.parentTitle || 'Season';
  const showHref = showKey ? `/Shows/${encodeURIComponent(showKey)}` : '/Shows';
  const thumbSrc = `/api/metadata/${encodeURIComponent(seasonKey)}/thumb`;

  return (
    <section className="plex-detail">
      {loadError ? (
        <div className="plex-page">
          <div className="alert alert-danger" role="alert">{loadError}</div>
        </div>
      ) : null}
      {loading ? (
        <div className="plex-page">
          <p className="text-body-secondary">Loading episodes…</p>
        </div>
      ) : null}
      {!loading && !loadError && page ? (
        <>
          {!thumbFailed ? <div className="plex-hero-art" style={{ backgroundImage: `url(${thumbSrc})` }} /> : null}
          <div className="plex-hero">
            <div className="plex-hero-inner">
              <header className="plex-library-heading">
                <div>
                  <h1>TV Shows</h1>
                  {season?.libraryTitle ? <p>{season.libraryTitle}</p> : null}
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
                  <h2 className="plex-title">{seasonTitle}</h2>
                  <p className="plex-directed">
                    <a href={showHref}>{showTitle}</a>
                  </p>
                  <div className="plex-facts">
                    {season?.contentRating ? <span className="plex-rating-pill">{season.contentRating}</span> : null}
                    {season?.episodeCount != null ? <span>{season.episodeCount} episodes</span> : null}
                  </div>
                  {season?.summary ? <div className="plex-summary"><p>{season.summary}</p></div> : null}
                  {season ? (
                    <div className="plex-actions">
                      <button
                        type="button"
                        className="plex-cta"
                        disabled={!season.canDelete || !season.allowMediaDeletion}
                        onClick={() => setDeleteOpen(true)}
                      >
                        <i className="bi bi-trash-fill" aria-hidden="true"></i>
                        Delete
                      </button>
                      <button
                        type="button"
                        className="plex-cta-secondary"
                        onClick={() => setFileInfoOpen(true)}
                      >
                        <i className="bi bi-info-circle" aria-hidden="true"></i>
                        View File Info
                      </button>
                    </div>
                  ) : null}
                  {season && !season.allowMediaDeletion ? (
                    <p className="text-body-secondary">
                      Plex has Allow media deletion turned off (Settings → Library). This app will not call DELETE.
                    </p>
                  ) : season && !season.canDelete ? (
                    <p className="text-body-secondary">
                      Deletes are turned off in this app (Features:EnableDelete).
                    </p>
                  ) : null}
                </div>
              </div>
            </div>
          </div>
          <div className="plex-library">
            {items.length === 0 ? (
              <p className="text-body-secondary">No episodes in this view.</p>
            ) : (
              <div className="poster-grid">
                {items.map((item) => (
                  <PosterCard
                    key={item.ratingKey}
                    href={`/Media/${encodeURIComponent(item.ratingKey)}`}
                    thumbUrl={item.thumbUrl}
                    title={item.confirmationDisplay || item.title}
                    subtitle={item.index != null ? `Episode ${item.index}` : item.duration ?? undefined}
                    ratingKey={item.ratingKey}
                    type="episode"
                    onDeleted={(key) => setHiddenKeys((keys) => keys.includes(key) ? keys : [...keys, key])}
                  />
                ))}
              </div>
            )}
            <Pager
              start={start}
              count={items.length}
              total={total}
              pageSize={pageSize}
              onChange={setStart}
            />
          </div>
          {deleteOpen && season ? (
            <ConfirmDeleteModal
              item={{
                ratingKey: season.ratingKey,
                type: season.type || 'season',
                confirmationDisplay: season.confirmationDisplay || season.title || seasonTitle,
                versions: season.versions ?? [],
                parentRatingKey: season.parentRatingKey || showKey
              }}
              onClose={() => setDeleteOpen(false)}
            />
          ) : null}
          {fileInfoOpen && season ? (
            <FileInfoModal item={season} onClose={() => setFileInfoOpen(false)} />
          ) : null}
        </>
      ) : null}
    </section>
  );
}

const el = document.getElementById('react-season-detail');
if (el) {
  createRoot(el).render(
    <SeasonDetailPage showKey={el.dataset.showKey ?? ''} seasonKey={el.dataset.seasonKey ?? ''} />
  );
}
