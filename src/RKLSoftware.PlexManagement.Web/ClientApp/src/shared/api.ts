import { antiForgeryHeaders } from './csrf';

export class ApiError extends Error {
  readonly code: string;
  readonly plexStatusCode?: number;

  constructor(code: string, plexStatusCode?: number) {
    super(code);
    this.name = 'ApiError';
    this.code = code;
    this.plexStatusCode = plexStatusCode;
  }
}

export async function apiGet<T>(url: string): Promise<T> {
  const response = await fetch(url, { credentials: 'same-origin' });
  return readJson<T>(response);
}

export async function apiPost<T>(url: string, body: unknown): Promise<T> {
  const response = await fetch(url, {
    method: 'POST',
    credentials: 'same-origin',
    headers: {
      'Content-Type': 'application/json',
      ...antiForgeryHeaders()
    },
    body: JSON.stringify(body)
  });
  return readJson<T>(response);
}

async function readJson<T>(response: Response): Promise<T> {
  const text = await response.text();
  const payload: unknown = text ? JSON.parse(text) : null;
  if (!response.ok) {
    let message = response.statusText;
    let plexStatusCode: number | undefined;
    if (payload && typeof payload === 'object' && 'error' in payload) {
      const error = (payload as { error: unknown }).error;
      if (typeof error === 'string' && error.length > 0) {
        message = error;
      }
      if ('plexStatusCode' in payload) {
        const code = (payload as { plexStatusCode: unknown }).plexStatusCode;
        if (typeof code === 'number') {
          plexStatusCode = code;
        }
      }
    }
    throw new ApiError(message, plexStatusCode);
  }
  return payload as T;
}
