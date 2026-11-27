import { useEffect, useState } from 'react';
import { createRoot } from 'react-dom/client';
import { getStatus, statusErrorCopy, type LibraryDto, type PlexStatusDto } from '../../shared/status';
import { ConfirmEmptyTrashModal } from './ConfirmEmptyTrashModal';

function StatusCard({ label, ok, unknown }: { label: string; ok: boolean; unknown?: boolean }) {
  const value = unknown ? '—' : ok ? 'Yes' : 'No';
  const tone = unknown ? 'secondary' : ok ? 'success' : 'danger';
  return (
    <div className="col-md-4">
      <div className={`card h-100 border-${tone}`}>
        <div className="card-body">
          <div className="text-body-secondary small">{label}</div>
          <div className={`fs-4 fw-semibold text-${tone}`}>{value}</div>
        </div>
      </div>
    </div>
  );
}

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

function Dashboard() {
  const [status, setStatus] = useState<PlexStatusDto | null>(null);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [elapsedMs, setElapsedMs] = useState<number | null>(null);
  const [emptyTrashLibrary, setEmptyTrashLibrary] = useState<LibraryDto | null>(null);
  const [emptyTrashNotice, setEmptyTrashNotice] = useState<string | null>(null);

  useEffect(() => {
    let cancelled = false;
    const started = performance.now();
    getStatus()
      .then((data) => {
        if (cancelled) {
          return;
        }
        setElapsedMs(Math.round(performance.now() - started));
        setStatus(data);
      })
      .catch((err: unknown) => {
        if (cancelled) {
          return;
        }
        setElapsedMs(Math.round(performance.now() - started));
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
          {status.baseUrlHost ? <p className="text-primary mb-0">{status.baseUrlHost}</p> : null}
        </div>
      </div>
      <div className="row g-3 mb-4" role="group" aria-label="Plex status">
        <StatusCard label="Reachable" ok={status.reachable} unknown={!status.configured} />
        <StatusCard label="Token valid" ok={status.tokenValid} unknown={!status.configured} />
        <StatusCard
          label="Allow media deletion"
          ok={status.allowMediaDeletion}
          unknown={!status.tokenValid}
        />
      </div>
      {message ? <div className="alert alert-danger" role="alert">{message}</div> : null}
      <div className="card mb-4">
        <div className="card-body">
          <dl className="row mb-0">
            <dt className="col-sm-3">Version</dt>
            <dd className="col-sm-9">{status.version ?? '—'}</dd>
            <dt className="col-sm-3">Machine id</dt>
            <dd className="col-sm-9 mono">{status.machineIdentifier ?? '—'}</dd>
            <dt className="col-sm-3">Status latency</dt>
            <dd className="col-sm-9">{elapsedMs != null ? `${elapsedMs} ms` : '—'}</dd>
          </dl>
        </div>
      </div>
      <div className="d-flex gap-2 mb-3">
        <a className="btn btn-outline-primary" href="/Movies">
          <i className="bi bi-film me-1" aria-hidden="true"></i>
          Movies
        </a>
        <a className="btn btn-outline-primary" href="/Shows">
          <i className="bi bi-tv me-1" aria-hidden="true"></i>
          Shows
        </a>
      </div>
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
