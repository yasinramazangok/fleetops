import { apiUrl } from '@/config';

const REQUEST_TIMEOUT_MS = 10_000;

export type FieldErrors = Record<string, string[]>;

type ApiErrorKind = 'config' | 'network' | 'http';

export class ApiError extends Error {
  constructor(
    readonly kind: ApiErrorKind,
    message: string,
    readonly status?: number,
    readonly fieldErrors?: FieldErrors,
  ) {
    super(message);
    this.name = 'ApiError';
  }
}

type ProblemDetails = {
  title?: string;
  detail?: string;
  errors?: FieldErrors;
};

let accessToken: string | null = null;
let onUnauthorized: (() => void) | null = null;

export function setAccessToken(token: string | null): void {
  accessToken = token;
}

export function getAccessToken(): string | null {
  return accessToken;
}

export function setUnauthorizedHandler(handler: (() => void) | null): void {
  onUnauthorized = handler;
}

/** A request sent with the access token was rejected with `401`: sign the user out. */
export function notifyUnauthorized(): void {
  onUnauthorized?.();
}

type RequestOptions = {
  method?: 'GET' | 'POST' | 'PUT' | 'DELETE';
  body?: unknown;
  /** Send the stored access token. A 401 on such a request signs the user out. */
  authenticated?: boolean;
};

export async function apiRequest<T>(path: string, options: RequestOptions = {}): Promise<T> {
  const { method = 'GET', body, authenticated = true } = options;

  if (!apiUrl) {
    throw new ApiError('config', 'EXPO_PUBLIC_API_URL is not set.');
  }

  const headers: Record<string, string> = { Accept: 'application/json' };
  if (body !== undefined) {
    headers['Content-Type'] = 'application/json';
  }
  const sentToken = authenticated ? accessToken : null;
  if (sentToken) {
    headers.Authorization = `Bearer ${sentToken}`;
  }

  const controller = new AbortController();
  const timeout = setTimeout(() => controller.abort(), REQUEST_TIMEOUT_MS);

  let response: Response;
  try {
    response = await fetch(`${apiUrl}${path}`, {
      method,
      headers,
      body: body === undefined ? undefined : JSON.stringify(body),
      signal: controller.signal,
    });
  } catch (error) {
    if (__DEV__) {
      // Diagnostics only: never include the body, token or password here.
      const { name, message } = error instanceof Error ? error : { name: typeof error, message: String(error) };
      console.warn(`[api] ${method} ${path} failed before a response: ${name}: ${message}`);
    }
    throw new ApiError('network', `Cannot reach the backend at ${apiUrl}.`);
  } finally {
    clearTimeout(timeout);
  }

  const text = await response.text();

  if (!response.ok) {
    if (response.status === 401 && sentToken) {
      notifyUnauthorized();
    }
    const problem = parseProblem(text);
    throw new ApiError(
      'http',
      problem?.title ?? problem?.detail ?? `Request failed (${response.status}).`,
      response.status,
      problem?.errors,
    );
  }

  return (text ? JSON.parse(text) : undefined) as T;
}

function parseProblem(text: string): ProblemDetails | null {
  if (!text) {
    return null;
  }
  try {
    return JSON.parse(text) as ProblemDetails;
  } catch {
    return null;
  }
}
