import { useCallback, useEffect, useRef, useState } from 'react';
import { AccessibilityInfo, ActivityIndicator, Alert, Image, Linking, Modal, Pressable, ScrollView, StyleSheet, Text, View } from 'react-native';
import MapView, { Marker, type Region } from 'react-native-maps';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import * as Location from 'expo-location';
import { useAnnounce } from './announce';
import { apiFetch, apiFetchWithRetry, LOAD_TIMEOUT_MS } from './api';
import { boundsQuery, regionBounds, type Bounds } from './bounds';
import { photoUri, PRIVACY_URL, SUPPORT_URL } from './config';
import { getDeviceId } from './deviceId';
import { describeError } from './errors';
import { confirmOwnerAction } from './MyReportsScreen';
import {
  isOwnReport,
  loadMyReports,
  onOwnReportsChanged,
  onReportRemoved,
  ownReportsLoaded,
  reportTitle,
  type Report,
  type ReportKind,
  type Species,
} from './reports';
import { colors, MIN_TOUCH } from './theme';

type FoundPet = Report;
type KindFilter = 'All' | ReportKind;
type SpeciesFilter = 'All' | Species;

const KIND_FILTERS: { key: KindFilter; label: string }[] = [
  { key: 'All', label: 'All' },
  { key: 'Lost', label: 'Lost' },
  { key: 'Found', label: 'Found' },
];
const SPECIES_FILTERS: { key: SpeciesFilter; label: string }[] = [
  { key: 'All', label: 'All pets' },
  { key: 'Dog', label: 'Dogs' },
  { key: 'Cat', label: 'Cats' },
  { key: 'Other', label: 'Other' },
];

// About a neighbourhood: a few kilometres across.
const CLOSE_DELTA = 0.05;
const WORLD_REGION: Region = { latitude: 20, longitude: 0, latitudeDelta: 120, longitudeDelta: 180 };
const BOUNDS_DEBOUNCE_MS = 500;

const FLAG_REASONS: { key: string; label: string }[] = [
  { key: 'Spam', label: 'Spam or fake' },
  { key: 'Inappropriate', label: 'Inappropriate photo' },
  { key: 'WrongLocation', label: 'Wrong location' },
  { key: 'Other', label: 'Other' },
];

function timeAgo(iso: string) {
  const minutes = Math.max(0, Math.round((Date.now() - new Date(iso).getTime()) / 60000));
  if (minutes < 1) return 'Just now';
  if (minutes < 60) return `${minutes} min ago`;
  const hours = Math.round(minutes / 60);
  if (hours < 24) return `${hours} hour${hours === 1 ? '' : 's'} ago`;
  const days = Math.round(hours / 24);
  return `${days} day${days === 1 ? '' : 's'} ago`;
}

// Lost and found pins differ in symbol as well as colour (spec 0015). The tip marks the spot:
// Google Maps uses the anchor, Apple Maps the offset from the image's centre.
const PINS = {
  Lost: require('./assets/pin-lost.png'),
  Found: require('./assets/pin-found.png'),
};
const PIN_ANCHOR = { x: 0.5, y: 1 };
const PIN_OFFSET = { x: 0, y: -21 };

