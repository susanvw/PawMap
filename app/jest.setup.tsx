// Stand-ins for the native modules, shared by all tests.
jest.mock('react-native-safe-area-context', () => require('react-native-safe-area-context/jest/mock').default);

jest.mock('react-native-maps', () => {
  const React = require('react');
  const { View } = require('react-native');
  const animateToRegion = jest.fn();
  const MapView = (props: { ref?: unknown }) => {
    const { ref, ...rest } = props;
    React.useImperativeHandle(ref, () => ({ animateToRegion }));
    return <View testID="map" {...rest} />;
  };
  return { __esModule: true, default: MapView, animateToRegion, Marker: (props: object) => <View testID="marker" {...props} /> };
});

jest.mock('expo-location', () => ({
  Accuracy: { High: 4 },
  requestForegroundPermissionsAsync: jest.fn(),
  getForegroundPermissionsAsync: jest.fn(),
  getCurrentPositionAsync: jest.fn(),
  getLastKnownPositionAsync: jest.fn(),
}));

jest.mock('expo-image-picker', () => ({
  UIImagePickerPreferredAssetRepresentationMode: { Compatible: 'compatible' },
  requestCameraPermissionsAsync: jest.fn(),
  launchCameraAsync: jest.fn(),
  launchImageLibraryAsync: jest.fn(),
}));
