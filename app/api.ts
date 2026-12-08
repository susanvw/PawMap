import { API_URL } from './config';

// Shared API client (spec 0005). Every request has a timeout, reports when it's
// slow, and turns failures into an ApiError with a kind the screens can explain.

export const SLOW_AFTER_MS = 5_000;
export const UPLOAD_TIMEOUT_MS = 90_000;
export const LOAD_TIMEOUT_MS = 60_000;

export type ApiErrorKind = 'rejected' | 'rateLimited' | 'server' | 'network';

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
};

export async function apiFetch(path: string, init: RequestInit, { timeoutMs, onSlow }: Options): Promise<Response> {
  const controller = new AbortController();
  const timeout = setTimeout(() => controller.abort(), timeoutMs);
  const slow = onSlow ? setTimeout(onSlow, SLOW_AFTER_MS) : undefined;

  let response: Response;
  try {
    response = await fetch(`${API_URL}${path}`, { ...init, signal: controller.signal });
  } catch {
    // Network failure or our timeout.
    throw new ApiError('network');
  } finally {
    clearTimeout(timeout);
    if (slow) clearTimeout(slow);
  }

  if (response.ok) return response;
  if (response.status === 429) throw new ApiError('rateLimited', 429);
  if (response.status >= 400 && response.status < 500) {
    throw new ApiError('rejected', response.status, await validationMessages(response));
  }
  throw new ApiError('server', response.status);
}

/** Retries once after a network failure or timeout (used for loading, never for submitting). */
export async function apiFetchWithRetry(path: string, init: RequestInit, options: Options): Promise<Response> {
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

async function validationMessages(response: Response): Promise<string[]> {
  try {
    const body = await response.json();
    const errors: Record<string, string[]> = body?.errors ?? {};
    return Object.values(errors).flat().filter((m): m is string => typeof m === 'string');
  } catch {
    return [];
  }
}