export default function MapScreen({ active }: { active: boolean }) {
  const insets = useSafeAreaInsets();
  const map = useRef<MapView>(null);

  const [pets, setPets] = useState<FoundPet[]>([]);
  const [truncated, setTruncated] = useState(false);
  const [loadedOnce, setLoadedOnce] = useState(false);
  const [loading, setLoading] = useState(false);
  const [slow, setSlow] = useState(false);
  const [error, setError] = useState(false);
  const [selectedPet, setSelectedPet] = useState<FoundPet | null>(null);
  const [photoFailed, setPhotoFailed] = useState(false);
  const [kindFilter, setKindFilter] = useState<KindFilter>('All');
  const [speciesFilter, setSpeciesFilter] = useState<SpeciesFilter>('All');
  const [, setOwnVersion] = useState(0);
  const filters = useRef({ kind: kindFilter, species: speciesFilter });
  filters.current = { kind: kindFilter, species: speciesFilter };

  const bounds = useRef<Bounds>(regionBounds(WORLD_REGION));
  const debounce = useRef<ReturnType<typeof setTimeout> | undefined>(undefined);
  const request = useRef(0);
  const centred = useRef(false);

  const recenter = useCallback((latitude: number, longitude: number) => {
    const region = { latitude, longitude, latitudeDelta: CLOSE_DELTA, longitudeDelta: CLOSE_DELTA };
    // Jump instead of flying there when the phone is set to reduce motion (spec 0015).
    AccessibilityInfo.isReduceMotionEnabled()
      .catch(() => false)
      .then((reduceMotion) => map.current?.animateToRegion(region, reduceMotion ? 0 : 500));
  }, []);

  const loadPets = useCallback(async () => {
    const id = ++request.current;
    setError(false);
    setLoading(true);
    setSlow(false);
    try {
      const { kind, species } = filters.current;
      const filterQuery =
        (kind !== 'All' ? `&kind=${kind}` : '') + (species !== 'All' ? `&species=${species}` : '');
      const response = await apiFetchWithRetry(
        `/found-pets?${boundsQuery(bounds.current)}${filterQuery}`,
        {},
        { timeoutMs: LOAD_TIMEOUT_MS, onSlow: () => id === request.current && setSlow(true) },
      );
      const results: FoundPet[] = await response.json();
      if (id !== request.current) return; // A newer request (the map moved) wins.
      setPets(results);
      setTruncated(response.headers.get('X-Truncated') === 'true');
      setLoadedOnce(true);
      // With no location to centre on, open on the newest report (spec 0009, criterion 1).
      if (!centred.current && results.length > 0) {
        centred.current = true;
        recenter(results[0].latitude, results[0].longitude);
      }
    } catch {
      if (id === request.current) setError(true);
    } finally {
      if (id === request.current) {
        setLoading(false);
        setSlow(false);
      }
    }
  }, [recenter]);

  // Centre on the user if location permission was already given (the Report tab asks for it).
  const centreOnUser = useCallback(
    async (askIfNeeded: boolean) => {
      try {
        let { status } = await Location.getForegroundPermissionsAsync();
        if (status !== 'granted' && askIfNeeded) {
          status = (await Location.requestForegroundPermissionsAsync()).status;
        }
        if (status !== 'granted') return false;
        const position =
          (await Location.getLastKnownPositionAsync()) ?? (await Location.getCurrentPositionAsync());
        centred.current = true;
        recenter(position.coords.latitude, position.coords.longitude);
        return true;
      } catch {
        return false;
      }
    },
    [recenter],
  );

  function onRegionChangeComplete(region: Region) {
    bounds.current = regionBounds(region);
    clearTimeout(debounce.current);
    debounce.current = setTimeout(loadPets, BOUNDS_DEBOUNCE_MS);
  }

  function onMapReady() {
    loadPets();
    centreOnUser(false);
    // Learn which reports are ours, for the owner actions in the details sheet (spec 0013).
    loadMyReports().catch(() => {});
  }

  useEffect(() => onOwnReportsChanged(() => setOwnVersion((v) => v + 1)), []);

  // Changing a filter reloads the visible area (spec 0012).
  const firstFilterRender = useRef(true);
  useEffect(() => {
    if (firstFilterRender.current) {
      firstFilterRender.current = false;
      return;
    }
    loadPets();
  }, [kindFilter, speciesFilter, loadPets]);

  // Marked reunited or deleted, here or in My reports: take the pin away at once.
  useEffect(
    () =>
      onReportRemoved((id) => {
        setPets((current) => current.filter((p) => p.id !== id));
        setSelectedPet((current) => (current?.id === id ? null : current));
      }),
    [],
  );

  // Refresh whenever the tab is shown so new reports appear.
  useEffect(() => {
    if (active && loadedOnce) loadPets();
    // Try again if the first attempt to find our own reports failed (spec 0015).
    if (active && loadedOnce && !ownReportsLoaded()) loadMyReports().catch(() => {});
    // Only when the tab becomes active, not on every load.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [active]);

  useEffect(() => () => clearTimeout(debounce.current), []);

  useEffect(() => {
    setPhotoFailed(false);
  }, [selectedPet]);

  const firstLoadFailed = error && !loadedOnce;

  let banner: string | null = null;
  if (loading) banner = slow ? 'Connecting to PawMap… this can take up to a minute.' : 'Loading reports…';
  else if (error) banner = 'Couldn’t refresh — showing the last loaded reports.';
  else if (loadedOnce && pets.length === 0) banner = 'No matching pets reported here recently.';
  else if (truncated) banner = `Showing the newest ${pets.length} reports. Zoom in to see more.`;

  // "Loading reports…" comes up on every pan, so only the messages that say something new are read out.
  const spoken = firstLoadFailed ? 'Couldn’t load the map' : loading && !slow ? null : banner;
  useAnnounce(active ? spoken : null);

  return (
    <View style={styles.container}>
      <MapView
        ref={map}
        style={StyleSheet.absoluteFill}
        initialRegion={WORLD_REGION}
        onMapReady={onMapReady}
        onRegionChangeComplete={onRegionChangeComplete}
        showsUserLocation
        showsMyLocationButton={false}
        toolbarEnabled={false}
        accessibilityLabel="Map of lost and found pets"
      >
        {pets.map((pet) => (
          <Marker
            key={pet.id}
            coordinate={{ latitude: pet.latitude, longitude: pet.longitude }}
            image={PINS[pet.kind]}
            anchor={PIN_ANCHOR}
            centerOffset={PIN_OFFSET}
            onPress={() => setSelectedPet(pet)}
            accessibilityLabel={`${reportTitle(pet)}, reported ${timeAgo(pet.createdAt).toLowerCase()}`}
            tracksViewChanges={false}
          />
        ))}
      </MapView>

      {firstLoadFailed && (
        <View style={[StyleSheet.absoluteFill, styles.centered]}>
          <Text style={styles.stateTitle}>Couldn’t load the map</Text>
          <Text style={styles.stateBody}>Check your connection and try again.</Text>
          <Pressable
            style={styles.retryButton}
            onPress={loadPets}
            accessibilityRole="button"
            accessibilityLabel="Retry loading the map"
          >
            <Text style={styles.retryButtonText}>Retry</Text>
          </Pressable>
        </View>
      )}

      {!firstLoadFailed && (
        <View style={[styles.filterArea, { top: insets.top + 8 }]} pointerEvents="box-none">
          <FilterRow options={KIND_FILTERS} value={kindFilter} onChange={setKindFilter} label="Show" />
          <FilterRow options={SPECIES_FILTERS} value={speciesFilter} onChange={setSpeciesFilter} label="Species" />
          {/* Under the chips, so it moves down when large text makes them wrap (spec 0015). */}
          {banner && (
            <View style={styles.banner} accessibilityLiveRegion="polite" pointerEvents="none">
              {loading && <ActivityIndicator size="small" color={colors.onPrimary} />}
              <Text style={styles.bannerText}>{banner}</Text>
            </View>
          )}
        </View>
      )}

      <Pressable
        style={[styles.locateButton, { bottom: 16 }]}
        onPress={() => centreOnUser(true)}
        accessibilityRole="button"
        accessibilityLabel="Show my location"
      >
        <Text style={styles.locateButtonText}>◎ My location</Text>
      </Pressable>

      <Modal
        visible={selectedPet !== null}
        animationType="slide"
        presentationStyle="pageSheet"
        onRequestClose={() => setSelectedPet(null)}
      >
        {selectedPet && (
          <ScrollView contentContainerStyle={styles.details}>
            <View style={styles.detailsHeader}>
              <Text
                style={[styles.detailsSpecies, selectedPet.kind === 'Lost' && styles.lostText]}
                accessibilityRole="header"
              >
                {reportTitle(selectedPet)}
              </Text>
              <Pressable
                onPress={() => setSelectedPet(null)}
                style={styles.touch}
                accessibilityRole="button"
                accessibilityLabel="Close"
              >
                <Text style={styles.closeX}>✕</Text>
              </Pressable>
            </View>
            {photoFailed ? (
              <View style={[styles.detailsPhoto, styles.photoFallback]}>
                <Text style={styles.stateBody}>Photo unavailable</Text>
              </View>
            ) : (
              <Image
                source={{ uri: photoUri(selectedPet.photoUrl) }}
                style={styles.detailsPhoto}
                onError={() => setPhotoFailed(true)}
                accessibilityLabel={`Photo of the ${selectedPet.kind.toLowerCase()} ${selectedPet.species.toLowerCase()}`}
              />
            )}
            {selectedPet.comment && <Text style={styles.detailsComment}>{selectedPet.comment}</Text>}
            <Text style={styles.detailsTimestamp}>
              Reported {timeAgo(selectedPet.createdAt)} ·{' '}
              {new Date(selectedPet.createdAt).toLocaleString()}
            </Text>
            <ContactButtons pet={selectedPet} />
            {isOwnReport(selectedPet.id) ? (
              <View style={styles.ownerRow}>
                <Text style={styles.detailsTimestamp}>You posted this report.</Text>
                <Pressable onPress={() => confirmOwnerAction('reunited', selectedPet)} accessibilityRole="button" style={styles.touch}>
                  <Text style={styles.link}>Mark reunited</Text>
                </Pressable>
                <Pressable onPress={() => confirmOwnerAction('delete', selectedPet)} accessibilityRole="button" style={styles.touch}>
                  <Text style={[styles.link, styles.deleteText]}>Delete</Text>
                </Pressable>
              </View>
            ) : (
              <ReportProblem petId={selectedPet.id} />
            )}
            <View style={styles.ownerRow}>
              <Pressable onPress={() => Linking.openURL(SUPPORT_URL)} accessibilityRole="link" style={styles.touch}>
                <Text style={styles.privacyLink}>Help</Text>
              </Pressable>
              <Pressable onPress={() => Linking.openURL(PRIVACY_URL)} accessibilityRole="link" style={styles.touch}>
                <Text style={styles.privacyLink}>Privacy</Text>
              </Pressable>
            </View>
            <Pressable
              style={[styles.closeButton, { marginBottom: insets.bottom }]}
              onPress={() => setSelectedPet(null)}
              accessibilityRole="button"
              accessibilityLabel="Close"
            >
              <Text style={styles.closeButtonText}>Close</Text>
            </Pressable>
          </ScrollView>
        )}
      </Modal>
    </View>
  );
}

function FilterRow<T extends string>({
  options,
  value,
  onChange,
  label,
}: {
  options: { key: T; label: string }[];
  value: T;
  onChange: (v: T) => void;
  label: string;
}) {
  return (
    <View style={styles.filterRow} accessibilityRole="radiogroup" accessibilityLabel={label}>
      {options.map((o) => {
        const selected = o.key === value;
        return (
          <Pressable
            key={o.key}
            style={[styles.chip, selected && styles.chipSelected]}
            onPress={() => onChange(o.key)}
            accessibilityRole="radio"
            accessibilityState={{ checked: selected }}
            hitSlop={{ top: 4, bottom: 4 }}
          >
            <Text style={[styles.chipText, selected && styles.chipTextSelected]}>{o.label}</Text>
          </Pressable>
        );
      })}
    </View>
  );
}

async function openContact(label: string, url: string) {
  try {
    await Linking.openURL(url);
  } catch {
    Alert.alert(`Can’t ${label.toLowerCase()} from this device`, 'There’s no app set up for that here.');
  }
}

/** Call, text or email the person who posted (spec 0014). */
function ContactButtons({ pet }: { pet: FoundPet }) {
  const subject = `About the ${pet.kind.toLowerCase()} ${pet.species.toLowerCase()} on PawMap`;
  if (!pet.contactPhone && !pet.contactEmail) {
    return (
      <Text style={styles.detailsTimestamp}>
        No contact details. Check back here or with local shelters.
      </Text>
    );
  }
  const phone = pet.contactPhone?.replace(/[^0-9+]/g, '');
  const buttons: { label: string; url: string }[] = [];
  if (phone) {
    buttons.push({ label: 'Call', url: `tel:${phone}` });
    buttons.push({ label: 'Text', url: `sms:${phone}` });
  }
  if (pet.contactEmail) {
    buttons.push({
      label: 'Email',
      url: `mailto:${pet.contactEmail}?subject=${encodeURIComponent(subject)}`,
    });
  }
  return (
    <View style={styles.contactRow}>
      {buttons.map((b) => (
        <Pressable
          key={b.label}
          style={styles.contactButton}
          onPress={() => openContact(b.label, b.url)}
          accessibilityRole="button"
          accessibilityLabel={`${b.label} the person who posted`}
        >
          <Text style={styles.contactButtonText}>{b.label}</Text>
        </Pressable>
      ))}
    </View>
  );
}

/** "Report a problem" on a report (spec 0007). */
function ReportProblem({ petId }: { petId: number }) {
  const [state, setState] = useState<'idle' | 'choosing' | 'sending' | 'sent'>('idle');
  const [errorText, setErrorText] = useState<string | null>(null);

  useAnnounce(state === 'sent' ? 'Thanks for letting us know. We’ll review this report.' : errorText);

  useEffect(() => {
    setState('idle');
    setErrorText(null);
  }, [petId]);

  async function send(reason: string) {
    setState('sending');
    setErrorText(null);
    try {
      await apiFetch(
        `/found-pets/${petId}/flags`,
        {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ reason, deviceId: await getDeviceId() }),
        },
        { timeoutMs: LOAD_TIMEOUT_MS },
      );
      setState('sent');
    } catch (error) {
      setErrorText(describeError(error, 'flag').body);
      setState('choosing');
    }
  }

  if (state === 'sent') {
    return (
      <Text style={styles.detailsTimestamp} accessibilityLiveRegion="polite">
        Thanks for letting us know. We’ll review this report.
      </Text>
    );
  }

  if (state === 'idle') {
    return (
      <Pressable onPress={() => setState('choosing')} accessibilityRole="button" style={styles.touch}>
        <Text style={styles.link}>Report a problem</Text>
      </Pressable>
    );
  }

  return (
    <View style={styles.flagBox}>
      <Text style={styles.flagTitle}>What’s wrong with this report?</Text>
      {FLAG_REASONS.map((r) => (
        <Pressable
          key={r.key}
          style={styles.flagOption}
          onPress={() => send(r.key)}
          disabled={state === 'sending'}
          accessibilityRole="button"
          accessibilityLabel={r.label}
        >
          <Text style={styles.flagOptionText}>{r.label}</Text>
        </Pressable>
      ))}
      {state === 'sending' && <ActivityIndicator />}
      {errorText && <Text style={styles.flagError}>{errorText}</Text>}
      <Pressable onPress={() => setState('idle')} accessibilityRole="button" style={styles.touch}>
        <Text style={styles.link}>Cancel</Text>
      </Pressable>
    </View>
  );
}

