import { useEffect, useMemo, useRef, useState, type FormEvent } from 'react';
import { ApiError, apiPost } from './api';
import { statusErrorCopy } from './status';

export type DeleteVersion = {
  mediaId: string;
  parts: { filePath?: string | null; sizeDisplay?: string | null; sizeBytes?: number | null }[];
};

export type DeleteItem = {
  ratingKey: string;
  type: string;
  confirmationDisplay: string;
  versions: DeleteVersion[];
  parentRatingKey?: string | null;
  grandparentRatingKey?: string | null;
};

type DeleteResponse = {
  ok: boolean;
  mode: string;
  ratingKey: string;
};

function successHref(item: DeleteItem): string {
  if (item.type === 'season' && item.parentRatingKey) {
    return `/Shows/${encodeURIComponent(item.parentRatingKey)}`;
  }
  if (item.type === 'episode' && item.grandparentRatingKey && item.parentRatingKey) {
    return `/Shows/${encodeURIComponent(item.grandparentRatingKey)}/Season/${encodeURIComponent(item.parentRatingKey)}`;
  }
  if (item.type === 'episode' || item.type === 'season' || item.type === 'show') {
    return '/Shows';
  }
  return '/Movies';
}

function deleteErrorCopy(err: unknown): string {
  const code = err instanceof ApiError ? err.code : err instanceof Error ? err.message : '';
  if (code === 'plex_delete_failed') {
    const status = err instanceof ApiError && err.plexStatusCode != null ? ` Logged status ${err.plexStatusCode}.` : '';
    return `Plex could not delete this item. On the Plex server: Settings → Library → Allow media deletion.${status}`;
  }
  if (code === 'delete_disabled') {
    return 'Deletes are turned off in this app (Features:EnableDelete).';
  }
  if (code === 'csrf') {
    return 'The form expired. Refresh the page and try again.';
  }
  if (code === 'type_not_deletable') {
    return 'This item type cannot be removed here.';
  }
  if (code === 'invalid_body') {
    return 'The request was not understood. Refresh the page and try again.';
  }
  return statusErrorCopy(code) ?? (err instanceof Error ? err.message : 'The request failed.');
}

function warningCopy(type: string): string {
  if (type === 'show') {
    return 'Deleting this show from Plex will delete every season and episode and its media file(s) from disk on the Plex server if “Allow media deletion” is enabled.';
  }
  if (type === 'season') {
    return 'Deleting this season from Plex will delete every episode in the season and its media file(s) from disk on the Plex server if “Allow media deletion” is enabled.';
  }
  return 'Deleting from Plex will delete the media file(s) from disk on the Plex server if “Allow media deletion” is enabled. Metadata for this item is removed at the same time.';
}

export function ConfirmDeleteModal({
  item,
  onClose,
  onDeleted
}: {
  item: DeleteItem;
  onClose: () => void;
  onDeleted?: () => void;
}) {
  const cancelRef = useRef<HTMLButtonElement>(null);
  const [reason, setReason] = useState('');
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    cancelRef.current?.focus();
    document.body.classList.add('modal-open');
    return () => document.body.classList.remove('modal-open');
  }, []);

  const paths = useMemo(
    () => item.versions.flatMap((version) => version.parts.map((part) => part.filePath).filter(Boolean) as string[]),
    [item.versions]
  );
  const totalSize = useMemo(() => {
    const bytes = item.versions.reduce(
      (sum, version) => sum + version.parts.reduce((partSum, part) => partSum + (part.sizeBytes ?? 0), 0),
      0
    );
    if (bytes <= 0) {
      return item.versions.flatMap((version) => version.parts.map((part) => part.sizeDisplay).filter(Boolean)).join(', ')
        || 'size unknown';
    }
    const gib = bytes / 1_073_741_824;
    return `${bytes.toLocaleString('en-US')} bytes (${gib.toFixed(2)} GiB)`;
  }, [item.versions]);

  async function onSubmit(event: FormEvent): Promise<void> {
    event.preventDefault();
    if (submitting) {
      return;
    }

    setSubmitting(true);
    setError(null);
    try {
      await apiPost<DeleteResponse>(`/api/metadata/${encodeURIComponent(item.ratingKey)}/delete`, {
        mode: 'MediaAndMetadata',
        reason: reason.trim() || null
      });
      if (onDeleted) {
        onDeleted();
      } else {
        window.location.assign(successHref(item));
      }
    } catch (err: unknown) {
      const message = err instanceof Error ? err.message : '';
      if (message === 'unauthenticated') {
        window.location.assign('/Account/Login');
        return;
      }
      setError(deleteErrorCopy(err));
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
            aria-labelledby="delete-modal-title"
            onSubmit={onSubmit}
          >
            <div className="modal-header">
              <h2 className="modal-title h5" id="delete-modal-title">Confirm delete</h2>
              <button type="button" className="btn-close" aria-label="Close" onClick={onClose}></button>
            </div>
            <div className="modal-body">
              <div className="alert alert-danger">{warningCopy(item.type)}</div>
              <dl className="row">
                <dt className="col-sm-3">Item</dt>
                <dd className="col-sm-9">{item.confirmationDisplay}</dd>
                <dt className="col-sm-3">Type</dt>
                <dd className="col-sm-9">{item.type}</dd>
                {item.versions.length > 0 ? (
                  <>
                    <dt className="col-sm-3">Versions</dt>
                    <dd className="col-sm-9">{item.versions.length}</dd>
                    <dt className="col-sm-3">Size</dt>
                    <dd className="col-sm-9">{totalSize}</dd>
                  </>
                ) : null}
              </dl>
              {paths.length > 0 ? paths.map((path) => (
                <p className="mono" key={path}>{path}</p>
              )) : (
                <p className="text-body-secondary">
                  {item.type === 'show'
                    ? 'Episode files live on the Plex server. Deleting the show removes them with the metadata.'
                    : item.type === 'season'
                      ? 'Episode files live on the Plex server. Deleting the season removes them with the metadata.'
                      : 'No file paths on this item.'}
                </p>
              )}
              <div className="mb-0">
                <label className="form-label" htmlFor="delete-reason">Reason (optional)</label>
                <textarea
                  id="delete-reason"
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
              <button type="submit" className="btn btn-danger" disabled={submitting}>
                {submitting ? 'Deleting…' : 'Delete'}
              </button>
            </div>
          </form>
        </div>
      </div>
    </>
  );
}
