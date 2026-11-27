import { useEffect, useMemo, useState } from 'react';
import { createRoot } from 'react-dom/client';
import { apiGet } from '../../shared/api';
import { LibraryPosterGrid } from '../../shared/LibraryPosterGrid';
import { statusErrorCopy, type LibraryDto } from '../../shared/status';

type LibrariesResponse = {
  items: LibraryDto[];
};

function readSectionKey(): string {
  return new URLSearchParams(window.location.search).get('sectionKey') ?? '';
}

function readQuery(): string {
  return new URLSearchParams(window.location.search).get('q')?.trim() ?? '';
}

function writeSectionKey(key: string): void {
  const url = new URL(window.location.href);
  if (key) {
    url.searchParams.set('sectionKey', key);
  } else {
    url.searchParams.delete('sectionKey');
  }
  window.history.replaceState(null, '', `${url.pathname}${url.search}${url.hash}`);
}

function ShowsPage() {
  const [libraries, setLibraries] = useState<LibraryDto[]>([]);
  const [sectionKey, setSectionKey] = useState(readSectionKey);
  const query = readQuery();
  const [loadError, setLoadError] = useState<string | null>(null);
  const [librariesReady, setLibrariesReady] = useState(false);

  const showLibraries = useMemo(
    () => libraries.filter((library) => library.type === 'show'),
    [libraries]
  );

  useEffect(() => {
    let cancelled = false;
    apiGet<LibrariesResponse>('/api/libraries')
      .then((response) => {
        if (cancelled) {
          return;
        }
        const shows = response.items.filter((item) => item.type === 'show');
        setLibraries(response.items);
        const preferred = shows.find((item) => item.key === readSectionKey()) ?? shows[0];
        if (preferred) {
          setSectionKey(preferred.key);
          writeSectionKey(preferred.key);
        }
        setLibrariesReady(true);
      })
      .catch((err: unknown) => {
        if (cancelled) {
          return;
        }
        const message = err instanceof Error ? err.message : 'Unable to load libraries.';
        if (message === 'unauthenticated') {
          window.location.assign('/Account/Login');
          return;
        }
        setLoadError(statusErrorCopy(message) ?? message);
        setLibrariesReady(true);
      });
    return () => {
      cancelled = true;
    };
  }, []);

  function onSectionChange(key: string): void {
    setSectionKey(key);
    writeSectionKey(key);
  }

  const sectionTitle =
    showLibraries.find((library) => library.key === sectionKey)?.title
    || showLibraries[0]?.title
    || '';

  return (
    <section className="plex-library">
      <header className="plex-library-heading">
        <div>
          <h1>TV Shows</h1>
          {sectionTitle ? <p>{sectionTitle}</p> : null}
        </div>
        <div className="plex-library-tools">
          {showLibraries.length > 1 ? (
            <select
              id="show-library"
              className="form-select"
              value={sectionKey}
              onChange={(event) => onSectionChange(event.target.value)}
              aria-label="Library"
            >
              {showLibraries.map((library) => (
                <option key={library.key} value={library.key}>{library.title}</option>
              ))}
            </select>
          ) : null}
        </div>
      </header>
      {query.length >= 2 ? <p className="text-body-secondary">Results for “{query}”</p> : null}
      {loadError ? <div className="alert alert-danger" role="alert">{loadError}</div> : null}
      {!loadError && librariesReady && showLibraries.length === 0 ? (
        <p className="text-body-secondary">No TV libraries on this Plex server.</p>
      ) : null}
      {!librariesReady ? <p className="text-body-secondary">Loading shows…</p> : null}
      {librariesReady && sectionKey ? (
        <LibraryPosterGrid
          key={`${sectionKey}|${query}`}
          endpoint="/api/shows"
          sectionKey={sectionKey}
          query={query}
          noun="shows"
          hrefFor={(item) => `/Shows/${encodeURIComponent(item.ratingKey)}`}
          subtitleFor={(item) =>
            item.leafCount != null
              ? `${item.leafCount} episodes`
              : item.year != null
                ? String(item.year)
                : undefined
          }
        />
      ) : null}
    </section>
  );
}

const el = document.getElementById('react-shows');
if (el) {
  createRoot(el).render(<ShowsPage />);
}
