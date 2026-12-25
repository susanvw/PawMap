import { uuid } from 'expo-modules-core';
import * as SecureStore from 'expo-secure-store';

// A random id for this install. It counts one device's "report a problem" once per report
// (spec 0007) and is the key to managing its own reports (spec 0013), so it has to be
// unguessable. It identifies the install, not the person.
const KEY = 'pawmap.deviceId';
let pending: Promise<string> | null = null;

/** The phone's secure storage couldn't be read or written. */
export class DeviceIdError extends Error {}

/** 32 random hex characters from the phone's secure random generator (spec 0015). */
export function randomId(): string {
  return uuid.v4().replace(/-/g, '').toLowerCase();
}

export function getDeviceId(): Promise<string> {
  // Callers at startup share one lookup, so they can't each create a different id.
  pending ??= readOrCreate().catch((error) => {
    pending = null;
    throw new DeviceIdError(String(error));
  });
  return pending;
}

async function readOrCreate(): Promise<string> {
  const saved = await SecureStore.getItemAsync(KEY);
  if (saved) return saved;
  const id = randomId();
  await SecureStore.setItemAsync(KEY, id);
  return id;
}
