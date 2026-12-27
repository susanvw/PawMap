import { ApiError, apiFetch, apiFetchWithRetry } from '../api';
import { boundsQuery, regionBounds } from '../bounds';
import { photoUri } from '../config';
import { emailError, phoneError } from '../contact';
import { DeviceIdError } from '../deviceId';
import { describeError } from '../errors';
import { reportStatus } from '../MyReportsScreen';
import type { Report } from '../reports';

jest.mock('expo-modules-core', () => {
  let n = 0;
  return {
    ...jest.requireActual('expo-modules-core'),
    uuid: { v4: () => `${String(++n).padStart(8, '0')}-AAAA-4AAA-8AAA-AAAAAAAAAAAA` },
  };
});
jest.mock('expo-secure-store', () => ({ getItemAsync: jest.fn(), setItemAsync: jest.fn() }));

const region = (longitude: number, longitudeDelta: number) => ({ latitude: 0, latitudeDelta: 10, longitude, longitudeDelta });

describe('map bounds (BUG-006)', () => {
  test('an ordinary area is unchanged', () => {
    expect(regionBounds(region(20, 10))).toEqual({ minLat: -5, maxLat: 5, minLng: 15, maxLng: 25 });
  });
  test('an area across the 180° meridian wraps, from either side', () => {
    expect(regionBounds(region(180, 20))).toMatchObject({ minLng: 170, maxLng: -170 });
    expect(regionBounds(region(-175, 20))).toMatchObject({ minLng: 175, maxLng: -165 });
  });
  test('the whole world and the poles stay in range', () => {
    expect(regionBounds({ latitude: 80, latitudeDelta: 60, longitude: 90, longitudeDelta: 360 })).toEqual({
      minLat: 50, maxLat: 90, minLng: -180, maxLng: 180,
    });
    expect(boundsQuery(regionBounds(region(20, 10)))).toBe('minLat=-5.00000&maxLat=5.00000&minLng=15.00000&maxLng=25.00000');
  });
});

describe('error messages (UX-002)', () => {
  test('describe what the user was doing', () => {
    const limited = new ApiError('rateLimited', 429);
    expect(describeError(limited, 'report').body).toMatch(/sent several reports/);
    expect(describeError(limited, 'flag').body).toMatch(/reported several problems/);
    expect(describeError(new ApiError('rejected', 404), 'delete').title).toBe('Couldn’t delete the report');
    expect(describeError(new ApiError('rejected', 400, ['Too big.']), 'report').body).toBe('Too big.');
    expect(describeError(new DeviceIdError(), 'load').title).toBe('Secure storage unavailable');
    expect(describeError(new ApiError('network'), 'load').title).toBe('Couldn’t connect');
  });
});

describe('api client (spec 0005)', () => {
  const respond = (status: number, body: unknown = {}) => ({ ok: status < 400, status, text: async () => JSON.stringify(body) }) as Response;
  const options = { timeoutMs: 1000 };

  test.each([[400, 'rejected'], [404, 'rejected'], [429, 'rateLimited'], [500, 'server']])('%i is %s', async (status, kind) => {
    globalThis.fetch = jest.fn().mockResolvedValue(respond(status, { errors: { photo: ['Bad photo'] } }));
    await expect(apiFetch('/x', {}, options)).rejects.toMatchObject({ kind, status });
  });
  test('loading retries once after a network failure, but not after an error response', async () => {
    globalThis.fetch = jest.fn().mockRejectedValueOnce(new Error('offline')).mockResolvedValueOnce(respond(200));
    await expect(apiFetchWithRetry('/x', {}, options)).resolves.toBeTruthy();
    globalThis.fetch = jest.fn().mockResolvedValue(respond(500));
    await expect(apiFetchWithRetry('/x', {}, options)).rejects.toMatchObject({ kind: 'server' });
    expect(globalThis.fetch).toHaveBeenCalledTimes(1);
  });
  test('the timeout covers a reply that stalls after its headers (BUG-010)', async () => {
    globalThis.fetch = jest.fn(async (_url, init) => ({
      ok: true,
      status: 200,
      text: () => new Promise((_, reject) => init!.signal!.addEventListener('abort', () => reject(new Error('aborted')))),
    })) as never;
    await expect(apiFetch('/x', {}, { timeoutMs: 30 })).rejects.toMatchObject({ kind: 'network' });
  });
  test('a cancelled request stops, and is not tried again (BUG-010)', async () => {
    globalThis.fetch = jest.fn(
      (_url, init) => new Promise((_, reject) => init!.signal!.addEventListener('abort', () => reject(new Error('aborted')))),
    ) as never;
    const caller = new AbortController();
    const result = expect(apiFetchWithRetry('/x', {}, { ...options, signal: caller.signal })).rejects.toMatchObject({ kind: 'cancelled' });
    caller.abort();
    await result;
    expect(globalThis.fetch).toHaveBeenCalledTimes(1);
  });
  test('a reply that is not JSON is a server problem', async () => {
    globalThis.fetch = jest.fn().mockResolvedValue({ ok: true, status: 200, text: async () => '<html>' });
    const response = await apiFetch('/x', {}, options);
    await expect(response.json()).rejects.toMatchObject({ kind: 'server' });
  });
});

