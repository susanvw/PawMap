import { useCallback, useEffect, useRef, useState } from 'react';
import { AccessibilityInfo, ActivityIndicator, Alert, Pressable, StyleSheet, Text, View } from 'react-native';
import MapView, { Marker, type Region } from 'react-native-maps';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import * as Location from 'expo-location';
import { useAnnounce } from './announce';
import { apiFetchWithRetry, LOAD_TIMEOUT_MS } from './api';
import { boundsQuery, regionBounds } from './bounds';
import { describeError } from './errors';
import { openAppSettings } from './links';
import { currentPosition, GOOD_ACCURACY_M } from './location';
import { PIN_ANCHOR, PIN_OFFSET, PINS } from './pins';
import ReportDetails from './ReportDetails';
import ReportList from './ReportList';
import {
  deviceHeaders,
  loadMyReports,
  onOwnReportsChanged,
  onReportRemoved,
  ownReportsLoaded,
  reportTitle,
  timeAgo,
  type Report,
  type ReportKind,
  type Species,
} from './reports';
import { colors, MIN_TOUCH } from './theme';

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
// "Search a wider area" makes the area this many times as wide and high (spec 0018).
const WIDEN = 4;
const MAX_POSITION_AGE_MS = 60_000;

export default function MapScreen({ active }: { active: boolean }) {
  const insets = useSafeAreaInsets();
  const map = useRef<MapView>(null);

  const [pets, setPets] = useState<Report[]>([]);
  const [truncated, setTruncated] = useState(false);
  const [loadedOnce, setLoadedOnce] = useState(false);
  const [loading, setLoading] = useState(false);
  const [slow, setSlow] = useState(false);
  const [error, setError] = useState<{ title: string; body: string } | null>(null);
  const [selectedPet, setSelectedPet] = useState<Report | null>(null);
  const [kindFilter, setKindFilter] = useState<KindFilter>('All');
  const [speciesFilter, setSpeciesFilter] = useState<SpeciesFilter>('All');
  const [showList, setShowList] = useState(false);
  const [region, setRegion] = useState<Region>(WORLD_REGION);
  const [locating, setLocating] = useState(false);
  const [, setOwnVersion] = useState(0);

  const debounce = useRef<ReturnType<typeof setTimeout> | undefined>(undefined);
  const request = useRef<AbortController | null>(null);
  const centred = useRef(false);

  const moveTo = useCallback((next: Region) => {
    // Jump instead of flying there when the phone is set to reduce motion (spec 0015).
    AccessibilityInfo.isReduceMotionEnabled()
      .catch(() => false)
      .then((reduceMotion) => map.current?.animateToRegion(next, reduceMotion ? 0 : 500));
  }, []);

  const recenter = useCallback(
    (latitude: number, longitude: number) => {
      centred.current = true;
      moveTo({ latitude, longitude, latitudeDelta: CLOSE_DELTA, longitudeDelta: CLOSE_DELTA });
    },
    [moveTo],
  );

  const loadPets = useCallback(async () => {
    // The map moved or a filter changed: the older request is no longer useful (spec 0016).
    request.current?.abort();
    const controller = new AbortController();
    request.current = controller;
    const { signal } = controller;
    setError(null);
    setLoading(true);
    setSlow(false);
    try {
      const filterQuery =
        (kindFilter !== 'All' ? `&kind=${kindFilter}` : '') +
        (speciesFilter !== 'All' ? `&species=${speciesFilter}` : '');
      // The device id leaves out hidden posters (spec 0017). The map still works without it.
      const headers = await deviceHeaders().catch(() => ({}));
      const response = await apiFetchWithRetry(
        `/found-pets?${boundsQuery(regionBounds(region))}${filterQuery}`,
        { headers },
        { timeoutMs: LOAD_TIMEOUT_MS, onSlow: () => !signal.aborted && setSlow(true), signal },
      );
      const results: Report[] = await response.json();
      if (signal.aborted) return;
      setPets(results);
      setTruncated(response.headers.get('X-Truncated') === 'true');
      setLoadedOnce(true);
      // With no location to centre on, open on the newest report (spec 0009, criterion 1).
      if (!centred.current && results.length > 0) recenter(results[0].latitude, results[0].longitude);
    } catch (e) {
      if (!signal.aborted) setError(describeError(e, 'map'));
    } finally {
      if (!signal.aborted) {
        setLoading(false);
        setSlow(false);
      }
    }
  }, [kindFilter, speciesFilter, region, recenter]);

  // The latest version, for callbacks and effects that shouldn't run again whenever it changes.
  const latestLoad = useRef(loadPets);
  useEffect(() => {
    latestLoad.current = loadPets;
  }, [loadPets]);

  /** Centres on the user. Asks for permission only when they pressed the button. */
  const centreOnUser = useCallback(
    async (askIfNeeded: boolean): Promise<'done' | 'denied' | 'failed'> => {
      try {
        let { status } = await Location.getForegroundPermissionsAsync();
        if (status !== 'granted' && askIfNeeded) {
          status = (await Location.requestForegroundPermissionsAsync()).status;
        }
        if (status !== 'granted') return 'denied';
        const recent = await Location.getLastKnownPositionAsync({
          maxAge: MAX_POSITION_AGE_MS,
          requiredAccuracy: GOOD_ACCURACY_M * 10, // Plenty for centring a map.
        });
        const { latitude, longitude } = recent?.coords ?? (await currentPosition());
        recenter(latitude, longitude);
        return 'done';
      } catch {
        return 'failed';
      }
    },
    [recenter],
  );

  async function onLocatePress() {
    setLocating(true);
    const result = await centreOnUser(true);
    setLocating(false);
    if (result === 'denied') {
      Alert.alert('Location access is off', 'Turn on location for PawMap in Settings to see pets near you.', [
        { text: 'Not now', style: 'cancel' },
        { text: 'Open Settings', onPress: openAppSettings },
      ]);
    } else if (result === 'failed') {
      Alert.alert('Couldn’t find your location', 'Check that location is on, move near a window or outside, and try again.');
    }
  }

  function onRegionChangeComplete(next: Region) {
    setRegion(next);
    clearTimeout(debounce.current);
    debounce.current = setTimeout(() => latestLoad.current(), BOUNDS_DEBOUNCE_MS);
  }

  function onMapReady() {
    loadPets();
    centreOnUser(false);
    // Learn which reports are ours, for the owner actions in the details sheet (spec 0013).
    loadMyReports().catch(() => {});
  }

  function widen() {
    moveTo({
      ...region,
      latitudeDelta: Math.min(region.latitudeDelta * WIDEN, WORLD_REGION.latitudeDelta),
      longitudeDelta: Math.min(region.longitudeDelta * WIDEN, WORLD_REGION.longitudeDelta),
    });
  }

  function onPosterHidden(report: Report) {
    setSelectedPet(null);
    setPets((current) => current.filter((p) => p.id !== report.id));
    loadPets(); // Only the server knows which other reports are theirs.
  }

  useEffect(() => onOwnReportsChanged(() => setOwnVersion((v) => v + 1)), []);

  // Changing a filter reloads the visible area (spec 0012).
  const firstFilterRender = useRef(true);
  useEffect(() => {
    if (firstFilterRender.current) {
      firstFilterRender.current = false;
      return;
    }
    latestLoad.current();
  }, [kindFilter, speciesFilter]);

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
  const refresh = useRef(() => {});
  useEffect(() => {
    refresh.current = () => {
      if (!loadedOnce) return;
      loadPets();
      // Try again if the first attempt to find our own reports failed (spec 0015).
      if (!ownReportsLoaded()) loadMyReports().catch(() => {});
    };
  }, [loadedOnce, loadPets]);
  useEffect(() => {
    if (active) refresh.current();
  }, [active]);

  useEffect(
    () => () => {
      clearTimeout(debounce.current);
      request.current?.abort();
    },
    [],
  );

  const firstLoadFailed = error !== null && !loadedOnce;

  let banner: string | null = null;
  if (loading) banner = slow ? 'Connecting to PawMap… this can take up to a minute.' : 'Loading reports…';
  else if (error) banner = `Couldn’t refresh, so these are the last loaded reports. ${error.body}`;
  else if (loadedOnce && pets.length === 0) banner = 'No matching pets reported here recently.';
  else if (truncated) banner = `Showing the newest ${pets.length} reports. ${showList ? 'Use the filters' : 'Zoom in'} to see more.`;

  // "Loading reports…" comes up on every pan, so only the messages that say something new are read out.
  const spoken = firstLoadFailed ? `${error.title}. ${error.body}` : loading && !slow ? null : banner;
  useAnnounce(active ? spoken : null);
  // The list says this itself.
  const shownBanner = showList && !loading && !error && pets.length === 0 ? null : banner;

  return (
    <View style={styles.container}>
      <View
        style={StyleSheet.absoluteFill}
        // The list covers the map, so screen readers skip it.
        accessibilityElementsHidden={showList}
        importantForAccessibility={showList ? 'no-hide-descendants' : 'auto'}
      >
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
      </View>

      {firstLoadFailed ? (
        <View style={[StyleSheet.absoluteFill, styles.centered]}>
          <Text style={styles.stateTitle} accessibilityRole="header">
            {error.title}
          </Text>
          <Text style={styles.stateBody}>{error.body}</Text>
          <Pressable
            style={styles.retryButton}
            onPress={loadPets}
            accessibilityRole="button"
            accessibilityLabel="Retry loading the map"
          >
            <Text style={styles.retryButtonText}>Retry</Text>
          </Pressable>
        </View>
      ) : (
        <>
          <View
            style={[styles.overlay, showList && styles.overlayList, { paddingTop: insets.top + 8 }]}
            pointerEvents="box-none"
          >
            <View style={styles.filterArea} pointerEvents="box-none">
              <FilterRow options={KIND_FILTERS} value={kindFilter} onChange={setKindFilter} label="Show" />
              <FilterRow options={SPECIES_FILTERS} value={speciesFilter} onChange={setSpeciesFilter} label="Species" />
              {/* Under the chips, so it moves down when large text makes them wrap (spec 0015). */}
              {shownBanner && (
                <View style={styles.banner} accessibilityLiveRegion="polite" pointerEvents="none">
                  {loading && <ActivityIndicator size="small" color={colors.onPrimary} />}
                  <Text style={styles.bannerText}>{shownBanner}</Text>
                </View>
              )}
            </View>
            {showList && (
              <ReportList
                reports={pets}
                loading={loading}
                onOpen={setSelectedPet}
                onWiden={region.latitudeDelta < WORLD_REGION.latitudeDelta * 0.8 ? widen : undefined}
              />
            )}
          </View>

          <View style={styles.bottomRow} pointerEvents="box-none">
            <Pressable
              style={styles.floatingButton}
              onPress={() => setShowList((v) => !v)}
              accessibilityRole="button"
              accessibilityLabel={showList ? 'Show the map' : 'Show reports as a list'}
            >
              <Text style={styles.floatingButtonText}>{showList ? 'Map' : 'List'}</Text>
            </Pressable>
            <Pressable
              style={styles.floatingButton}
              onPress={onLocatePress}
              disabled={locating}
              accessibilityRole="button"
              accessibilityLabel="Show my location"
              accessibilityState={{ busy: locating, disabled: locating }}
            >
              <Text style={styles.floatingButtonText}>{locating ? 'Locating…' : '◎ My location'}</Text>
            </Pressable>
          </View>
        </>
      )}

      <ReportDetails report={selectedPet} onClose={() => setSelectedPet(null)} onPosterHidden={onPosterHidden} />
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

const styles = StyleSheet.create({
  container: {
    flex: 1,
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
  overlay: {
    ...StyleSheet.absoluteFill,
  },
  overlayList: {
    backgroundColor: colors.background,
  },
  filterArea: {
    paddingHorizontal: 12,
    gap: 8,
  },
  bottomRow: {
    position: 'absolute',
    left: 16,
    right: 16,
    bottom: 16,
    flexDirection: 'row',
    flexWrap: 'wrap',
    justifyContent: 'space-between',
    gap: 8,
  },
  floatingButton: {
    minWidth: MIN_TOUCH,
    alignItems: 'center',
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
  floatingButtonText: {
    fontSize: 15,
    fontWeight: '600',
    color: colors.primary,
  },
});
