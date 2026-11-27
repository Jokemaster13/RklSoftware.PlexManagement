import { useEffect, useState } from 'react';
import { createRoot } from 'react-dom/client';
import { apiGet } from '../../shared/api';
import { Pager } from '../../shared/Pager';
import { PosterCard } from '../../shared/PosterCard';
import { statusErrorCopy } from '../../shared/status';

type SeasonItemDto = {
  ratingKey: string;
  title: string;
  index?: number | null;
  leafCount?: number | null;
  parentTitle?: string | null;
  thumbUrl?: string | null;
  confirmationDisplay: string;
};

type ChildrenResponse = {
  total: number;
  start: number;
  size: number;
  items: SeasonItemDto[];
};

type ShowHeroDto = {
  ratingKey: string;
  type: string;
  title: string;
  year?: number | null;
  confirmationDisplay: string;
  libraryTitle?: string | null;
  summary?: string | null;
  contentRating?: string | null;
  durationLabel?: string | null;
  directors: string[];
  genres: string[];
  childCount?: number | null;
  episodeCount?: number | null;
};

const pageSize = 50;

function ShowDetailPage({ ratingKey }: { ratingKey: string }) {
  const [start, setStart] = useState(0);
  const [page, setPage] = useState<ChildrenResponse | null>(null);
  const [show, setShow] = useState<ShowHeroDto | null>(null);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [loading, setLoading] = useState(true);
  const [thumbFailed, setThumbFailed] = useState(false);

  useEffect(() => {
    if (!ratingKey) {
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
      apiGet<ShowHeroDto>(`/api/metadata/${encodeURIComponent(ratingKey)}`),
      apiGet<ChildrenResponse>(`/api/metadata/${encodeURIComponent(ratingKey)}/children?${params.toString()}`)
    ])
      .then(([hero, children]) => {
        if (cancelled) {
          return;
        }
        setShow(hero);
        setPage(children);
        setLoadError(null);
        setThumbFailed(false);
      })
      .catch((err: unknown) => {
        if (cancelled) {
          return;
        }
        const message = err instanceof Error ? err.message : 'Unable to load seasons.';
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
  }, [ratingKey, start]);

  const items = page?.items ?? [];
  const total = page?.total ?? 0;
  const title = show?.title || items[0]?.parentTitle || 'Show';
  const thumbSrc = `/api/metadata/${encodeURIComponent(ratingKey)}/thumb`;
  const genres = show?.genres?.filter(Boolean) ?? [];

  return (
    <section className="plex-detail">
      {loadError ? (
        <div className="plex-page">
          <div className="alert alert-danger" role="alert">{loadError}</div>
        </div>
      ) : null}
      {loading ? (
        <div className="plex-page">
          <p className="text-body-secondary">Loading seasons…</p>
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
                  {show?.libraryTitle ? <p>{show.libraryTitle}</p> : null}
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
                  <h2 className="plex-title">{title}</h2>
                  <div className="plex-facts">
                    {show?.contentRating ? <span className="plex-rating-pill">{show.contentRating}</span> : null}
                    {show?.year != null ? <span>{show.year}</span> : null}
                    {show?.childCount != null ? <span>{show.childCount} seasons</span> : null}
                    {show?.episodeCount != null ? <span>{show.episodeCount} episodes</span> : null}
                    {genres.length > 0 ? <span>{genres.join(', ')}</span> : null}
                  </div>
                  {show?.summary ? <div className="plex-summary"><p>{show.summary}</p></div> : null}
                </div>
              </div>
            </div>
          </div>
          <div className="plex-library">
            {items.length === 0 ? (
              <p className="text-body-secondary">No seasons in this view.</p>
            ) : (
              <div className="poster-grid">
                {items.map((item) => (
                  <PosterCard
                    key={item.ratingKey}
                    href={`/Shows/${encodeURIComponent(ratingKey)}/Season/${encodeURIComponent(item.ratingKey)}`}
                    thumbUrl={item.thumbUrl}
                    title={item.confirmationDisplay || item.title || (item.index != null ? `Season ${item.index}` : item.ratingKey)}
                    subtitle={item.leafCount != null ? `${item.leafCount} episodes` : undefined}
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
        </>
      ) : null}
    </section>
  );
}

const el = document.getElementById('react-show-detail');
if (el) {
  createRoot(el).render(<ShowDetailPage ratingKey={el.dataset.ratingKey ?? ''} />);
}
