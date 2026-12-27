import { act, fireEvent, render, screen, waitFor } from '@testing-library/react-native';
import { Alert } from 'react-native';
import { ApiError, apiFetch, apiFetchWithRetry } from '../api';
import MyReportsScreen from '../MyReportsScreen';
import type { Report } from '../reports';

jest.mock('../deviceId', () => ({ getDeviceId: async () => 'device', DeviceIdError: class extends Error {} }));
jest.mock('../api', () => ({ ...jest.requireActual('../api'), apiFetch: jest.fn(), apiFetchWithRetry: jest.fn() }));

const send = apiFetch as jest.Mock;
const load = apiFetchWithRetry as jest.Mock;
let alert: jest.SpyInstance;

const report = (id: number, petName: string): Report => ({
  id, petName, kind: 'Lost', species: 'Dog', photoUrl: 'https://x/y.jpg', comment: null, latitude: 1, longitude: 1,
  status: 'Open', createdAt: new Date().toISOString(), listed: true,
});
const page = (reports: Report[], more = false) => ({ headers: { get: () => String(more) }, json: async () => reports });
const confirm = () => act(async () => alert.mock.lastCall![2][1].onPress());

beforeEach(() => {
  jest.clearAllMocks();
  alert = jest.spyOn(Alert, 'alert').mockImplementation(() => {});
  load.mockResolvedValue(page([report(1, 'Bella')]));
  send.mockReset().mockResolvedValue({});
});

const open = async () => {
  await render(<MyReportsScreen visible onClose={() => {}} />);
  await waitFor(() => screen.getByText('Lost dog: Bella'));
};

test('marks a report reunited', async () => {
  await open();
  await fireEvent.press(screen.getByText('Mark reunited'));
  await confirm();
  await waitFor(() => screen.getByText(/Reunited 🎉/));
  expect(send).toHaveBeenCalledWith('/found-pets/1', expect.objectContaining({ method: 'PATCH' }), expect.anything());
  expect(screen.queryByText('Mark reunited')).toBeNull();
});

test('deletes a report, and keeps it when that fails', async () => {
  await open();
  send.mockRejectedValueOnce(new ApiError('server', 500));
  await fireEvent.press(screen.getByText('Delete'));
  await confirm();
  expect(alert).toHaveBeenLastCalledWith(expect.any(String), expect.stringContaining('wasn’t deleted'));
  expect(screen.getByText('Lost dog: Bella')).toBeTruthy();

  await fireEvent.press(await screen.findByText('Delete'));
  await confirm();
  await waitFor(() => expect(screen.queryByText('Lost dog: Bella')).toBeNull());
});

test('a failed load can be tried again', async () => {
  load.mockRejectedValueOnce(new ApiError('network'));
  await render(<MyReportsScreen visible onClose={() => {}} />);
  await fireEvent.press(await screen.findByText('Try again'));
  await waitFor(() => screen.getByText('Lost dog: Bella'));
});

test('older reports load on request (UX-013)', async () => {
  load.mockResolvedValueOnce(page([report(9, 'Bella')], true));
  await open();
  load.mockResolvedValueOnce(page([report(3, 'Rex')]));
  await fireEvent.press(screen.getByText('Show more'));
  await waitFor(() => screen.getByText('Lost dog: Rex'));
  expect(load.mock.lastCall![0]).toBe('/my-reports?before=9');
  expect(screen.getByText('Lost dog: Bella')).toBeTruthy();
  expect(screen.queryByText('Show more')).toBeNull();
});

test('hidden posters can be shown again (SEC-012)', async () => {
  await open();
  await fireEvent.press(screen.getByText('Show hidden posters again'));
  await waitFor(() => expect(alert).toHaveBeenCalledWith('Done', expect.any(String)));
  expect(send).toHaveBeenCalledWith('/hidden-posters', expect.objectContaining({ method: 'DELETE' }), expect.anything());
});
