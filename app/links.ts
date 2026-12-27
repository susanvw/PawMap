import { Alert, Linking } from 'react-native';
import { SUPPORT_EMAIL } from './config';

/** Opens a web page, or shows its address when there's no browser to open it (spec 0016). */
export async function openPage(url: string) {
  try {
    await Linking.openURL(url);
  } catch {
    Alert.alert('Couldn’t open the page', `You can visit ${url} in a browser, or email ${SUPPORT_EMAIL}.`);
  }
}

export async function openAppSettings() {
  try {
    await Linking.openSettings();
  } catch {
    Alert.alert('Couldn’t open Settings', 'Open your phone’s Settings app and look for PawMap there.');
  }
}

/** Call, text or email someone (spec 0014). */
export async function openContact(label: string, url: string) {
  try {
    await Linking.openURL(url);
  } catch {
    Alert.alert(`Can’t ${label.toLowerCase()} from this device`, 'There’s no app set up for that here.');
  }
}
