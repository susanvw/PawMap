import * as SecureStore from 'expo-secure-store';

// A random id for this install, used so one device's "report a problem" counts once
// per report (spec 0007). It identifies the install, not the person.
const KEY = 'pawmap.deviceId';
let cached: string | null = null;

export async function getDeviceId(): Promise<string> {
  if (cached) return cached;
  let id = await SecureStore.getItemAsync(KEY);
  if (!id) {
    id = Array.from({ length: 32 }, () => Math.floor(Math.random() * 16).toString(16)).join('');
    await SecureStore.setItemAsync(KEY, id);
  }
  cached = id;
  return id;
}
