import { apiGet } from './api';

export type LibraryDto = {
  key: string;
  title: string;
  type: string;
};

export type RecentItemDto = {
  ratingKey: string;
  title: string;
  type?: string | null;
  year?: number | null;
  leafCount?: number | null;
  thumbUrl?: string | null;
  confirmationDisplay: string;
};

export type PlexStatusDto = {
  configured: boolean;
  reachable: boolean;
  tokenValid: boolean;
  allowMediaDeletion: boolean;
  enableDelete: boolean;
  machineIdentifier?: string | null;
  version?: string | null;
  baseUrlHost?: string | null;
  serverName?: string | null;
  error?: string | null;
  libraries: LibraryDto[];
  recentlyAddedMovies: RecentItemDto[];
  recentlyAddedShows: RecentItemDto[];
};

export function getStatus(): Promise<PlexStatusDto> {
  return apiGet<PlexStatusDto>('/api/status');
}

export function statusErrorCopy(error: string | null | undefined): string | null {
  switch (error) {
    case 'not_configured':
      return 'Plex is not configured. Set Plex:BaseUrl and Plex:Token (user-secrets or Plex__Token).';
    case 'unreachable':
    case 'plex_unreachable':
      return 'Plex is unreachable. Check that the local server is running at the configured host.';
    case 'token_rejected':
      return 'Plex token rejected. Check the Token value in Plex configuration (user-secrets or Plex__Token).';
    case 'section_not_found':
      return 'That library was not found.';
    case 'section_key_required':
      return 'Select a library.';
    case 'not_found':
      return 'That item was not found.';
    case 'unexpected':
      return 'Plex returned an unexpected response.';
    case 'unauthenticated':
      return 'Your session expired. Sign in again.';
    default:
      return error ?? null;
  }
}
