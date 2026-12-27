import { act, fireEvent, render, screen, waitFor } from '@testing-library/react-native';
import * as Location from 'expo-location';
import { Alert, Linking } from 'react-native';
import { ApiError, apiFetch, apiFetchWithRetry } from '../api';
import MapScreen from '../MapScreen';
import { deleteReport, type Report } from '../reports';

jest.mock('../deviceId', () => ({ getDeviceId: async () => 'device', DeviceIdError: class extends Error {} }));
jest.mock('../api', () => ({ ...jest.requireActual('../api'), apiFetch: jest.fn(), apiFetchWithRetry: jest.fn() }));

const send = apiFetch as jest.Mock;
const load = apiFetchWithRetry as jest.Mock;
const { animateToRegion } = jest.requireMock('react-native-maps') as { animateToRegion: jest.Mock };
const lastKnown = Location.getLastKnownPositionAsync as jest.Mock;

const report = (id: number, extra: Partial<Report> = {}): Report => ({
  id, kind: 'Found', species: 'Dog', photoUrl: 'https://x/y.jpg', comment: null, latitude: 1, longitude: 1,
  status: 'Open', createdAt: new Date().toISOString(), hasContact: false, ...extra,
});

let listed: Report[];
let mine: Report[];
let single: () => Promise<Report>;
let alert: jest.SpyInstance;
const listCalls = () => load.mock.calls.filter(([path]) => path.startsWith('/found-pets?'));

beforeEach(() => {
  jest.clearAllMocks();
  alert = jest.spyOn(Alert, 'alert').mockImplementation(() => {});
  listed = [report(1, { kind: 'Lost', petName: 'Bella' }), report(2)];
  mine = [];
  single = async () => report(2);
  load.mockImplementation(async (path: string) => {
    const body = path.startsWith('/my-reports') ? mine : path.startsWith('/found-pets?') ? listed : await single();
    return { headers: { get: () => 'false' }, json: async () => body };
  });
  send.mockResolvedValue({ json: async () => ({}) });
  (Location.getForegroundPermissionsAsync as jest.Mock).mockResolvedValue({ status: 'denied' });
  (Location.requestForegroundPermissionsAsync as jest.Mock).mockResolvedValue({ status: 'denied' });
  lastKnown.mockResolvedValue(null);
});

async function openMap() {
  await render(<MapScreen active />);
  await act(async () => screen.getByTestId('map').props.onMapReady());
}
const openPin = async (index: number) => act(async () => screen.getAllByTestId('marker')[index].props.onPress());

test('pins differ by image, and a report deleted in My reports disappears (UX-001, UX-005)', async () => {
  mine = [report(1)];
  await openMap();
  await waitFor(() => expect(screen.getAllByTestId('marker')).toHaveLength(2));
  const [lost, found] = screen.getAllByTestId('marker');
  expect(lost.props.image).not.toEqual(found.props.image);

  await act(async () => deleteReport(1));
  expect(screen.getAllByTestId('marker')).toHaveLength(1);
});

describe('loading', () => {
  test.each([
    ['network', undefined, /Check your connection/],
    ['server', 500, /PawMap had a problem/],
    ['rateLimited', 429, /a lot of requests/],
  ] as const)('a first load that fails with %s says why (UX-007)', async (kind, status, message) => {
    load.mockRejectedValue(new ApiError(kind, status));
    await openMap();
    await waitFor(() => screen.getByText(message));
    expect(screen.queryByLabelText('Show my location')).toBeNull();

    load.mockResolvedValue({ headers: { get: () => 'false' }, json: async () => listed });
    await fireEvent.press(screen.getByText('Retry'));
    await waitFor(() => expect(screen.getAllByTestId('marker')).toHaveLength(2));
  });

  test('a filter reloads the area, and cancels the request before it (BUG-010)', async () => {
    await openMap();
    await waitFor(() => screen.getAllByTestId('marker'));
    load.mockImplementation(() => new Promise(() => {}));
    await fireEvent.press(screen.getByText('Lost'));
    await waitFor(() => expect(listCalls()).toHaveLength(2));
    expect(listCalls()[1][0]).toMatch(/&kind=Lost$/);
    await fireEvent.press(screen.getByText('Cats'));
    await waitFor(() => expect(listCalls()).toHaveLength(3));
    expect(listCalls()[2][0]).toMatch(/&kind=Lost&species=Cat$/);
    expect(listCalls()[1][2].signal.aborted).toBe(true);
    expect(listCalls()[2][2].signal.aborted).toBe(false);
  });
});

