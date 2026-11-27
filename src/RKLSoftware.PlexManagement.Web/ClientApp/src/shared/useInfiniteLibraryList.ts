import { useCallback, useEffect, useRef, useState } from 'react';
import { apiGet } from './api';
import { statusErrorCopy } from './status';

export type PagedLibraryResponse<T> = {
  total: number;
  start: number;
  size: number;
  sectionKey: string;
  sectionTitle: string;
  items: T[];
};

export const libraryPageSize = 50;

function mergeByRatingKey<T extends { ratingKey: string }>(existing: T[], incoming: T[]): T[] {
  if (existing.length === 0) {
    return incoming;
  }

  const seen = new Set(existing.map((item) => item.ratingKey));
  const merged = existing.slice();
  for (const item of incoming) {
    if (!seen.has(item.ratingKey)) {
      seen.add(item.ratingKey);
      merged.push(item);
    }
  }
  return merged;
}

export function useInfiniteLibraryList<T extends { ratingKey: string }>(
  endpoint: string,
  sectionKey: string,
  query: string,
  loadErrorFallback: string
) {
  const [items, setItems] = useState<T[]>([]);
  const [total, setTotal] = useState(0);
  const [loading, setLoading] = useState(true);
  const [loadingMore, setLoadingMore] = useState(false);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [hasMore, setHasMore] = useState(false);

  const itemsRef = useRef<T[]>([]);
  const nextStartRef = useRef(0);
  const hasMoreRef = useRef(false);
  const inFlightRef = useRef(false);
  const requestIdRef = useRef(0);

  const buildUrl = useCallback(
    (start: number) => {
      const params = new URLSearchParams({
        sectionKey,
        start: String(start),
        size: String(libraryPageSize)
      });
      if (query.length >= 2) {
        params.set('q', query);
      }
      return `${endpoint}?${params.toString()}`;
    },
    [endpoint, sectionKey, query]
  );

  useEffect(() => {
    let cancelled = false;
    const requestId = ++requestIdRef.current;
    inFlightRef.current = true;
    itemsRef.current = [];
    nextStartRef.current = 0;
    hasMoreRef.current = false;
    setItems([]);
    setTotal(0);
    setHasMore(false);
    setLoadError(null);
    setLoading(true);
    setLoadingMore(false);

    apiGet<PagedLibraryResponse<T>>(buildUrl(0))
      .then((response) => {
        if (cancelled || requestId !== requestIdRef.current) {
          return;
        }
        const nextStart = response.start + response.items.length;
        const more = response.items.length > 0 && nextStart < response.total;
        itemsRef.current = response.items;
        nextStartRef.current = nextStart;
        hasMoreRef.current = more;
        setItems(response.items);
        setTotal(response.total);
        setHasMore(more);
        setLoadError(null);
      })
      .catch((err: unknown) => {
        if (cancelled || requestId !== requestIdRef.current) {
          return;
        }
        const message = err instanceof Error ? err.message : loadErrorFallback;
        if (message === 'unauthenticated') {
          window.location.assign('/Account/Login');
          return;
        }
        setLoadError(statusErrorCopy(message) ?? message);
        itemsRef.current = [];
        nextStartRef.current = 0;
        hasMoreRef.current = false;
        setItems([]);
        setTotal(0);
        setHasMore(false);
      })
      .finally(() => {
        if (!cancelled && requestId === requestIdRef.current) {
          inFlightRef.current = false;
          setLoading(false);
          setLoadingMore(false);
        }
      });

    return () => {
      cancelled = true;
    };
  }, [buildUrl, loadErrorFallback]);

  const loadMore = useCallback(() => {
    if (inFlightRef.current || !hasMoreRef.current) {
      return;
    }

    const start = nextStartRef.current;
    const requestId = ++requestIdRef.current;
    inFlightRef.current = true;
    setLoadingMore(true);

    apiGet<PagedLibraryResponse<T>>(buildUrl(start))
      .then((response) => {
        if (requestId !== requestIdRef.current) {
          return;
        }
        const merged = mergeByRatingKey(itemsRef.current, response.items);
        const nextStart = response.start + response.items.length;
        const more = response.items.length > 0 && nextStart < response.total;
        itemsRef.current = merged;
        nextStartRef.current = nextStart;
        hasMoreRef.current = more;
        setItems(merged);
        setTotal(response.total);
        setHasMore(more);
        setLoadError(null);
      })
      .catch((err: unknown) => {
        if (requestId !== requestIdRef.current) {
          return;
        }
        const message = err instanceof Error ? err.message : loadErrorFallback;
        if (message === 'unauthenticated') {
          window.location.assign('/Account/Login');
          return;
        }
        hasMoreRef.current = false;
        setHasMore(false);
        setLoadError(statusErrorCopy(message) ?? message);
      })
      .finally(() => {
        if (requestId === requestIdRef.current) {
          inFlightRef.current = false;
          setLoadingMore(false);
        }
      });
  }, [buildUrl, loadErrorFallback]);

  const removeItem = useCallback((ratingKey: string) => {
    const next = itemsRef.current.filter((item) => item.ratingKey !== ratingKey);
    if (next.length === itemsRef.current.length) {
      return;
    }
    itemsRef.current = next;
    setItems(next);
    setTotal((value) => Math.max(0, value - 1));
  }, []);

  return { items, total, loading, loadingMore, loadError, hasMore, loadMore, removeItem };
}
