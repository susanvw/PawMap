import { useCallback, useEffect, useRef, useState } from 'react';
import {
  ActivityIndicator,
  Alert,
  AppState,
  Image,
  KeyboardAvoidingView,
  Linking,
  Platform,
  Pressable,
  ScrollView,
  StyleSheet,
  Text,
  TextInput,
  View,
} from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import * as ImagePicker from 'expo-image-picker';
import * as Location from 'expo-location';
import MapView, { Marker } from 'react-native-maps';
import { useAnnounce } from './announce';
import { ApiError, apiFetch, UPLOAD_TIMEOUT_MS } from './api';
import { PRIVACY_URL, SUPPORT_URL } from './config';
import { randomId } from './deviceId';
import { describeError } from './errors';
import MyReportsScreen from './MyReportsScreen';
import { deviceHeaders, rememberOwnReport, type Report, type ReportKind, type Species } from './reports';
import { colors, MIN_TOUCH } from './theme';

type Coordinates = { latitude: number; longitude: number };
type LocationState = 'loading' | 'ready' | 'denied' | 'error';

const SPECIES_OPTIONS: Species[] = ['Dog', 'Cat', 'Other'];
const KIND_OPTIONS: { key: ReportKind; label: string }[] = [
  { key: 'Found', label: 'I found a pet' },
  { key: 'Lost', label: 'I lost my pet' },
];
// Where the lost-pet pin starts when there's no GPS fix: South Africa.
const FALLBACK_REGION = { latitude: -29, longitude: 24, latitudeDelta: 12, longitudeDelta: 12 };
const PIN_DELTA = 0.01;
const LOCATION_MESSAGES: Record<LocationState, string> = {
  loading: 'Getting your location…',
  ready: 'Using your current location',
  denied: 'Location access is needed so we can pin where the pet was found.',
  error: 'We couldn’t find your location.',
};
// A found pet is pinned where the finder is now, so an older position is read again (spec 0015).
const MAX_LOCATION_AGE_MS = 60_000;