describe('device id (SEC-006)', () => {
  const load = () => {
    let module!: typeof import('../deviceId');
    let store!: { getItemAsync: jest.Mock; setItemAsync: jest.Mock };
    jest.isolateModules(() => {
      store = require('expo-secure-store');
      module = require('../deviceId');
    });
    return { module, store };
  };
  test('uses the secure generator, never Math.random, and callers at once share one id', async () => {
    const random = jest.spyOn(Math, 'random');
    const { module, store } = load();
    store.getItemAsync.mockResolvedValue(null);
    const [a, b] = await Promise.all([module.getDeviceId(), module.getDeviceId()]);
    expect(a).toMatch(/^[0-9a-f]{32}$/);
    expect(b).toBe(a);
    expect(store.setItemAsync).toHaveBeenCalledTimes(1);
    expect(random).not.toHaveBeenCalled();
    random.mockRestore();
  });
  test('keeps an existing id, and can try again after a failure', async () => {
    const { module, store } = load();
    store.getItemAsync.mockRejectedValueOnce(new Error('locked')).mockResolvedValue('existing');
    await expect(module.getDeviceId()).rejects.toBeInstanceOf(module.DeviceIdError);
    await expect(module.getDeviceId()).resolves.toBe('existing');
  });
});

test('My reports says where each report is (BUG-002, ARCH-003)', () => {
  const report = (extra: Partial<Report>) => ({ kind: 'Found', status: 'Open', listed: true, ...extra }) as Report;
  expect(reportStatus(report({}))).toBe('On the map');
  expect(reportStatus(report({ listed: false }))).toBe('No longer on the map');
  expect(reportStatus(report({ status: 'Reunited', listed: false }))).toBe('Reunited 🎉');
  expect(reportStatus(report({ hidden: true, listed: false }))).toBe('Hidden for review');
});

describe('contact details follow the API rules (UX-009)', () => {
  test.each(['', '  ', '+27 (0)82 555-1234', '1234567'])('phone %p is fine', (v) => expect(phoneError(v)).toBeNull());
  test.each(['12345', '082 555 1234 ext', '1'.repeat(21), '+27 (0) 21 - 555 - 01 00 - - - - 1'])('phone %p is not', (v) =>
    expect(phoneError(v)).toBeTruthy());
  test.each(['', ' a@b.co '])('email %p is fine', (v) => expect(emailError(v)).toBeNull());
  test.each(['a@b', 'a b@c.co', 'a@@b.co', `${'a'.repeat(250)}@b.co`])('email %p is not', (v) => expect(emailError(v)).toBeTruthy());
});

test('photos ask Cloudinary for a size; others are left alone (PERF-001)', () => {
  const stored = 'https://res.cloudinary.com/demo/image/upload/v1/pawmap/found-pets/x.jpg';
  expect(photoUri(stored)).toBe(stored);
  expect(photoUri(stored, 'thumb')).toBe(
    'https://res.cloudinary.com/demo/image/upload/c_fill,w_216,h_216,q_auto/v1/pawmap/found-pets/x.jpg',
  );
  expect(photoUri('https://photos.example/x.jpg', 'thumb')).toBe('https://photos.example/x.jpg');
  expect(photoUri('/photos/x.jpg', 'thumb')).toMatch(/^http.*:\d+\/photos\/x\.jpg$/);
});
