// Extends app.json with settings that come from the build environment (spec 0010).
//
// GOOGLE_MAPS_ANDROID_API_KEY: the Google Maps key for Android, restricted in Google
// Cloud to the com.svwdesign.pawmap package and the app's signing certificate. Set it
// as an EAS environment variable (eas env:create) so it is never committed. iOS uses
// Apple Maps and needs no key.
module.exports = ({ config }) => ({
  ...config,
  plugins: [
    ...(config.plugins ?? []),
    [
      'react-native-maps',
      { androidGoogleMapsApiKey: process.env.GOOGLE_MAPS_ANDROID_API_KEY },
    ],
  ],
});
