import { apiFetch, apiFetchWithRetry, LOAD_TIMEOUT_MS } from './api';
import { getDeviceId } from './deviceId';

// The report shape the API returns (specs 0001, 0012, 0013, 0014).
export type ReportKind = 'Found' | 'Lost';
export type Species = 'Dog' | 'Cat' | 'Other';

export type Report = {
  id: number;
  kind: ReportKind;
  species: Species;
  petName?: string;
  photoUrl: string;
  comment: string | null;
  latitude: number;
  longitude: number;
  status: 'Open' | 'Reunited';
  createdAt: string;
  contactPhone?: string;
  contactEmail?: string;
  /** Only in /my-reports: hidden from everyone else by moderation (spec 0015). */
  hidden?: boolean;
  /** Only in /my-reports: still on the public map (spec 0016). */
  listed?: boolean;
  /** The map list says whether there are contact details; only GET /found-pets/{id} has them (spec 0016). */
  hasContact?: boolean;
};

export const DEVICE_ID_HEADER = 'X-Device-Id';

export async function deviceHeaders(): Promise<Record<string, string>> {
  return { [DEVICE_ID_HEADER]: await getDeviceId() };
}

// Ids of reports this install created, so the map can offer owner actions (spec 0013).
let ownIds = new Set<number>();
let ownIdsLoaded = false;
const listeners = new Set<() => void>();

export function isOwnReport(id: number) {
  return ownIds.has(id);
}

export function onOwnReportsChanged(listener: () => void) {
  listeners.add(listener);
  return () => {
    listeners.delete(listener);
  };
}

/** False until /my-reports has answered once, so the map can try again (spec 0015). */
export function ownReportsLoaded() {
  return ownIdsLoaded;
}

// Told when one of our reports leaves the map, whichever screen did it (spec 0015).
const removedListeners = new Set<(id: number) => void>();

export function onReportRemoved(listener: (id: number) => void) {
  removedListeners.add(listener);
  return () => {
    removedListeners.delete(listener);
  };
}

function setOwnIds(ids: Iterable<number>) {
  ownIds = new Set(ids);
  listeners.forEach((l) => l());
}

export function rememberOwnReport(id: number) {
  setOwnIds([...ownIds, id]);
}

/** GET /my-reports: this install's reports, newest first, a page at a time. */
export async function loadMyReports(before?: number): Promise<{ reports: Report[]; more: boolean }> {
  const response = await apiFetchWithRetry(`/my-reports${before ? `?before=${before}` : ''}`, { headers: await deviceHeaders() }, { timeoutMs: LOAD_TIMEOUT_MS });
  const reports: Report[] = await response.json();
  ownIdsLoaded = true;
  const more = response.headers.get('X-Truncated') === 'true';
  // Only a complete answer can say that a report is no longer ours.
  setOwnIds([...(before || more ? ownIds : []), ...reports.map((r) => r.id)]);
  return { reports, more };
}

/** One report with its contact details (spec 0016). */
export async function loadReport(id: number, signal: AbortSignal): Promise<Report> {
  const response = await apiFetchWithRetry(`/found-pets/${id}`, {}, { timeoutMs: LOAD_TIMEOUT_MS, signal });
  return response.json();
}

/** Stops showing everything from this report's poster on this phone (spec 0017). */
export async function hidePoster(reportId: number): Promise<void> {
  await apiFetch(
    `/found-pets/${reportId}/hide-poster`,
    { method: 'POST', headers: await deviceHeaders() },
    { timeoutMs: LOAD_TIMEOUT_MS },
  );
}

export async function showHiddenPosters(): Promise<void> {
  await apiFetch('/hidden-posters', { method: 'DELETE', headers: await deviceHeaders() }, { timeoutMs: LOAD_TIMEOUT_MS });
}

export async function markReunited(id: number): Promise<void> {
  await apiFetch(
    `/found-pets/${id}`,
    {
      method: 'PATCH',
      headers: { ...(await deviceHeaders()), 'Content-Type': 'application/json' },
      body: JSON.stringify({ status: 'Reunited' }),
    },
    { timeoutMs: LOAD_TIMEOUT_MS },
  );
  removedListeners.forEach((l) => l(id));
}

export async function deleteReport(id: number): Promise<void> {
  await apiFetch(`/found-pets/${id}`, { method: 'DELETE', headers: await deviceHeaders() }, { timeoutMs: LOAD_TIMEOUT_MS });
  setOwnIds([...ownIds].filter((x) => x !== id));
  removedListeners.forEach((l) => l(id));
}

export function reportTitle(r: Pick<Report, 'kind' | 'species' | 'petName'>) {
  const what = `${r.kind} ${r.species.toLowerCase()}`;
  return r.petName ? `${what}: ${r.petName}` : what;
}

export function timeAgo(iso: string) {
  const minutes = Math.max(0, Math.round((Date.now() - new Date(iso).getTime()) / 60000));
  if (minutes < 1) return 'Just now';
  if (minutes < 60) return `${minutes} min ago`;
  const hours = Math.round(minutes / 60);
  if (hours < 24) return `${hours} hour${hours === 1 ? '' : 's'} ago`;
  const days = Math.round(hours / 24);
  return `${days} day${days === 1 ? '' : 's'} ago`;
}
