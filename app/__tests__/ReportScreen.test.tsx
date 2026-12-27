import { act, fireEvent, render, screen, waitFor } from '@testing-library/react-native';
import * as ImagePicker from 'expo-image-picker';
import * as Location from 'expo-location';
import { Alert, AppState, Linking } from 'react-native';
import { ApiError, apiFetch, apiFetchWithRetry } from '../api';
import { LOCATION_TIMEOUT_MS } from '../location';
import ReportScreen from '../ReportScreen';

jest.mock('../deviceId', () => {
  let n = 0;
  return { randomId: () => `key-${++n}`, getDeviceId: async () => 'device', DeviceIdError: class extends Error {} };
});
jest.mock('../api', () => ({ ...jest.requireActual('../api'), apiFetch: jest.fn(), apiFetchWithRetry: jest.fn() }));

const post = apiFetch as jest.Mock;
const load = apiFetchWithRetry as jest.Mock;
const position = Location.getCurrentPositionAsync as jest.Mock;
const at = (latitude: number, accuracy = 8) => ({ coords: { latitude, longitude: 18, accuracy } });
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
  load.mockResolvedValue({ headers: { get: () => 'false' }, json: async () => [] });
});

async function fillForm() {
  await render(<ReportScreen active onViewMap={() => {}} />);
  await waitFor(() => screen.getByText(/Using your current location/));
  await fireEvent.press(screen.getByText('Or choose a photo from your library'));
  await fireEvent.press(screen.getByLabelText('Dog'));
}
const tapMap = (latitude: number) =>
  fireEvent(screen.getByTestId('map'), 'press', { nativeEvent: { coordinate: { latitude, longitude: 9 } } });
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

    await fireEvent.changeText(screen.getByLabelText('Comment (optional)'), 'Red collar');
    await fireEvent.press(submitButton());
    await waitFor(() => expect(post).toHaveBeenCalledTimes(3));
    expect(keyOf(2)).not.toBe(keyOf(0));
  });

  test('asks for high accuracy, and an uncertain position can be corrected on a map (BUG-007)', async () => {
    position.mockResolvedValue(at(1, 300));
    await render(<ReportScreen active onViewMap={() => {}} />);
    await waitFor(() => screen.getByText(/to about 300 m/));
    expect(position).toHaveBeenCalledWith({ accuracy: Location.Accuracy.High });
    expect(screen.getByTestId('marker').props.coordinate.latitude).toBe(1);

    await fireEvent.press(screen.getByText('Or choose a photo from your library'));
    await fireEvent.press(screen.getByLabelText('Dog'));
    await tapMap(5);
    now += 10 * 60_000; // Too old for GPS, but the finder placed this pin.
    await act(async () => foreground('active'));
    await fireEvent.press(submitButton());
    await waitFor(() => screen.getByText('Thank you!'));
    expect(field(0, 'latitude')).toBe('5');
    expect(position).toHaveBeenCalledTimes(1);
  });

  test('a refresh that turns out uncertain asks to check the pin first (BUG-007)', async () => {
    await fillForm();
    position.mockResolvedValue(at(2, 400));
    now += 10 * 60_000;
    await fireEvent.press(submitButton());
    await waitFor(() => expect(alert).toHaveBeenCalledWith('Please check the pin', expect.any(String)));
    expect(post).not.toHaveBeenCalled();
    expect(screen.getByTestId('marker')).toBeTruthy();
  });

  test('gives up on GPS after a while, and the pin can be placed by hand (BUG-007)', async () => {
    jest.useFakeTimers();
    try {
      position.mockReturnValue(new Promise(() => {}));
      await render(<ReportScreen active onViewMap={() => {}} />);
      await act(async () => {
        await jest.advanceTimersByTimeAsync(LOCATION_TIMEOUT_MS - 100);
      });
      expect(screen.getByText(/Getting your location/)).toBeTruthy();
      await act(async () => {
        await jest.advanceTimersByTimeAsync(200);
      });
    } finally {
      jest.useRealTimers();
    }
    expect(screen.getByText(/couldn’t find your location/)).toBeTruthy();
    expect(screen.getByText('Try again')).toBeTruthy();
    await tapMap(3);
    expect(screen.getByText(/Using the pin you placed/)).toBeTruthy();
  });

  test('without location permission the pin can still be placed', async () => {
    (Location.requestForegroundPermissionsAsync as jest.Mock).mockResolvedValue({ status: 'denied' });
    await render(<ReportScreen active onViewMap={() => {}} />);
    await waitFor(() => screen.getByText('Open Settings'));
    expect(screen.queryByTestId('marker')).toBeNull();
    await tapMap(3);
    expect(screen.getByTestId('marker').props.coordinate.latitude).toBe(3);
  });

  test('a lost pet is not pinned until the owner chooses a place (UX-008)', async () => {
    await fillForm();
    await fireEvent.press(screen.getByLabelText('I lost my pet'));
    expect(screen.queryByTestId('marker')).toBeNull();
    expect(submitButton().props.accessibilityState.disabled).toBe(true);
    expect(screen.getByText(/Still needed: where your pet was last seen/)).toBeTruthy();

    await fireEvent.press(screen.getByText('Use my current location'));
    expect(screen.getByTestId('marker').props.coordinate).toEqual({ latitude: 1, longitude: 18 });
    expect(submitButton().props.accessibilityState.disabled).toBe(false);

    // The other kind of report starts without that pin.
    await fireEvent.press(screen.getByLabelText('I found a pet'));
    await waitFor(() => screen.getByText(/Using your current location/));
    expect(screen.queryByTestId('marker')).toBeNull();
  });

  test('a camera or library that fails says so and offers another way (BUG-008)', async () => {
    await render(<ReportScreen active onViewMap={() => {}} />);
    (ImagePicker.requestCameraPermissionsAsync as jest.Mock).mockResolvedValue({ status: 'granted' });
    (ImagePicker.launchCameraAsync as jest.Mock).mockRejectedValue(new Error('no camera'));
    await fireEvent.press(screen.getByLabelText('Take photo'));
    await waitFor(() => expect(alert).toHaveBeenCalledWith('Couldn’t open the camera', expect.any(String), expect.any(Array)));

    // The alert's button opens the library, which fails too.
    (ImagePicker.launchImageLibraryAsync as jest.Mock).mockRejectedValue(new Error('broken'));
    await act(async () => alert.mock.calls[0][2][1].onPress());
    expect(alert).toHaveBeenLastCalledWith('Couldn’t open that photo', expect.any(String));
  });

  test('a link that cannot open shows its address (BUG-008)', async () => {
    jest.spyOn(Linking, 'openURL').mockRejectedValue(new Error('no browser'));
    await render(<ReportScreen active onViewMap={() => {}} />);
    await fireEvent.press(screen.getByText('Privacy'));
    await waitFor(() => expect(alert).toHaveBeenCalledWith(expect.any(String), expect.stringContaining('/pawmap/privacy/')));
  });

  test('wrong contact details show an error next to the field and are not sent (UX-009)', async () => {
    await fillForm();
    await fireEvent.changeText(screen.getByLabelText('Email'), 'susan@');
    expect(screen.queryByText(/doesn’t look like an email/)).toBeNull(); // Not while typing.
    await fireEvent.press(submitButton());
    await waitFor(() => screen.getByText(/doesn’t look like an email/));
    expect(post).not.toHaveBeenCalled();

    await fireEvent.changeText(screen.getByLabelText(/^Email/), 'susan@example.com');
    await fireEvent.press(submitButton());
    await waitFor(() => screen.getByText('Thank you!'));
    expect(field(0, 'contactEmail')).toBe('susan@example.com');
  });

  test('My reports opens from the confirmation (UX-011)', async () => {
    await fillForm();
    await fireEvent.press(submitButton());
    await waitFor(() => screen.getByRole('header', { name: 'Thank you!' }));
    await fireEvent.press(screen.getByText('My reports'));
    await waitFor(() => screen.getByText(/Reports you post from this phone show up here/));
  });

  test('a blocked poster is told, without Try again making sense of it (SEC-012)', async () => {
    await fillForm();
    post.mockRejectedValue(new ApiError('rejected', 403));
    await fireEvent.press(submitButton());
    await waitFor(() => expect(alert).toHaveBeenCalledWith('You can’t post reports', expect.any(String), [{ text: 'OK' }]));
  });
});
