import { API_URL } from './config';

// Shared API client (spec 0005). Every request has a timeout, reports when it's
// slow, and turns failures into an ApiError with a kind the screens can explain.

export const SLOW_AFTER_MS = 5_000;
export const UPLOAD_TIMEOUT_MS = 90_000;
export const LOAD_TIMEOUT_MS = 60_000;

/** 'cancelled' means the caller stopped it, so there's nothing to tell the user. */
export type ApiErrorKind = 'rejected' | 'rateLimited' | 'server' | 'network' | 'cancelled';

export class ApiError extends Error {
  constructor(
    public kind: ApiErrorKind,
    public status?: number,
    /** Field messages from a 400 validation problem, e.g. "Photo must be 10 MB or smaller." */
    public details: string[] = [],
  ) {
    super(kind);
  }
}

type Options = {
  timeoutMs: number;
  /** Called once if the request is still running after SLOW_AFTER_MS. */
  onSlow?: () => void;
  /** Cancels the request (spec 0016). */
  signal?: AbortSignal;
};

/** A successful reply that has been received completely. */
export type ApiResponse = {
  headers: Pick<Headers, 'get'>;
  json: () => Promise<any>;
};

export async function apiFetch(
  path: string,
  init: RequestInit,
  { timeoutMs, onSlow, signal }: Options,
): Promise<ApiResponse> {
  if (signal?.aborted) throw new ApiError('cancelled');
  const controller = new AbortController();
  const abort = () => controller.abort();
  signal?.addEventListener('abort', abort);
  const timeout = setTimeout(abort, timeoutMs);
  const slow = onSlow ? setTimeout(onSlow, SLOW_AFTER_MS) : undefined;

  let response: Response;
  let body: string;
  try {
    response = await fetch(`${API_URL}${path}`, { ...init, signal: controller.signal });
    // Read inside the timeout: on a weak signal the headers can arrive and the rest never does.
    body = await response.text();
  } catch {
    // Network failure, our timeout, or the caller cancelled.
    throw new ApiError(signal?.aborted ? 'cancelled' : 'network');
  } finally {
    clearTimeout(timeout);
    clearTimeout(slow);
    signal?.removeEventListener('abort', abort);
  }

  if (response.ok) return { headers: response.headers, json: async () => parse(body, response.status) };
  if (response.status === 429) throw new ApiError('rateLimited', 429);
  if (response.status >= 400 && response.status < 500) {
    throw new ApiError('rejected', response.status, validationMessages(body));
  }
  throw new ApiError('server', response.status);
}

function parse(body: string, status: number) {
  try {
    return JSON.parse(body);
  } catch {
    throw new ApiError('server', status);
  }
}

/** Retries once after a network failure or timeout (used for loading, never for submitting). */
export async function apiFetchWithRetry(path: string, init: RequestInit, options: Options): Promise<ApiResponse> {
  try {
    return await apiFetch(path, init, options);
  } catch (error) {
    if (error instanceof ApiError && error.kind === 'network') {
      return apiFetch(path, init, options);
    }
    throw error;
  }
}

/** Starts waking a sleeping server in the background. Failures are ignored. */
export function wakeServer() {
  apiFetch('/health', {}, { timeoutMs: LOAD_TIMEOUT_MS }).catch(() => {});
}

function validationMessages(body: string): string[] {
  try {
    const errors: Record<string, string[]> = JSON.parse(body)?.errors ?? {};
    return Object.values(errors).flat().filter((m): m is string => typeof m === 'string');
  } catch {
    return [];
  }
}
