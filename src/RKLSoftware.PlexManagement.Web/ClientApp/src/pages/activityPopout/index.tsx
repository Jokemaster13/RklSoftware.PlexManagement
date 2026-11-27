import { useEffect, useRef, useState } from 'react';
import { createRoot } from 'react-dom/client';
import { getStatus, statusErrorCopy, type PlexStatusDto } from '../../shared/status';

function StatusRow({ label, ok, unknown }: { label: string; ok: boolean; unknown?: boolean }) {
  const value = unknown ? '—' : ok ? 'Yes' : 'No';
  const tone = unknown ? 'secondary' : ok ? 'success' : 'danger';
  return (
    <div className="plex-activity-row">
      <span>{label}</span>
      <span className={`badge text-bg-${tone}`}>{value}</span>
    </div>
  );
}

function ActivityPopout() {
  const [open, setOpen] = useState(false);
  const [status, setStatus] = useState<PlexStatusDto | null>(null);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [elapsedMs, setElapsedMs] = useState<number | null>(null);
  const [loading, setLoading] = useState(false);
  const wrapRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    if (!open) {
      return;
    }

    let cancelled = false;
    setLoading(true);
    const started = performance.now();
    getStatus()
      .then((data) => {
        if (cancelled) {
          return;
        }
        setElapsedMs(Math.round(performance.now() - started));
        setStatus(data);
        setLoadError(null);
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
      })
      .finally(() => {
        if (!cancelled) {
          setLoading(false);
        }
      });

    return () => {
      cancelled = true;
    };
  }, [open]);

  useEffect(() => {
    if (!open) {
      return;
    }

    const onPointer = (event: PointerEvent) => {
      if (wrapRef.current && !wrapRef.current.contains(event.target as Node)) {
        setOpen(false);
      }
    };
    const onKey = (event: KeyboardEvent) => {
      if (event.key === 'Escape') {
        setOpen(false);
      }
    };
    document.addEventListener('pointerdown', onPointer);
    document.addEventListener('keydown', onKey);
    return () => {
      document.removeEventListener('pointerdown', onPointer);
      document.removeEventListener('keydown', onKey);
    };
  }, [open]);

  const message = loadError ?? statusErrorCopy(status?.error);

  return (
    <div ref={wrapRef}>
      <button
        type="button"
        className="plex-icon-btn"
        title="Activity"
        aria-label="Activity"
        aria-haspopup="dialog"
        aria-expanded={open}
        aria-controls="plex-activity-popout"
        onClick={() => setOpen((value) => !value)}
      >
        <i className="bi bi-activity" aria-hidden="true"></i>
      </button>
      {open ? (
        <div
          id="plex-activity-popout"
          className="plex-activity-popout"
          role="dialog"
          aria-label="Plex status"
        >
          <div className="plex-activity-popout__header">
            <div className="plex-activity-popout__title">Plex status</div>
            {status?.serverName ? (
              <div className="plex-activity-popout__server">{status.serverName}</div>
            ) : null}
          </div>
          {loading && !status && !loadError ? (
            <p className="text-body-secondary mb-0">
              <span className="spinner-border spinner-border-sm me-2" role="status" aria-hidden="true"></span>
              Checking Plex…
            </p>
          ) : (
            <>
              {message ? <div className="alert alert-danger py-2 mb-3" role="alert">{message}</div> : null}
              <StatusRow label="Reachable" ok={!!status?.reachable} unknown={!status?.configured} />
              <StatusRow label="Token valid" ok={!!status?.tokenValid} unknown={!status?.configured} />
              <StatusRow
                label="Allow media deletion"
                ok={!!status?.allowMediaDeletion}
                unknown={!status?.tokenValid}
              />
              <dl className="plex-activity-meta">
                <dt>Version</dt>
                <dd>{status?.version ?? '—'}</dd>
                <dt>Machine id</dt>
                <dd className="mono">{status?.machineIdentifier ?? '—'}</dd>
                <dt>Status latency</dt>
                <dd>{elapsedMs != null ? `${elapsedMs} ms` : '—'}</dd>
              </dl>
            </>
          )}
          <a className="btn btn-primary w-100" href="/Activity">
            <i className="bi bi-broadcast me-1" aria-hidden="true"></i>
            Live activity
          </a>
        </div>
      ) : null}
    </div>
  );
}

const el = document.getElementById('react-activity');
if (el) {
  createRoot(el).render(<ActivityPopout />);
}
