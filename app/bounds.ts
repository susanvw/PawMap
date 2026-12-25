import type { Region } from 'react-native-maps';

export type Bounds = { minLat: number; minLng: number; maxLat: number; maxLng: number };

const clamp = (value: number, min: number, max: number) => Math.min(max, Math.max(min, value));
const wrapLng = (lng: number) => (lng < -180 ? lng + 360 : lng > 180 ? lng - 360 : lng);

/**
 * The area a map region covers, as coordinates the API accepts. When the region crosses the
 * 180° meridian, minLng is greater than maxLng (spec 0015).
 */
export function regionBounds(r: Region): Bounds {
  const wholeWorld = r.longitudeDelta >= 360;
  return {
    minLat: clamp(r.latitude - r.latitudeDelta / 2, -90, 90),
    maxLat: clamp(r.latitude + r.latitudeDelta / 2, -90, 90),
    minLng: wholeWorld ? -180 : wrapLng(r.longitude - r.longitudeDelta / 2),
    maxLng: wholeWorld ? 180 : wrapLng(r.longitude + r.longitudeDelta / 2),
  };
}

export function boundsQuery(b: Bounds) {
  return Object.entries(b)
    .map(([k, v]) => `${k}=${v.toFixed(5)}`)
    .join('&');
}
