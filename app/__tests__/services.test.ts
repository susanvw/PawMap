import { ApiError, apiFetch, apiFetchWithRetry } from '../api';
import { boundsQuery, regionBounds } from '../bounds';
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
  const respond = (status: number, body: unknown = {}) => ({ ok: status < 400, status, json: async () => body }) as Response;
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

test('My reports says where each report is (BUG-002)', () => {
  const now = Date.parse('2026-12-24T00:00:00Z');
  const report = (extra: Partial<Report>, days = 1) =>
    ({ kind: 'Found', status: 'Open', createdAt: new Date(now - days * 86_400_000).toISOString(), ...extra }) as Report;
  expect(reportStatus(report({}), now)).toBe('On the map');
  expect(reportStatus(report({}, 31), now)).toBe('No longer on the map');
  expect(reportStatus(report({ kind: 'Lost' }, 31), now)).toBe('On the map');
  expect(reportStatus(report({ status: 'Reunited' }), now)).toBe('Reunited 🎉');
  expect(reportStatus(report({ hidden: true }), now)).toBe('Hidden for review');
});
