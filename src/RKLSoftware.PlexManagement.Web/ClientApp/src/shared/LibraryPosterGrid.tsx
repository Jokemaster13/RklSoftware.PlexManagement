import { useEffect, useRef } from 'react';
import { PosterCard } from './PosterCard';
import { useInfiniteLibraryList } from './useInfiniteLibraryList';

export type LibraryPosterItem = {
  ratingKey: string;
  title: string;
  type?: string | null;
  year?: number | null;
  duration?: string | null;
  leafCount?: number | null;
  thumbUrl?: string | null;
  confirmationDisplay: string;
};

function InfiniteScrollSentinel({
  onVisible,
  disabled
}: {
  onVisible: () => void;
  disabled: boolean;
}) {
  const ref = useRef<HTMLDivElement>(null);
  const onVisibleRef = useRef(onVisible);
  onVisibleRef.current = onVisible;

  useEffect(() => {
    const node = ref.current;
    if (!node || disabled) {
      return;
    }

    const observer = new IntersectionObserver(
      (entries) => {
        if (entries.some((entry) => entry.isIntersecting)) {
          onVisibleRef.current();
        }
      },
      { root: null, rootMargin: '600px 0px', threshold: 0 }
    );
    observer.observe(node);
    return () => observer.disconnect();
  }, [disabled]);

  return <div ref={ref} className="infinite-scroll-sentinel" aria-hidden="true" />;
}

export function LibraryPosterGrid({
  endpoint,
  sectionKey,
  query,
  noun,
  hrefFor,
  subtitleFor
}: {
  endpoint: string;
  sectionKey: string;
  query: string;
  noun: string;
  hrefFor: (item: LibraryPosterItem) => string;
  subtitleFor: (item: LibraryPosterItem) => string | undefined;
}) {
  const { items, loading, loadingMore, loadError, hasMore, loadMore, removeItem } =
    useInfiniteLibraryList<LibraryPosterItem>(
      endpoint,
      sectionKey,
      query,
      `Unable to load ${noun}.`
    );

  if (loadError && items.length === 0) {
    return <div className="alert alert-danger" role="alert">{loadError}</div>;
  }

  if (loading) {
    return <p className="text-body-secondary">Loading {noun}…</p>;
  }

  if (items.length === 0) {
    return <p className="text-body-secondary">No {noun} in this view.</p>;
  }

  return (
    <>
      {loadError ? <div className="alert alert-danger" role="alert">{loadError}</div> : null}
      <div className="poster-grid">
        {items.map((item) => (
          <PosterCard
            key={item.ratingKey}
            href={hrefFor(item)}
            thumbUrl={item.thumbUrl}
            title={item.confirmationDisplay || item.title}
            subtitle={subtitleFor(item)}
            ratingKey={item.ratingKey}
            type={item.type || (noun === 'shows' ? 'show' : 'movie')}
            onDeleted={removeItem}
          />
        ))}
      </div>
      {hasMore ? <InfiniteScrollSentinel onVisible={loadMore} disabled={loadingMore} /> : null}
      {loadingMore ? (
        <p className="text-body-secondary infinite-scroll-status">Loading more {noun}…</p>
      ) : null}
    </>
  );
}