const styles = StyleSheet.create({
  filterArea: {
    position: 'absolute',
    left: 12,
    right: 12,
    gap: 8,
  },
  filterRow: {
    flexDirection: 'row',
    flexWrap: 'wrap',
    gap: 8,
  },
  chip: {
    minHeight: 40,
    minWidth: MIN_TOUCH,
    justifyContent: 'center',
    alignItems: 'center',
    paddingVertical: 6,
    paddingHorizontal: 12,
    borderRadius: 20,
    backgroundColor: colors.background,
    borderWidth: 1,
    borderColor: colors.border,
    elevation: 2,
  },
  chipSelected: {
    backgroundColor: colors.primary,
    borderColor: colors.primary,
  },
  chipText: {
    fontSize: 14,
    color: colors.text,
  },
  chipTextSelected: {
    color: colors.onPrimary,
    fontWeight: '600',
  },
  lostText: {
    color: colors.lost,
  },
  contactRow: {
    flexDirection: 'row',
    gap: 10,
  },
  contactButton: {
    flex: 1,
    paddingVertical: 12,
    borderRadius: 10,
    alignItems: 'center',
    borderWidth: 1,
    borderColor: colors.primary,
  },
  contactButtonText: {
    fontSize: 16,
    fontWeight: '700',
    color: colors.primary,
  },
  ownerRow: {
    flexDirection: 'row',
    flexWrap: 'wrap',
    alignItems: 'center',
    gap: 16,
  },
  deleteText: {
    color: colors.error,
  },
  privacyLink: {
    fontSize: 13,
    color: colors.textSecondary,
    textDecorationLine: 'underline',
  },
  touch: {
    minHeight: MIN_TOUCH,
    minWidth: MIN_TOUCH,
    justifyContent: 'center',
    alignItems: 'center',
    alignSelf: 'flex-start',
  },
  locateButton: {
    position: 'absolute',
    right: 16,
    backgroundColor: colors.background,
    borderRadius: 24,
    minHeight: MIN_TOUCH,
    justifyContent: 'center',
    paddingVertical: 10,
    paddingHorizontal: 16,
    shadowColor: '#000',
    shadowOpacity: 0.2,
    shadowRadius: 4,
    shadowOffset: { width: 0, height: 2 },
    elevation: 3,
  },
  locateButtonText: {
    fontSize: 15,
    fontWeight: '600',
    color: colors.primary,
  },
  link: {
    fontSize: 15,
    fontWeight: '600',
    color: colors.primary,
  },
  flagBox: {
    gap: 8,
    padding: 12,
    borderRadius: 10,
    borderWidth: 1,
    borderColor: colors.border,
  },
  flagTitle: {
    fontSize: 16,
    fontWeight: '700',
    color: colors.text,
  },
  flagOption: {
    minHeight: MIN_TOUCH,
    justifyContent: 'center',
    paddingVertical: 10,
    paddingHorizontal: 12,
    borderRadius: 8,
    backgroundColor: colors.background,
    borderWidth: 1,
    borderColor: colors.border,
  },
  flagOptionText: {
    fontSize: 15,
    color: colors.text,
  },
  flagError: {
    fontSize: 14,
    color: colors.error,
  },
  container: {
    flex: 1,
  },
  centered: {
    flex: 1,
    alignItems: 'center',
    justifyContent: 'center',
    padding: 24,
    gap: 8,
    backgroundColor: colors.background,
  },
  stateTitle: {
    fontSize: 20,
    fontWeight: '700',
    color: colors.text,
  },
  stateBody: {
    fontSize: 16,
    color: colors.textSecondary,
    textAlign: 'center',
  },
  retryButton: {
    marginTop: 8,
    backgroundColor: colors.primary,
    paddingVertical: 14,
    paddingHorizontal: 32,
    borderRadius: 10,
  },
  retryButtonText: {
    color: colors.onPrimary,
    fontSize: 16,
    fontWeight: '700',
  },
  banner: {
    alignSelf: 'center',
    flexDirection: 'row',
    alignItems: 'center',
    gap: 8,
    backgroundColor: 'rgba(0,0,0,0.75)',
    borderRadius: 10,
    paddingVertical: 8,
    paddingHorizontal: 14,
  },
  bannerText: {
    flexShrink: 1,
    color: colors.onPrimary,
    fontSize: 14,
  },
  details: {
    flexGrow: 1,
    padding: 24,
    gap: 12,
    backgroundColor: colors.background,
  },
  detailsHeader: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
  },
  closeX: {
    fontSize: 22,
    color: colors.textSecondary,
  },
  detailsPhoto: {
    width: '100%',
    height: 280,
    borderRadius: 12,
    backgroundColor: colors.surface,
  },
  photoFallback: {
    alignItems: 'center',
    justifyContent: 'center',
  },
  detailsSpecies: {
    fontSize: 22,
    fontWeight: '700',
    color: colors.text,
  },
  detailsComment: {
    fontSize: 16,
    color: colors.text,
  },
  detailsTimestamp: {
    fontSize: 14,
    color: colors.textMuted,
  },
  closeButton: {
    marginTop: 'auto',
    backgroundColor: colors.primary,
    paddingVertical: 16,
    borderRadius: 10,
    alignItems: 'center',
  },
  closeButtonText: {
    color: colors.onPrimary,
    fontSize: 18,
    fontWeight: '700',
  },
});
