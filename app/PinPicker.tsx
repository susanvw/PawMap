import { useEffect, useRef } from 'react';
import { StyleSheet } from 'react-native';
import MapView, { Marker } from 'react-native-maps';
import type { Coordinates } from './location';
import { PIN_ANCHOR, PIN_OFFSET, PINS } from './pins';
import type { ReportKind } from './reports';

// Where the map starts when there's no GPS fix: South Africa.
const FALLBACK_REGION = { latitude: -29, longitude: 24, latitudeDelta: 12, longitudeDelta: 12 };
const PIN_DELTA = 0.01;

const around = ({ latitude, longitude }: Coordinates) => ({
  latitude,
  longitude,
  latitudeDelta: PIN_DELTA,
  longitudeDelta: PIN_DELTA,
});

/** Map for placing or correcting a report's pin (specs 0012, 0016). */
export default function PinPicker({
  kind,
  pin,
  centre,
  onChange,
  label,
}: {
  kind: ReportKind;
  pin: Coordinates | null;
  /** Where to look first. Not a pin: the user still has to choose. */
  centre: Coordinates | null;
  onChange: (c: Coordinates) => void;
  label: string;
}) {
  const map = useRef<MapView>(null);
  const start = pin ?? centre;
  const centred = useRef(start !== null);

  // Zoom in once, when the first position arrives; after that the user pans freely.
  useEffect(() => {
    if (start && !centred.current) {
      centred.current = true;
      map.current?.animateToRegion(around(start), 300);
    }
  }, [start]);

  return (
    <MapView
      ref={map}
      style={styles.map}
      initialRegion={start ? around(start) : FALLBACK_REGION}
      onPress={(e) => onChange(e.nativeEvent.coordinate)}
      toolbarEnabled={false}
      accessibilityLabel={label}
    >
      {pin && (
        <Marker
          coordinate={pin}
          draggable
          image={PINS[kind]}
          anchor={PIN_ANCHOR}
          centerOffset={PIN_OFFSET}
          onDragEnd={(e) => onChange(e.nativeEvent.coordinate)}
        />
      )}
    </MapView>
  );
}

const styles = StyleSheet.create({
  map: { height: 220, borderRadius: 12 },
});
