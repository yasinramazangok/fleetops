import { apiUrl } from '@/config';
import { strings } from '@/strings';

import { ApiError } from './client';

/** A Turkish message for a failed load: configuration and network problems first, otherwise `fallback`. */
export function describeLoadError(e: unknown, fallback: string): string {
  if (e instanceof ApiError) {
    if (e.kind === 'config') return strings.common.missingApiUrl;
    if (e.kind === 'network') return strings.common.backendUnreachable(apiUrl ?? '');
  }
  return fallback;
}

/** Not found, or not visible to this user: the backend answers both with `404`. */
export function isNotFound(e: unknown): boolean {
  return e instanceof ApiError && e.kind === 'http' && e.status === 404;
}