export default function ReportScreen({ active, onViewMap }: { active: boolean; onViewMap: () => void }) {
  const insets = useSafeAreaInsets();
  const [kind, setKind] = useState<ReportKind>('Found');
  const [photoUri, setPhotoUri] = useState<string | null>(null);
  const [petName, setPetName] = useState('');
  const [contactPhone, setContactPhone] = useState('');
  const [contactEmail, setContactEmail] = useState('');
  const [showMyReports, setShowMyReports] = useState(false);
  const [species, setSpecies] = useState<Species | null>(null);
  const [comment, setComment] = useState('');
  const [location, setLocation] = useState<Coordinates | null>(null);
  const [locationState, setLocationState] = useState<LocationState>('loading');
  const [submitting, setSubmitting] = useState(false);
  const [slow, setSlow] = useState(false);
  const [submitted, setSubmitted] = useState(false);

  // Set straight away, unlike state, so a quick second tap can't send the report twice (spec 0015).
  const sending = useRef(false);
  const locationRequest = useRef(0);
  const locatedAt = useRef(0);
  // One key per version of the report: resending it can't create a duplicate (spec 0015).
  const submission = useRef({ content: '', key: '' });

  /** Reads the GPS position into the form. Returns it, or null when there isn't one. */
  const captureLocation = useCallback(async (): Promise<Coordinates | null> => {
    const id = ++locationRequest.current;
    setLocation(null);
    setLocationState('loading');
    try {
      const { status } = await Location.requestForegroundPermissionsAsync();
      if (id !== locationRequest.current) return null;
      if (status !== 'granted') {
        setLocationState('denied');
        return null;
      }
      const position = await Location.getCurrentPositionAsync();
      if (id !== locationRequest.current) return null; // A newer reading is on its way.
      const here = { latitude: position.coords.latitude, longitude: position.coords.longitude };
      locatedAt.current = Date.now();
      // A lost-pet pin the owner already placed wins over a late GPS fix.
      setLocation((current) => current ?? here);
      setLocationState('ready');
      return here;
    } catch {
      if (id === locationRequest.current) setLocationState('error');
      return null;
    }
  }, []);

  useEffect(() => {
    captureLocation();
  }, [captureLocation]);

  // Coming back to the form, from the map or from another app, refreshes an old position.
  const refreshIfStale = useRef(() => {});
  refreshIfStale.current = () => {
    const stale = locationState === 'ready' && Date.now() - locatedAt.current > MAX_LOCATION_AGE_MS;
    if (active && kind === 'Found' && !submitted && !sending.current && stale) captureLocation();
  };
  useEffect(() => {
    if (active) refreshIfStale.current();
  }, [active]);
  useEffect(() => {
    const subscription = AppState.addEventListener('change', (state) => {
      if (state === 'active') refreshIfStale.current();
    });
    return () => subscription.remove();
  }, []);

  async function takePhoto() {
    const { status } = await ImagePicker.requestCameraPermissionsAsync();
    if (status !== 'granted') {
      Alert.alert(
        'Camera access needed',
        'PawMap needs the camera to photograph the pet. You can turn it on in Settings, or choose a photo instead.',
        [
          { text: 'Not now', style: 'cancel' },
          { text: 'Open Settings', onPress: () => Linking.openSettings() },
        ],
      );
      return;
    }
    const result = await ImagePicker.launchCameraAsync({ quality: 0.5 });
    if (!result.canceled) {
      setPhotoUri(result.assets[0].uri);
    }
  }

  // Photo library (spec 0012). The system picker needs no permission prompt on recent iOS and Android.
  async function choosePhoto() {
    const result = await ImagePicker.launchImageLibraryAsync({ mediaTypes: ['images'], quality: 0.5 });
    if (!result.canceled) {
      setPhotoUri(result.assets[0].uri);
    }
  }

  function chooseKind(next: ReportKind) {
    if (next === kind) return;
    setKind(next);
    // A found report is pinned where the finder is now, not where a lost-pet pin was dragged.
    if (next === 'Found') captureLocation();
  }

  async function submit() {
    if (!photoUri || !species || !location || sending.current) return;

    sending.current = true;
    setSubmitting(true);
    setSlow(false);
    try {
      let position: Coordinates | null = location;
      if (kind === 'Found' && Date.now() - locatedAt.current > MAX_LOCATION_AGE_MS) {
        position = await captureLocation();
        if (!position) {
          Alert.alert(
            'Couldn’t update your location',
            'PawMap needs your current location to pin where the pet was found. Please try again.',
          );
          return;
        }
      }

      // Not the position: it can change slightly between two attempts at the same report.
      const content = JSON.stringify([
        kind, species, petName, contactPhone, contactEmail, comment, photoUri, kind === 'Lost' && location,
      ]);
      if (submission.current.content !== content) submission.current = { content, key: randomId() };

      const formData = new FormData();
      formData.append('kind', kind);
      formData.append('species', species);
      if (petName.trim()) formData.append('petName', petName.trim());
      if (contactPhone.trim()) formData.append('contactPhone', contactPhone.trim());
      if (contactEmail.trim()) formData.append('contactEmail', contactEmail.trim());
      formData.append('latitude', String(position.latitude));
      formData.append('longitude', String(position.longitude));
      if (comment.trim()) {
        formData.append('comment', comment.trim());
      }
      formData.append('photo', {
        uri: photoUri,
        name: 'photo.jpg',
        type: 'image/jpeg',
      } as unknown as Blob);

      // Never retried automatically (spec 0005). The key stops "Try again" creating a duplicate.
      const response = await apiFetch(
        '/found-pets',
        { method: 'POST', body: formData, headers: { ...(await deviceHeaders()), 'Idempotency-Key': submission.current.key } },
        { timeoutMs: UPLOAD_TIMEOUT_MS, onSlow: () => setSlow(true) },
      );
      try {
        const created: Report = await response.json();
        rememberOwnReport(created.id);
      } catch {
        // The report was saved; My reports will pick it up next time.
      }

      submission.current = { content: '', key: '' };
      setSubmitted(true);
    } catch (error) {
      // The form keeps everything, so "Try again" resends the same report.
      const { title, body } = describeError(error, 'report');
      const rejected = error instanceof ApiError && error.kind === 'rejected';
      Alert.alert(
        title,
        body,
        rejected
          ? [{ text: 'OK' }]
          : [
              { text: 'Cancel', style: 'cancel' },
              { text: 'Try again', onPress: submit },
            ],
      );
    } finally {
      sending.current = false;
      setSubmitting(false);
      setSlow(false);
    }
  }

  function reportAnother() {
    setPhotoUri(null);
    setSpecies(null);
    setComment('');
    setPetName('');
    // Contact details are kept: the same person usually posts again.
    setSubmitted(false);
    captureLocation();
  }

  const canSubmit = photoUri !== null && species !== null && location !== null && !submitting;

  const missing: string[] = [];
  if (!photoUri) missing.push('a photo');
  if (!species) missing.push('the species');
  if (location) {
    // ok
  } else if (kind === 'Lost') missing.push('where your pet was last seen (tap the map)');
  else if (locationState === 'loading') missing.push('your location (still locating…)');
  else missing.push('your location');

  const lost = kind === 'Lost';

  useAnnounce(
    submitted
      ? 'Thank you! Your report is on the map.'
      : submitting && slow
        ? 'Connecting to PawMap… this can take up to a minute.'
        : lost
          ? null
          : LOCATION_MESSAGES[locationState],
  );

  if (submitted) {
    return (
      <View style={[styles.container, styles.confirmation, { paddingTop: insets.top + 24 }]}>
        <Text style={styles.confirmationTitle}>Thank you!</Text>
        <Text style={styles.confirmationBody}>
          {lost
            ? 'Your report is on the map. We hope your pet is home soon. When they are, mark the report as reunited in My reports.'
            : 'Your report is on the map. Thanks for helping reunite this pet with their owner.'}
        </Text>
        <Pressable
          style={styles.submitButton}
          onPress={onViewMap}
          accessibilityRole="button"
          accessibilityLabel="View on map"
        >
          <Text style={styles.submitButtonText}>View on map</Text>
        </Pressable>
        <Pressable
          style={styles.secondaryButton}
          onPress={reportAnother}
          accessibilityRole="button"
          accessibilityLabel="Report another pet"
        >
          <Text style={styles.secondaryButtonText}>Report another pet</Text>
        </Pressable>
      </View>
    );
  }

  return (
    <KeyboardAvoidingView
      style={styles.flex}
      behavior={Platform.OS === 'ios' ? 'padding' : undefined}
    >
      <ScrollView
        contentContainerStyle={[styles.container, { paddingTop: insets.top + 24 }]}
        keyboardShouldPersistTaps="handled"
        keyboardDismissMode="on-drag"
      >
        <View style={styles.speciesRow} accessibilityRole="radiogroup">
          {KIND_OPTIONS.map((option) => {
            const selected = kind === option.key;
            return (
              <Pressable
                key={option.key}
                style={[styles.speciesButton, selected && styles.speciesButtonSelected]}
                onPress={() => chooseKind(option.key)}
                accessibilityRole="radio"
                accessibilityLabel={option.label}
                accessibilityState={{ checked: selected }}
              >
                <Text style={[styles.speciesButtonText, selected && styles.speciesButtonTextSelected]}>
                  {option.label}
                </Text>
              </Pressable>
            );
          })}
        </View>

        <Text style={styles.title} accessibilityRole="header">
          {lost ? 'Report a Lost Pet' : 'I Found a Pet'}
        </Text>

        <Pressable
          style={styles.photoButton}
          onPress={takePhoto}
          accessibilityRole="button"
          accessibilityLabel={photoUri ? 'Retake photo' : 'Take photo'}
        >
          {photoUri ? (
            <>
              <Image source={{ uri: photoUri }} style={styles.photo} />
              <View style={styles.retakeBadge}>
                <Text style={styles.retakeBadgeText}>Tap to retake</Text>
              </View>
            </>
          ) : (
            <Text style={styles.photoButtonText}>Take Photo</Text>
          )}
        </Pressable>
        <Pressable onPress={choosePhoto} accessibilityRole="button" style={[styles.touch, styles.centerLink]}>
          <Text style={styles.link}>{photoUri ? 'Choose a different photo' : 'Or choose a photo from your library'}</Text>
        </Pressable>

        <View style={styles.speciesRow} accessibilityRole="radiogroup">
          {SPECIES_OPTIONS.map((option) => {
            const selected = species === option;
            return (
              <Pressable
                key={option}
                style={[styles.speciesButton, selected && styles.speciesButtonSelected]}
                onPress={() => setSpecies(option)}
                accessibilityRole="radio"
                accessibilityLabel={option}
                accessibilityState={{ checked: selected }}
              >
                <Text style={[styles.speciesButtonText, selected && styles.speciesButtonTextSelected]}>
                  {option}
                </Text>
              </Pressable>
            );
          })}
        </View>

        {lost && (
          <TextInput
            style={styles.input}
            placeholder="Pet’s name (optional)"
            placeholderTextColor={colors.textMuted}
            accessibilityLabel="Pet’s name, optional"
            value={petName}
            onChangeText={setPetName}
            maxLength={50}
          />
        )}

        <TextInput
          style={styles.comment}
          placeholder={lost ? 'Description: colour, collar, chip… (optional)' : 'Comment (optional)'}
          placeholderTextColor={colors.textMuted}
          accessibilityLabel={lost ? 'Description, optional' : 'Comment, optional'}
          value={comment}
          onChangeText={setComment}
          maxLength={500}
          multiline
        />

        {lost && (
          <View style={styles.pinBox}>
            <Text style={styles.sectionTitle}>Where was your pet last seen?</Text>
            <Text style={styles.hint}>Tap the map or drag the pin.</Text>
            <LastSeenPicker location={location} onChange={setLocation} />
          </View>
        )}

        {!lost && (
        <View style={styles.locationRow} accessibilityLiveRegion="polite">
          {locationState === 'loading' && (
            <>
              <ActivityIndicator size="small" />
              <Text style={styles.locationText}>{LOCATION_MESSAGES.loading}</Text>
            </>
          )}
          {locationState === 'ready' && (
            <Text style={styles.locationText}>📍 {LOCATION_MESSAGES.ready}</Text>
          )}
          {locationState === 'denied' && (
            <View style={styles.locationProblem}>
              <Text style={styles.error}>
                {LOCATION_MESSAGES.denied}
              </Text>
              <View style={styles.locationActions}>
                <Pressable
                  style={styles.touch}
                  onPress={() => Linking.openSettings()}
                  accessibilityRole="button"
                  accessibilityLabel="Open Settings"
                >
                  <Text style={styles.link}>Open Settings</Text>
                </Pressable>
                <Pressable
                  style={styles.touch}
                  onPress={captureLocation}
                  accessibilityRole="button"
                  accessibilityLabel="Try again"
                >
                  <Text style={styles.link}>Try again</Text>
                </Pressable>
              </View>
            </View>
          )}
          {locationState === 'error' && (
            <View style={styles.locationProblem}>
              <Text style={styles.error}>{LOCATION_MESSAGES.error}</Text>
              <Pressable
                style={styles.touch}
                onPress={captureLocation}
                accessibilityRole="button"
                accessibilityLabel="Try again"
              >
                <Text style={styles.link}>Try again</Text>
              </Pressable>
            </View>
          )}
        </View>

        )}

        <View style={styles.contactBox}>
          <Text style={styles.sectionTitle}>Contact (optional)</Text>
          <Text style={styles.hint}>Shown publicly on your report so people can reach you.</Text>
          <TextInput
            style={styles.input}
            placeholder="Phone number"
            placeholderTextColor={colors.textMuted}
            accessibilityLabel="Phone number, optional"
            value={contactPhone}
            onChangeText={setContactPhone}
            keyboardType="phone-pad"
            autoComplete="tel"
            textContentType="telephoneNumber"
            maxLength={30}
          />
          <TextInput
            style={styles.input}
            placeholder="Email"
            placeholderTextColor={colors.textMuted}
            accessibilityLabel="Email, optional"
            value={contactEmail}
            onChangeText={setContactEmail}
            keyboardType="email-address"
            autoCapitalize="none"
            autoCorrect={false}
            autoComplete="email"
            textContentType="emailAddress"
            maxLength={254}
          />
        </View>

        <Text style={styles.privacy}>
          The photo, your {lost ? 'description' : 'comment'}, the location and any contact details will be visible
          to everyone on the map.
        </Text>

        {!canSubmit && !submitting && missing.length > 0 && (
          <Text style={styles.hint}>Still needed: {missing.join(', ')}.</Text>
        )}

        <Pressable
          style={[styles.submitButton, !canSubmit && styles.submitButtonDisabled]}
          onPress={submit}
          disabled={!canSubmit}
          accessibilityRole="button"
          accessibilityLabel="Submit report"
          accessibilityState={{ disabled: !canSubmit, busy: submitting }}
        >
          {submitting ? (
            <ActivityIndicator color={colors.onPrimary} />
          ) : (
            <Text style={styles.submitButtonText}>Submit</Text>
          )}
        </Pressable>

        {submitting && slow && (
          <Text style={styles.hint} accessibilityLiveRegion="polite">
            Connecting to PawMap… this can take up to a minute.
          </Text>
        )}

        <View style={styles.footer}>
          <Pressable onPress={() => setShowMyReports(true)} accessibilityRole="button" style={styles.touch}>
            <Text style={styles.link}>My reports</Text>
          </Pressable>
          <View style={styles.footerLinks}>
            <Pressable onPress={() => Linking.openURL(SUPPORT_URL)} accessibilityRole="link" style={styles.touch}>
              <Text style={styles.footerLink}>Help</Text>
            </Pressable>
            <Pressable onPress={() => Linking.openURL(PRIVACY_URL)} accessibilityRole="link" style={styles.touch}>
              <Text style={styles.footerLink}>Privacy</Text>
            </Pressable>
          </View>
        </View>
      </ScrollView>
      <MyReportsScreen visible={showMyReports} onClose={() => setShowMyReports(false)} />
    </KeyboardAvoidingView>
  );
}

