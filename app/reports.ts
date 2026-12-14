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
};

export const DEVICE_ID_HEADER = 'X-Device-Id';

export async function deviceHeaders(): Promise<Record<string, string>> {
  return { [DEVICE_ID_HEADER]: await getDeviceId() };
}

// Ids of reports this install created, so the map can offer owner actions (spec 0013).
let ownIds = new Set<number>();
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

function setOwnIds(ids: Iterable<number>) {
  ownIds = new Set(ids);
  listeners.forEach((l) => l());
}

export function rememberOwnReport(id: number) {
  setOwnIds([...ownIds, id]);
}

/** GET /my-reports: this install's reports, newest first. */
export async function loadMyReports(): Promise<Report[]> {
  const response = await apiFetchWithRetry('/my-reports', { headers: await deviceHeaders() }, { timeoutMs: LOAD_TIMEOUT_MS });
  const reports: Report[] = await response.json();
  setOwnIds(reports.map((r) => r.id));
  return reports;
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
}

export async function deleteReport(id: number): Promise<void> {
  await apiFetch(`/found-pets/${id}`, { method: 'DELETE', headers: await deviceHeaders() }, { timeoutMs: LOAD_TIMEOUT_MS });
  setOwnIds([...ownIds].filter((x) => x !== id));
}

export function reportTitle(r: Pick<Report, 'kind' | 'species' | 'petName'>) {
  const what = `${r.kind} ${r.species.toLowerCase()}`;
  return r.petName ? `${what}: ${r.petName}` : what;
}
