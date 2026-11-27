import { useEffect, useRef, useState, type FormEvent } from 'react';
import { ApiError, apiPost } from '../../shared/api';
import { statusErrorCopy, type LibraryDto } from '../../shared/status';

type EmptyTrashResponse = {
  ok: boolean;
  sectionKey: string;
  refreshed: boolean;
};

function matchesConfirmation(typed: string, expected: string): boolean {
  return typed.trim().toLowerCase() === expected.trim().toLowerCase();
}

function emptyTrashErrorCopy(err: unknown): string {
  const code = err instanceof ApiError ? err.code : err instanceof Error ? err.message : '';
  if (code === 'plex_delete_failed') {
    const status = err instanceof ApiError && err.plexStatusCode != null ? ` Logged status ${err.plexStatusCode}.` : '';
    return `Plex could not empty trash for this library.${status}`;
  }
  if (code === 'confirmation_mismatch') {
    return 'The confirmation text did not match. Type the library title exactly.';
  }
  if (code === 'delete_disabled') {
    return 'Empty trash is turned off in this app (Features:EnableDelete).';
  }
  if (code === 'csrf') {
    return 'The form expired. Refresh the page and try again.';
  }
  if (code === 'invalid_body') {
    return 'The request was not understood. Refresh the page and try again.';
  }
  return statusErrorCopy(code) ?? (err instanceof Error ? err.message : 'The request failed.');
}

export function ConfirmEmptyTrashModal({
  library,
  onClose,
  onSuccess
}: {
  library: LibraryDto;
  onClose: () => void;
  onSuccess: (refreshed: boolean) => void;
}) {
  const cancelRef = useRef<HTMLButtonElement>(null);
  const [typed, setTyped] = useState('');
  const [refreshFirst, setRefreshFirst] = useState(false);
  const [reason, setReason] = useState('');
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    cancelRef.current?.focus();
    document.body.classList.add('modal-open');
    return () => document.body.classList.remove('modal-open');
  }, []);

  const confirmationOk = matchesConfirmation(typed, library.title);
  const canSubmit = confirmationOk && !submitting;

  async function onSubmit(event: FormEvent): Promise<void> {
    event.preventDefault();
    if (!canSubmit) {
      return;
    }

    setSubmitting(true);
    setError(null);
    try {
      const result = await apiPost<EmptyTrashResponse>(
        `/api/libraries/${encodeURIComponent(library.key)}/empty-trash`,
        {
          confirmationTitle: typed.trim(),
          refreshFirst,
          reason: reason.trim() || null
        }
      );
      onSuccess(result.refreshed);
    } catch (err: unknown) {
      const message = err instanceof Error ? err.message : '';
      if (message === 'unauthenticated') {
        window.location.assign('/Account/Login');
        return;
      }
      setError(emptyTrashErrorCopy(err));
      setSubmitting(false);
    }
  }

  return (
    <>
      <div className="modal-backdrop fade show"></div>
      <div className="modal fade show d-block" tabIndex={-1} role="presentation">
        <div className="modal-dialog modal-dialog-centered modal-lg modal-dialog-scrollable">
          <form
            className="modal-content"
            role="dialog"
            aria-modal="true"
            aria-labelledby="empty-trash-title"
            onSubmit={onSubmit}
          >
            <div className="modal-header">
              <h2 className="modal-title h5" id="empty-trash-title">Empty trash</h2>
              <button type="button" className="btn-close" aria-label="Close" onClick={onClose}></button>
            </div>
            <div className="modal-body">
              <p>
                Empty trash purges leftover metadata after files were already removed outside Plex.
                Remaining files in the library folder are left on disk.
              </p>
              <dl className="row">
                <dt className="col-sm-3">Library</dt>
                <dd className="col-sm-9">{library.title}</dd>
                <dt className="col-sm-3">Type</dt>
                <dd className="col-sm-9">{library.type}</dd>
              </dl>
              <div className="form-check mb-3">
                <input
                  id="refresh-first"
                  className="form-check-input"
                  type="checkbox"
                  checked={refreshFirst}
                  onChange={(event) => setRefreshFirst(event.target.checked)}
                />
                <label className="form-check-label" htmlFor="refresh-first">
                  Scan the library first (does not wait for the scan to finish)
                </label>
              </div>
              <div className="mb-3">
                <label className="form-label" htmlFor="empty-trash-confirm">
                  Type this exactly to confirm: <span className="mono">{library.title}</span>
                </label>
                <input
                  id="empty-trash-confirm"
                  className="form-control"
                  type="text"
                  value={typed}
                  onChange={(event) => setTyped(event.target.value)}
                  autoComplete="off"
                  aria-label="Confirmation title"
                />
              </div>
              <div className="mb-0">
                <label className="form-label" htmlFor="empty-trash-reason">Reason (optional)</label>
                <textarea
                  id="empty-trash-reason"
                  className="form-control"
                  value={reason}
                  onChange={(event) => setReason(event.target.value.slice(0, 500))}
                  maxLength={500}
                  rows={2}
                />
              </div>
              {error ? <div className="alert alert-danger mt-3 mb-0" role="alert">{error}</div> : null}
            </div>
            <div className="modal-footer">
              <button ref={cancelRef} type="button" className="btn btn-secondary" onClick={onClose}>
                Cancel
              </button>
              <button type="submit" className="btn btn-danger" disabled={!canSubmit}>
                {submitting ? 'Emptying…' : 'Empty trash'}
              </button>
            </div>
          </form>
        </div>
      </div>
    </>
  );
}
