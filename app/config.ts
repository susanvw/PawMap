// The API address comes from EXPO_PUBLIC_API_URL, which eas.json sets per build
// profile (the Render URL for preview and production builds).
//
// For local development, leave it unset and update the fallback to your machine's
// LAN IP so the app works on a real device (localhost on the phone is not the same
// as localhost on your dev machine). Find yours with `ipconfig getifaddr en0` (Mac)
// or `ipconfig` (Windows). You can also point a dev session at Render with
// `EXPO_PUBLIC_API_URL=https://pawmap-svw-api.onrender.com npx expo start`.
export const API_URL = process.env.EXPO_PUBLIC_API_URL ?? 'http://192.168.1.103:5288';

export type PhotoSize = 'thumb' | 'detail';
// In pixels, enough for a sharp phone screen. c_limit never enlarges a small photo.
const PHOTO_SIZES: Record<PhotoSize, string> = {
  thumb: 'c_fill,w_216,h_216,q_auto',
  detail: 'c_limit,w_1200,h_1200,q_auto',
};

/**
 * The address to load a photo from. Photos on Cloudinary come back as full URLs and can be resized
 * there (spec 0016); locally stored ones are paths on the API. Without a size: as stored.
 */
export function photoUri(photoUrl: string, size?: PhotoSize) {
  if (!/^https?:\/\//.test(photoUrl)) return `${API_URL}${photoUrl}`;
  return size
    ? photoUrl.replace(/^(https:\/\/res\.cloudinary\.com\/[^/]+\/image\/upload\/)/, `$1${PHOTO_SIZES[size]}/`)
    : photoUrl;
}

// PawMap's pages on the svwdesign.com website (spec 0011). Their HTML is in
// public/pawmap/ in the website repository.
export const PRIVACY_URL = 'https://svwdesign.com/pawmap/privacy/';
export const SUPPORT_URL = 'https://svwdesign.com/pawmap/support/';
export const TERMS_URL = 'https://svwdesign.com/pawmap/terms/';
export const SUPPORT_EMAIL = 'susan@svwdesign.com';
