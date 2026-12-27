import * as Location from 'expo-location';

export type Coordinates = { latitude: number; longitude: number };
/** Accuracy is the radius of uncertainty in metres. */
export type Position = Coordinates & { accuracy: number | null };

export const LOCATION_TIMEOUT_MS = 20_000;
/** Above this, a pin can be on the wrong street, so the user is asked to check it (spec 0016). */
export const GOOD_ACCURACY_M = 50;

export function isPoor(position: Position) {
  return position.accuracy != null && position.accuracy > GOOD_ACCURACY_M;
}

/** A high-accuracy position. Rejects when there is no fix in time, for example indoors (spec 0016). */
export async function currentPosition(): Promise<Position> {
  let timer: ReturnType<typeof setTimeout> | undefined;
  try {
    const { coords } = await Promise.race([
      Location.getCurrentPositionAsync({ accuracy: Location.Accuracy.High }),
      new Promise<never>((_, reject) => {
        timer = setTimeout(() => reject(new Error('No position in time')), LOCATION_TIMEOUT_MS);
      }),
    ]);
    return { latitude: coords.latitude, longitude: coords.longitude, accuracy: coords.accuracy };
  } finally {
    clearTimeout(timer);
  }
}