/** Map with a draggable pin for where a lost pet was last seen (spec 0012). */
function LastSeenPicker({
  location,
  onChange,
}: {
  location: Coordinates | null;
  onChange: (c: Coordinates) => void;
}) {
  const map = useRef<MapView>(null);
  const centred = useRef(false);

  // Zoom in once, when the first position (GPS or the owner's tap) arrives; after that the owner pans freely.
  useEffect(() => {
    if (location && !centred.current) {
      centred.current = true;
      map.current?.animateToRegion({ ...location, latitudeDelta: PIN_DELTA, longitudeDelta: PIN_DELTA }, 300);
    }
  }, [location]);

  return (
    <MapView
      ref={map}
      style={styles.pinMap}
      initialRegion={
        location ? { ...location, latitudeDelta: PIN_DELTA, longitudeDelta: PIN_DELTA } : FALLBACK_REGION
      }
      onPress={(e) => onChange(e.nativeEvent.coordinate)}
      toolbarEnabled={false}
      accessibilityLabel="Map for choosing where your pet was last seen"
    >
      {location && (
        <Marker
          coordinate={location}
          draggable
          pinColor={colors.lost}
          onDragEnd={(e) => onChange(e.nativeEvent.coordinate)}
        />
      )}
    </MapView>
  );
}

