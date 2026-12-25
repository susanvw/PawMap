import { act, fireEvent, render, screen, waitFor } from '@testing-library/react-native';
import * as ImagePicker from 'expo-image-picker';
import * as Location from 'expo-location';
import { Alert, AppState } from 'react-native';
import { ApiError, apiFetch, apiFetchWithRetry } from '../api';
import MapScreen from '../MapScreen';
import { deleteReport } from '../reports';
import ReportScreen from '../ReportScreen';

jest.mock('react-native-safe-area-context', () => require('react-native-safe-area-context/jest/mock').default);
jest.mock('react-native-maps', () => {
  const React = require('react');
  const { View } = require('react-native');
  const MapView = React.forwardRef((props: object, ref: unknown) => {
    React.useImperativeHandle(ref, () => ({ animateToRegion: jest.fn() }));
    return <View testID="map" {...props} />;
  });
  return { __esModule: true, default: MapView, Marker: (props: object) => <View testID="marker" {...props} /> };
});
jest.mock('expo-location', () => ({
  requestForegroundPermissionsAsync: jest.fn(),
  getForegroundPermissionsAsync: jest.fn(),
  getCurrentPositionAsync: jest.fn(),
  getLastKnownPositionAsync: jest.fn(),
}));
jest.mock('expo-image-picker', () => ({ launchImageLibraryAsync: jest.fn() }));
jest.mock('../deviceId', () => {
  let n = 0;
  return { randomId: () => `key-${++n}`, getDeviceId: async () => 'device', DeviceIdError: class extends Error {} };
});
jest.mock('../api', () => ({ ...jest.requireActual('../api'), apiFetch: jest.fn(), apiFetchWithRetry: jest.fn() }));

const post = apiFetch as jest.Mock;
const load = apiFetchWithRetry as jest.Mock;
const position = Location.getCurrentPositionAsync as jest.Mock;
const at = (latitude: number) => ({ coords: { latitude, longitude: 18 } });
const field = (call: number, name: string) => (post.mock.calls[call][1].body as unknown as { get(name: string): unknown }).get(name);
const keyOf = (call: number) => post.mock.calls[call][1].headers['Idempotency-Key'];

let now = 1_800_000_000_000;
let foreground: (state: string) => void;
let alert: jest.SpyInstance;

beforeEach(() => {
  jest.clearAllMocks();
  jest.spyOn(Date, 'now').mockImplementation(() => now);
  alert = jest.spyOn(Alert, 'alert').mockImplementation(() => {});
  jest.spyOn(AppState, 'addEventListener').mockImplementation((_, listener) => {
    foreground = listener as (state: string) => void;
    return { remove: jest.fn() } as never;
  });
  (Location.requestForegroundPermissionsAsync as jest.Mock).mockResolvedValue({ status: 'granted' });
  (Location.getForegroundPermissionsAsync as jest.Mock).mockResolvedValue({ status: 'denied' });
  (ImagePicker.launchImageLibraryAsync as jest.Mock).mockResolvedValue({ canceled: false, assets: [{ uri: 'file://pet.jpg' }] });
  position.mockResolvedValue(at(1));
  post.mockResolvedValue({ json: async () => ({ id: 7 }) });
});

async function fillForm() {
  await render(<ReportScreen active onViewMap={() => {}} />);
  await waitFor(() => screen.getByText(/Using your current location/));
  await fireEvent.press(screen.getByText('Or choose a photo from your library'));
  await fireEvent.press(screen.getByLabelText('Dog'));
}
const submitButton = () => screen.getByLabelText('Submit report');

describe('report form', () => {
  test('sends the current position, not one from earlier (BUG-001)', async () => {
    await fillForm();
    position.mockResolvedValue(at(2));
    now += 10 * 60_000;
    await fireEvent.press(submitButton());
    await waitFor(() => screen.getByText('Thank you!'));
    expect(field(0, 'latitude')).toBe('2');
  });

  test('refreshes an old position when the app comes back (BUG-001)', async () => {
    await fillForm();
    expect(position).toHaveBeenCalledTimes(1);
    await act(async () => foreground('active'));
    expect(position).toHaveBeenCalledTimes(1); // still fresh
    now += 2 * 60_000;
    await act(async () => foreground('active'));
    expect(position).toHaveBeenCalledTimes(2);
  });

  test('does not send a found report when the position cannot be refreshed (BUG-001)', async () => {
    await fillForm();
    position.mockRejectedValue(new Error('no fix'));
    now += 10 * 60_000;
    await fireEvent.press(submitButton());
    await waitFor(() => expect(alert).toHaveBeenCalled());
    expect(post).not.toHaveBeenCalled();
  });

  test('never moves a lost-pet pin the owner placed (BUG-001)', async () => {
    await fillForm();
    await fireEvent.press(screen.getByLabelText('I lost my pet'));
    await fireEvent(screen.getByTestId('map'), 'press', { nativeEvent: { coordinate: { latitude: 9, longitude: 9 } } });
    now += 10 * 60_000;
    await act(async () => foreground('active'));
    await fireEvent.press(submitButton());
    await waitFor(() => screen.getByText('Thank you!'));
    expect(field(0, 'latitude')).toBe('9');
  });

  test('two quick taps send one report (BUG-005)', async () => {
    await fillForm();
    const press = submitButton().props.onClick ?? submitButton().props.onPress;
    await act(async () => {
      press({ stopPropagation() {}, preventDefault() {} });
      press({ stopPropagation() {}, preventDefault() {} });
    });
    await waitFor(() => screen.getByText('Thank you!'));
    expect(post).toHaveBeenCalledTimes(1);
  });

  test('Try again reuses the key; an edited report gets a new one (BUG-005)', async () => {
    await fillForm();
    post.mockRejectedValue(new ApiError('network'));
    await fireEvent.press(submitButton());
    await waitFor(() => expect(alert).toHaveBeenCalledTimes(1));
    await act(async () => alert.mock.calls[0][2][1].onPress());
    await waitFor(() => expect(alert).toHaveBeenCalledTimes(2));
    expect(keyOf(1)).toBe(keyOf(0));

    await fireEvent.changeText(screen.getByLabelText('Comment, optional'), 'Red collar');
    await fireEvent.press(submitButton());
    await waitFor(() => expect(post).toHaveBeenCalledTimes(3));
    expect(keyOf(2)).not.toBe(keyOf(0));
  });
});

describe('map', () => {
  const report = (id: number, kind: string) => ({
    id, kind, species: 'Dog', photoUrl: 'https://x/y.jpg', comment: null, latitude: 1, longitude: 1,
    status: 'Open', createdAt: new Date(now).toISOString(),
  });

  test('pins differ by image, and a report deleted in My reports disappears (UX-001, UX-005)', async () => {
    load.mockImplementation(async (path: string) => ({
      headers: { get: () => 'false' },
      json: async () => (path === '/my-reports' ? [report(1, 'Lost')] : [report(1, 'Lost'), report(2, 'Found')]),
    }));
    await render(<MapScreen active />);
    await act(async () => screen.getByTestId('map').props.onMapReady());
    await waitFor(() => expect(screen.getAllByTestId('marker')).toHaveLength(2));
    const [lost, found] = screen.getAllByTestId('marker');
    expect(lost.props.image).not.toEqual(found.props.image);

    await act(async () => deleteReport(1));
    expect(screen.getAllByTestId('marker')).toHaveLength(1);
  });
});
