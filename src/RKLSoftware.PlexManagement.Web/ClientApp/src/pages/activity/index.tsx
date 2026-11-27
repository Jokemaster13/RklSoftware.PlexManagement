import { useEffect, useState } from 'react';
import { createRoot } from 'react-dom/client';
import { apiGet } from '../../shared/api';
import { statusErrorCopy } from '../../shared/status';

type SessionDto = {
  sessionKey: string;
  ratingKey: string;
  type: string;
  title: string;
  showTitle?: string | null;
  userTitle?: string | null;
  playerTitle?: string | null;
  playerProduct?: string | null;
  state?: string | null;
  location?: string | null;
  stream: string;
  progressPercent?: number | null;
  position?: string | null;
  duration?: string | null;
  thumbUrl?: string | null;
};

type ServerActivityDto = {
  uuid: string;
  title: string;
  subtitle?: string | null;
  type?: string | null;
  progress?: number | null;
};

type ActivityResponse = {
  sessions: SessionDto[];
  activities: ServerActivityDto[];
};

const pollMs = 5000;

function playerLabel(session: SessionDto): string {
  const parts = [session.playerTitle, session.playerProduct, session.location].filter(Boolean);
  return parts.length > 0 ? parts.join(' · ') : 'Unknown player';
}

function SessionCard({ session }: { session: SessionDto }) {
  const percent = session.progressPercent ?? 0;
  return (
    <article className="plex-session">
      {session.thumbUrl ? (
        <img className="plex-session__thumb" src={session.thumbUrl} alt="" />
      ) : (
        <div className="plex-session__thumb plex-session__thumb--empty" aria-hidden="true"></div>
      )}
      <div className="plex-session__body">
        <h2 className="plex-session__title">{session.title}</h2>
        <p className="plex-session__meta mb-1">
          {session.userTitle ?? 'Unknown user'}
          {session.state ? ` · ${session.state}` : ''}
        </p>
        <p className="plex-session__meta mb-2">{playerLabel(session)} · {session.stream}</p>
        <div
          className="progress"
          role="progressbar"
          aria-label="Playback progress"
          aria-valuenow={percent}
          aria-valuemin={0}
          aria-valuemax={100}
        >
          <div className="progress-bar" style={{ width: `${percent}%` }}></div>
        </div>
        <p className="plex-session__meta mt-1 mb-0">
          {session.position ?? '0:00'} / {session.duration ?? '—'}
          {session.progressPercent != null ? ` · ${session.progressPercent}%` : ''}
        </p>
      </div>
    </article>
  );
}

function ActivityPage() {
  const [data, setData] = useState<ActivityResponse | null>(null);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    let cancelled = false;
    const load = () => {
      apiGet<ActivityResponse>('/api/activity')
        .then((response) => {
          if (cancelled) {
            return;
          }
          setData(response);
          setLoadError(null);
        })
        .catch((err: unknown) => {
          if (cancelled) {
            return;
          }
          const message = err instanceof Error ? err.message : 'Unable to load activity.';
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
    };

    load();
    const timer = window.setInterval(load, pollMs);
    return () => {
      cancelled = true;
      window.clearInterval(timer);
    };
  }, []);

  const sessions = data?.sessions ?? [];
  const activities = data?.activities ?? [];

  return (
    <section className="plex-page">
      <div className="d-flex align-items-center gap-2 mb-2">
        <i className="bi bi-broadcast fs-3 text-primary" aria-hidden="true"></i>
        <h1 className="h3 mb-0">Live activity</h1>
      </div>
      <p className="text-body-secondary">What is playing on this Plex server, refreshed every 5 seconds.</p>
      {loadError ? <div className="alert alert-danger" role="alert">{loadError}</div> : null}
      {loading && !data ? (
        <p className="text-body-secondary">
          <span className="spinner-border spinner-border-sm me-2" role="status" aria-hidden="true"></span>
          Loading activity…
        </p>
      ) : null}
      <h2 className="h5 mt-4">Now playing</h2>
      {sessions.length === 0 && !loading ? (
        <p className="text-body-secondary">Nothing is playing on this Plex server.</p>
      ) : (
        <div className="plex-session-list">
          {sessions.map((session) => (
            <SessionCard key={session.sessionKey || session.ratingKey} session={session} />
          ))}
        </div>
      )}
      <h2 className="h5 mt-4">Server jobs</h2>
      {activities.length === 0 ? (
        <p className="text-body-secondary mb-0">No server jobs running.</p>
      ) : (
        <ul className="list-unstyled plex-job-list">
          {activities.map((job) => (
            <li key={job.uuid || job.title} className="plex-job">
              <div className="fw-semibold">{job.title || 'Job'}</div>
              {job.subtitle ? <div className="text-body-secondary">{job.subtitle}</div> : null}
              {job.progress != null ? (
                <div
                  className="progress mt-2"
                  role="progressbar"
                  aria-label={job.title || 'Job progress'}
                  aria-valuenow={job.progress}
                  aria-valuemin={0}
                  aria-valuemax={100}
                >
                  <div className="progress-bar" style={{ width: `${Math.max(0, Math.min(100, job.progress))}%` }}></div>
                </div>
              ) : null}
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}

const el = document.getElementById('react-activity-page');
if (el) {
  createRoot(el).render(<ActivityPage />);
}
