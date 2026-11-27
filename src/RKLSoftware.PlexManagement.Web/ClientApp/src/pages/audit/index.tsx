import { useEffect, useState } from 'react';
import { createRoot } from 'react-dom/client';
import { apiGet } from '../../shared/api';
import { Pager } from '../../shared/Pager';

type AuditRowDto = {
  id: string;
  utcTimestamp: string;
  userName: string;
  fullName?: string;
  action: string;
  ratingKey: string;
  title: string;
  mediaType: string;
  success: boolean;
  plexStatusCode?: number | null;
  errorMessage?: string | null;
  reason?: string | null;
};

type AuditListResponse = {
  total: number;
  start: number;
  size: number;
  items: AuditRowDto[];
};

const pageSize = 50;
const maxWindow = 200;

function formatUtc(value: string): string {
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) {
    return value;
  }
  return date.toISOString().replace('T', ' ').replace(/\.\d{3}Z$/, ' UTC');
}

function displayName(row: AuditRowDto): string {
  if (row.fullName) {
    return row.userName ? `${row.fullName} (${row.userName})` : row.fullName;
  }
  return row.userName || '—';
}

function AuditPage() {
  const [start, setStart] = useState(0);
  const [page, setPage] = useState<AuditListResponse | null>(null);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    let cancelled = false;
    setLoading(true);
    const params = new URLSearchParams({
      start: String(start),
      size: String(pageSize)
    });

    apiGet<AuditListResponse>(`/api/audit?${params.toString()}`)
      .then((response) => {
        if (cancelled) {
          return;
        }
        setPage(response);
        setLoadError(null);
      })
      .catch((err: unknown) => {
        if (cancelled) {
          return;
        }
        const message = err instanceof Error ? err.message : 'Unable to load audit log.';
        if (message === 'unauthenticated') {
          window.location.assign('/Account/Login');
          return;
        }
        setLoadError(message);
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
  }, [start]);

  const total = page?.total ?? 0;
  const items = page?.items ?? [];
  const windowTotal = Math.min(total, maxWindow);

  return (
    <section className="plex-page">
      <div className="d-flex align-items-center gap-2 mb-2">
        <i className="bi bi-journal-text fs-3 text-primary" aria-hidden="true"></i>
        <h1 className="h3 mb-0">Audit</h1>
      </div>
      <p className="text-body-secondary">Newest delete attempts first. The table shows up to the last {maxWindow} rows.</p>
      {loadError ? <div className="alert alert-danger" role="alert">{loadError}</div> : null}
      {loading ? <p className="text-body-secondary">Loading audit log…</p> : null}
      {!loading && !loadError && page ? (
        <div className="card">
          <div className="table-responsive">
            <table className="table table-hover align-middle mb-0">
              <thead>
                <tr>
                  <th>When (UTC)</th>
                  <th>User</th>
                  <th>Action</th>
                  <th>Title</th>
                  <th>Type</th>
                  <th>Result</th>
                  <th>Reason / error</th>
                </tr>
              </thead>
              <tbody>
                {items.length === 0 ? (
                  <tr>
                    <td colSpan={7} className="text-body-secondary">No audit entries yet.</td>
                  </tr>
                ) : items.map((row) => (
                  <tr key={row.id}>
                    <td className="mono">{formatUtc(row.utcTimestamp)}</td>
                    <td>{displayName(row)}</td>
                    <td>{row.action || '—'}</td>
                    <td>{row.title || '—'}</td>
                    <td>{row.mediaType || '—'}</td>
                    <td>
                      <span className={`badge ${row.success ? 'text-bg-success' : 'text-bg-danger'}`}>
                        {row.success ? 'Success' : 'Failed'}
                        {row.plexStatusCode != null ? ` (${row.plexStatusCode})` : ''}
                      </span>
                    </td>
                    <td>{row.errorMessage || row.reason || '—'}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <div className="card-body py-2">
            <Pager
              start={start}
              count={items.length}
              total={windowTotal}
              pageSize={pageSize}
              onChange={setStart}
              suffix={total > maxWindow ? ` (newest ${maxWindow})` : undefined}
            />
          </div>
        </div>
      ) : null}
    </section>
  );
}

const el = document.getElementById('react-audit');
if (el) {
  createRoot(el).render(<AuditPage />);
}