describe('My location (UX-007)', () => {
  test('offers Settings when permission is refused', async () => {
    await openMap();
    const settings = jest.spyOn(Linking, 'openSettings').mockResolvedValue();
    await fireEvent.press(await screen.findByLabelText('Show my location'));
    await waitFor(() => expect(alert).toHaveBeenCalledWith('Location access is off', expect.any(String), expect.any(Array)));
    await act(async () => alert.mock.calls[0][2][1].onPress());
    expect(settings).toHaveBeenCalled();
  });

  test('says so when there is no position, and never uses an old one', async () => {
    await openMap();
    (Location.getForegroundPermissionsAsync as jest.Mock).mockResolvedValue({ status: 'granted' });
    (Location.getCurrentPositionAsync as jest.Mock).mockRejectedValue(new Error('no fix'));
    await fireEvent.press(await screen.findByLabelText('Show my location'));
    await waitFor(() => expect(alert).toHaveBeenCalledWith('Couldn’t find your location', expect.any(String)));
    expect(lastKnown.mock.calls[0][0].maxAge).toBeLessThanOrEqual(60_000);
  });
});

describe('details', () => {
  test('contact details are loaded when a report is opened, and a failure can be retried (SEC-008)', async () => {
    listed = [report(2, { hasContact: true })];
    single = async () => {
      throw new ApiError('network');
    };
    const open = jest.spyOn(Linking, 'openURL').mockResolvedValue(true);
    await openMap();
    await waitFor(() => screen.getByTestId('marker'));
    await openPin(0);
    await waitFor(() => screen.getByText(/Couldn’t load the contact details/));

    single = async () => report(2, { contactPhone: '+27 82 555-1234', contactEmail: 'a@b.co' });
    await fireEvent.press(screen.getByText('Try again'));
    await fireEvent.press(await screen.findByText('Call'));
    expect(open).toHaveBeenCalledWith('tel:+27825551234');

    open.mockRejectedValue(new Error('no app'));
    await fireEvent.press(screen.getByText('Email'));
    await waitFor(() => expect(alert).toHaveBeenCalledWith('Can’t email from this device', expect.any(String)));
  });

  test('a report without contact details says so without asking the server', async () => {
    await openMap();
    await waitFor(() => screen.getAllByTestId('marker'));
    await openPin(1);
    expect(screen.getByText(/No contact details/)).toBeTruthy();
    expect(load.mock.calls.filter(([path]) => path === '/found-pets/2')).toHaveLength(0);
  });

  test('flagging a report, first failing', async () => {
    await openMap();
    await waitFor(() => screen.getAllByTestId('marker'));
    await openPin(1);
    send.mockRejectedValueOnce(new ApiError('server', 500));
    await fireEvent.press(screen.getByText('Report a problem'));
    await fireEvent.press(screen.getByText('Spam or fake'));
    await waitFor(() => screen.getByText(/had a problem sending this/));
    await fireEvent.press(screen.getByText('Spam or fake'));
    await waitFor(() => screen.getByText(/Thanks for letting us know/));
    expect(send).toHaveBeenLastCalledWith('/found-pets/2/flags', expect.objectContaining({ method: 'POST' }), expect.anything());
  });

  test('hiding a poster closes the report and reloads the map (SEC-012)', async () => {
    await openMap();
    await waitFor(() => screen.getAllByTestId('marker'));
    await openPin(1);
    await fireEvent.press(screen.getByText('Hide this poster’s reports'));
    const confirm = alert.mock.calls[0][2][1].onPress;

    send.mockRejectedValueOnce(new ApiError('network'));
    await act(async () => confirm());
    expect(alert).toHaveBeenLastCalledWith('Couldn’t connect', expect.any(String));
    expect(screen.getByText('Report a problem')).toBeTruthy();

    listed = [report(1)];
    const before = listCalls().length;
    await act(async () => confirm());
    expect(send).toHaveBeenLastCalledWith('/found-pets/2/hide-poster', expect.anything(), expect.anything());
    expect(screen.queryByText('Report a problem')).toBeNull();
    expect(listCalls().length).toBe(before + 1);
    expect(listCalls()[0][1].headers['X-Device-Id']).toBe('device');
    expect(screen.getAllByTestId('marker')).toHaveLength(1);
  });
});

describe('list (UX-010)', () => {
  test('shows the same reports, and opens their details without the map', async () => {
    await openMap();
    await waitFor(() => screen.getAllByTestId('marker'));
    await fireEvent.press(screen.getByText('List'));
    expect(screen.queryByTestId('marker')).toBeNull(); // Hidden from screen readers.
    await fireEvent.press(screen.getByLabelText(/^Lost dog: Bella\. Reported just now/));
    expect(screen.getByText('Report a problem')).toBeTruthy();
  });

  test('an empty list can look further away', async () => {
    listed = [];
    await openMap();
    await fireEvent.press(await screen.findByText('List'));
    expect(screen.getByText('No matching pets reported here recently.')).toBeTruthy();
    expect(screen.queryByText('Search a wider area')).toBeNull(); // Already the whole world.

    const near = { latitude: 1, longitude: 2, latitudeDelta: 0.05, longitudeDelta: 0.05 };
    await act(async () => screen.getByTestId('map', { includeHiddenElements: true }).props.onRegionChangeComplete(near));
    await fireEvent.press(screen.getByText('Search a wider area'));
    await waitFor(() =>
      expect(animateToRegion).toHaveBeenLastCalledWith({ ...near, latitudeDelta: 0.2, longitudeDelta: 0.2 }, expect.any(Number)),
    );
  });
});
