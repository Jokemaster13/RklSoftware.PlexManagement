import { useEffect, useState } from 'react';
import { createRoot } from 'react-dom/client';
import { PosterCard } from '../../shared/PosterCard';
import { getStatus, statusErrorCopy, type LibraryDto, type PlexStatusDto, type RecentItemDto } from '../../shared/status';
import { ConfirmEmptyTrashModal } from './ConfirmEmptyTrashModal';

function libraryHref(library: LibraryDto): string {
  return library.type === 'show' ? '/Shows' : '/Movies';
}

function typeLabel(type: string): string {
  if (type === 'movie') {
    return 'Movie';
  }
  if (type === 'show') {
    return 'Show';
  }
  return type;
}

function RecentRow({
  title,
  items,
  empty,
  hrefFor,
  subtitleFor,
  hiddenKeys,
  onDeleted
}: {
  title: string;
  items: RecentItemDto[];
  empty: string;
  hrefFor: (item: RecentItemDto) => string;
  subtitleFor: (item: RecentItemDto) => string | undefined;
  hiddenKeys: string[];
  onDeleted: (ratingKey: string) => void;
}) {
  const visible = items.filter((item) => !hiddenKeys.includes(item.ratingKey));
  return (
    <section className="recent-row">
      <h2>{title}</h2>
      {visible.length === 0 ? (
        <p className="text-body-secondary mb-0">{empty}</p>
      ) : (
        <div className="poster-grid">
          {visible.map((item) => (
            <PosterCard
              key={item.ratingKey}
              href={hrefFor(item)}
              thumbUrl={item.thumbUrl}
              title={item.confirmationDisplay || item.title}
              subtitle={subtitleFor(item)}
              ratingKey={item.ratingKey}
              type={item.type}
              onDeleted={onDeleted}
            />
          ))}
        </div>
      )}
    </section>
  );
}

function Dashboard() {
  const [status, setStatus] = useState<PlexStatusDto | null>(null);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [emptyTrashLibrary, setEmptyTrashLibrary] = useState<LibraryDto | null>(null);
  const [emptyTrashNotice, setEmptyTrashNotice] = useState<string | null>(null);
  const [hiddenKeys, setHiddenKeys] = useState<string[]>([]);

  useEffect(() => {
    let cancelled = false;
    getStatus()
      .then((data) => {
        if (cancelled) {
          return;
        }
        setStatus(data);
      })
      .catch((err: unknown) => {
        if (cancelled) {
          return;
        }
        const message = err instanceof Error ? err.message : 'Unable to load status.';
        if (message === 'unauthenticated') {
          window.location.assign('/Account/Login');
          return;
        }
        setLoadError(statusErrorCopy(message) ?? message);
      });
    return () => {
      cancelled = true;
    };
  }, []);

  if (loadError) {
    return (
      <section className="plex-page">
        <h1 className="h3 mb-3">Dashboard</h1>
        <div className="alert alert-danger" role="alert">{loadError}</div>
      </section>
    );
  }

  if (!status) {
    return (
      <section className="plex-page">
        <h1 className="h3 mb-3">Dashboard</h1>
        <p className="text-body-secondary mb-0">
          <span className="spinner-border spinner-border-sm me-2" role="status" aria-hidden="true"></span>
          Checking Plex…
        </p>
      </section>
    );
  }

  const message = statusErrorCopy(status.error);

  return (
    <section className="plex-page">
      <div className="d-flex align-items-center gap-2 mb-3">
        <i className="bi bi-speedometer2 fs-3 text-primary" aria-hidden="true"></i>
        <div>
          <h1 className="h3 mb-0">Dashboard</h1>
          {status.serverName ? <p className="text-primary mb-0">{status.serverName}</p> : null}
        </div>
      </div>
      {message ? <div className="alert alert-danger" role="alert">{message}</div> : null}
      <div className="d-flex flex-wrap gap-2 mb-4">
        <a className="btn btn-outline-primary" href="/Movies">
          <i className="bi bi-film me-1" aria-hidden="true"></i>
          Movies
        </a>
        <a className="btn btn-outline-primary" href="/Shows">
          <i className="bi bi-tv me-1" aria-hidden="true"></i>
          Shows
        </a>
      </div>
      {status.tokenValid ? (
        <>
          <RecentRow
            title="Recently added movies"
            items={status.recentlyAddedMovies ?? []}
            empty="No recently added movies."
            hrefFor={(item) => `/Media/${encodeURIComponent(item.ratingKey)}`}
            subtitleFor={(item) => item.year != null ? String(item.year) : undefined}
            hiddenKeys={hiddenKeys}
            onDeleted={(key) => setHiddenKeys((keys) => keys.includes(key) ? keys : [...keys, key])}
          />
          <RecentRow
            title="Recently added TV shows"
            items={status.recentlyAddedShows ?? []}
            empty="No recently added TV shows."
            hrefFor={(item) => `/Shows/${encodeURIComponent(item.ratingKey)}`}
            subtitleFor={(item) =>
              item.leafCount != null ? `${item.leafCount} episodes` : item.year != null ? String(item.year) : undefined
            }
            hiddenKeys={hiddenKeys}
            onDeleted={(key) => setHiddenKeys((keys) => keys.includes(key) ? keys : [...keys, key])}
          />
        </>
      ) : null}
      <h2 className="h5 mb-3">Libraries</h2>
      {emptyTrashNotice ? <div className="alert alert-success" role="status">{emptyTrashNotice}</div> : null}
      {status.libraries.length === 0 ? (
        <p className="text-body-secondary">No movie or TV libraries.</p>
      ) : (
        <div className="card">
          <div className="table-responsive">
            <table className="table table-hover align-middle mb-0">
              <thead>
                <tr>
                  <th>Library</th>
                  <th>Type</th>
                  <th>Maintenance</th>
                </tr>
              </thead>
              <tbody>
                {status.libraries.map((library) => (
                  <tr key={library.key}>
                    <td>
                      <a href={libraryHref(library)}>{library.title}</a>
                    </td>
                    <td>
                      <span className="badge text-bg-secondary">{typeLabel(library.type)}</span>
                    </td>
                    <td>
                      <button
                        type="button"
                        className="btn btn-outline-danger btn-sm"
                        disabled={!status.enableDelete}
                        onClick={() => {
                          setEmptyTrashNotice(null);
                          setEmptyTrashLibrary(library);
                        }}
                      >
                        Empty trash
                      </button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          {!status.enableDelete ? (
            <div className="card-footer text-body-secondary">
              Empty trash is turned off in this app (Features:EnableDelete).
            </div>
          ) : null}
        </div>
      )}
      {emptyTrashLibrary ? (
        <ConfirmEmptyTrashModal
          library={emptyTrashLibrary}
          onClose={() => setEmptyTrashLibrary(null)}
          onSuccess={(refreshed) => {
            const scan = refreshed ? ' A library scan was started.' : '';
            setEmptyTrashNotice(`Trash emptied for ${emptyTrashLibrary.title}.${scan}`);
            setEmptyTrashLibrary(null);
          }}
        />
      ) : null}
    </section>
  );
}

const el = document.getElementById('react-dashboard');
if (el) {
  createRoot(el).render(<Dashboard />);
}
