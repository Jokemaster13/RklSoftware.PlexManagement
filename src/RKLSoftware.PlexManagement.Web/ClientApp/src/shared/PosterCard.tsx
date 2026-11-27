import { useEffect, useRef, useState } from 'react';
import { apiGet } from './api';
import { ConfirmDeleteModal, type DeleteItem } from './ConfirmDeleteModal';
import { FileInfoModal } from './FileInfoModal';
import type { MediaDetailDto } from './media';
import { statusErrorCopy } from './status';

export function removeLabelFor(type?: string | null): string {
  switch (type) {
    case 'show':
      return 'Remove show';
    case 'season':
      return 'Remove season';
    case 'episode':
      return 'Remove episode';
    default:
      return 'Remove movie';
  }
}

export function PosterCard({
  href,
  thumbUrl,
  title,
  subtitle,
  ratingKey,
  type,
  onDeleted
}: {
  href: string;
  thumbUrl?: string | null;
  title: string;
  subtitle?: string | null;
  ratingKey: string;
  type?: string | null;
  onDeleted?: (ratingKey: string) => void;
}) {
  const rootRef = useRef<HTMLElement | null>(null);
  const [failed, setFailed] = useState(false);
  const [menuOpen, setMenuOpen] = useState(false);
  const [deleteItem, setDeleteItem] = useState<DeleteItem | null>(null);
  const [fileInfo, setFileInfo] = useState<MediaDetailDto | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);
  const [removing, setRemoving] = useState(false);
  const [loadingInfo, setLoadingInfo] = useState(false);
  const removeLabel = removeLabelFor(type);

  useEffect(() => {
    if (!menuOpen) {
      return;
    }

    function onPointerDown(event: PointerEvent): void {
      if (rootRef.current && !rootRef.current.contains(event.target as Node)) {
        setMenuOpen(false);
      }
    }

    function onKeyDown(event: KeyboardEvent): void {
      if (event.key === 'Escape') {
        setMenuOpen(false);
      }
    }

    document.addEventListener('pointerdown', onPointerDown);
    document.addEventListener('keydown', onKeyDown);
    return () => {
      document.removeEventListener('pointerdown', onPointerDown);
      document.removeEventListener('keydown', onKeyDown);
    };
  }, [menuOpen]);

  async function loadDetail(): Promise<MediaDetailDto> {
    return apiGet<MediaDetailDto>(`/api/metadata/${encodeURIComponent(ratingKey)}`);
  }

  async function onViewFileInfo(): Promise<void> {
    if (loadingInfo || removing) {
      return;
    }

    setMenuOpen(false);
    setLoadingInfo(true);
    setActionError(null);
    try {
      setFileInfo(await loadDetail());
    } catch (err: unknown) {
      const message = err instanceof Error ? err.message : 'Unable to load media.';
      if (message === 'unauthenticated') {
        window.location.assign('/Account/Login');
        return;
      }
      setActionError(statusErrorCopy(message) ?? message);
    } finally {
      setLoadingInfo(false);
    }
  }

  async function onRemove(): Promise<void> {
    if (removing || loadingInfo) {
      return;
    }

    setMenuOpen(false);
    setRemoving(true);
    setActionError(null);
    try {
      const detail = await loadDetail();
      setDeleteItem({
        ratingKey: detail.ratingKey || ratingKey,
        type: detail.type || type || 'movie',
        confirmationDisplay: detail.confirmationDisplay || title,
        versions: detail.versions ?? [],
        parentRatingKey: detail.parentRatingKey,
        grandparentRatingKey: detail.grandparentRatingKey
      });
    } catch (err: unknown) {
      const message = err instanceof Error ? err.message : 'Unable to load media.';
      if (message === 'unauthenticated') {
        window.location.assign('/Account/Login');
        return;
      }
      setActionError(statusErrorCopy(message) ?? message);
    } finally {
      setRemoving(false);
    }
  }

  return (
    <>
      <article ref={rootRef} className={`poster-card${menuOpen ? ' is-menu-open' : ''}`}>
        <div className="poster-card__media">
          <a className="poster-card__hit" href={href} aria-label={title}>
            {thumbUrl && !failed ? (
              <img className="poster-card__image" src={thumbUrl} alt="" onError={() => setFailed(true)} />
            ) : (
              <div className="poster-card__image poster-card__placeholder" aria-hidden="true">{title}</div>
            )}
          </a>
          <button
            type="button"
            className="poster-card__menu-btn"
            aria-label={`Actions for ${title}`}
            aria-haspopup="menu"
            aria-expanded={menuOpen}
            onClick={() => setMenuOpen((open) => !open)}
          >
            <i className="bi bi-three-dots-vertical" aria-hidden="true"></i>
          </button>
          {menuOpen ? (
            <div className="poster-card__menu" role="menu">
              <button
                type="button"
                role="menuitem"
                disabled={loadingInfo}
                onClick={() => { void onViewFileInfo(); }}
              >
                {loadingInfo ? 'Loading…' : 'View File Info'}
              </button>
              <button
                type="button"
                role="menuitem"
                className="poster-card__menu-remove"
                disabled={removing}
                onClick={() => { void onRemove(); }}
              >
                {removing ? 'Loading…' : removeLabel}
              </button>
            </div>
          ) : null}
        </div>
        <a className="poster-card__title" href={href}>{title}</a>
        {subtitle ? <div className="poster-card__meta">{subtitle}</div> : null}
        {actionError ? <div className="poster-card__error" role="alert">{actionError}</div> : null}
      </article>
      {deleteItem ? (
        <ConfirmDeleteModal
          item={deleteItem}
          onClose={() => setDeleteItem(null)}
          onDeleted={onDeleted ? () => {
            const key = deleteItem.ratingKey;
            setDeleteItem(null);
            onDeleted(key);
          } : undefined}
        />
      ) : null}
      {fileInfo ? (
        <FileInfoModal item={fileInfo} onClose={() => setFileInfo(null)} />
      ) : null}
    </>
  );
}