const styles = StyleSheet.create({
  touch: {
    minHeight: MIN_TOUCH,
    minWidth: MIN_TOUCH,
    justifyContent: 'center',
    alignItems: 'center',
  },
  centerLink: {
    alignSelf: 'center',
    marginTop: -8,
  },
  input: {
    borderWidth: 1,
    borderColor: colors.border,
    borderRadius: 10,
    paddingHorizontal: 12,
    paddingVertical: 12,
    fontSize: 16,
    color: colors.text,
  },
  sectionTitle: {
    fontSize: 16,
    fontWeight: '700',
    color: colors.text,
  },
  pinBox: {
    gap: 6,
  },
  pinMap: {
    height: 220,
    borderRadius: 12,
  },
  contactBox: {
    gap: 8,
  },
  footer: {
    flexDirection: 'row',
    justifyContent: 'space-between',
    alignItems: 'center',
    marginTop: 8,
  },
  footerLinks: {
    flexDirection: 'row',
    gap: 16,
  },
  footerLink: {
    fontSize: 14,
    color: colors.textSecondary,
    textDecorationLine: 'underline',
  },
  flex: {
    flex: 1,
    backgroundColor: colors.background,
  },
  container: {
    flexGrow: 1,
    padding: 24,
    gap: 16,
    backgroundColor: colors.background,
  },
  title: {
    fontSize: 24,
    fontWeight: '700',
    textAlign: 'center',
    color: colors.text,
  },
  photoButton: {
    height: 220,
    borderRadius: 12,
    backgroundColor: colors.surface,
    alignItems: 'center',
    justifyContent: 'center',
    overflow: 'hidden',
  },
  photoButtonText: {
    fontSize: 18,
    fontWeight: '600',
    color: colors.textSecondary,
  },
  photo: {
    width: '100%',
    height: '100%',
  },
  retakeBadge: {
    position: 'absolute',
    bottom: 10,
    right: 10,
    backgroundColor: 'rgba(0,0,0,0.65)',
    borderRadius: 8,
    paddingVertical: 4,
    paddingHorizontal: 10,
  },
  retakeBadgeText: {
    color: colors.onPrimary,
    fontSize: 13,
    fontWeight: '600',
  },
  speciesRow: {
    flexDirection: 'row',
    gap: 8,
  },
  speciesButton: {
    flex: 1,
    paddingVertical: 14,
    borderRadius: 10,
    backgroundColor: colors.surface,
    alignItems: 'center',
  },
  speciesButtonSelected: {
    backgroundColor: colors.primary,
  },
  speciesButtonText: {
    fontSize: 16,
    fontWeight: '600',
    color: colors.textSecondary,
  },
  speciesButtonTextSelected: {
    color: colors.onPrimary,
  },
  comment: {
    borderWidth: 1,
    borderColor: colors.border,
    borderRadius: 10,
    padding: 12,
    minHeight: 80,
    textAlignVertical: 'top',
    color: colors.text,
  },
  locationRow: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'center',
    gap: 8,
  },
  locationText: {
    color: colors.textSecondary,
    fontSize: 14,
  },
  locationProblem: {
    alignItems: 'center',
    gap: 8,
  },
  locationActions: {
    flexDirection: 'row',
    gap: 24,
  },
  link: {
    color: colors.primary,
    fontSize: 16,
    fontWeight: '600',
    paddingVertical: 8,
  },
  error: {
    color: colors.error,
    textAlign: 'center',
  },
  privacy: {
    color: colors.textMuted,
    fontSize: 13,
    textAlign: 'center',
  },
  hint: {
    color: colors.textSecondary,
    fontSize: 14,
    textAlign: 'center',
  },
  submitButton: {
    backgroundColor: colors.primary,
    paddingVertical: 16,
    borderRadius: 10,
    alignItems: 'center',
  },
  submitButtonDisabled: {
    backgroundColor: colors.primaryDisabled,
  },
  submitButtonText: {
    color: colors.onPrimary,
    fontSize: 18,
    fontWeight: '700',
  },
  secondaryButton: {
    paddingVertical: 16,
    alignItems: 'center',
  },
  secondaryButtonText: {
    color: colors.primary,
    fontSize: 18,
    fontWeight: '600',
  },
  confirmation: {
    justifyContent: 'center',
  },
  confirmationTitle: {
    fontSize: 28,
    fontWeight: '700',
    textAlign: 'center',
    color: colors.text,
  },
  confirmationBody: {
    fontSize: 16,
    textAlign: 'center',
    color: colors.textSecondary,
    marginBottom: 8,
  },
});
