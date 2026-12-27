import type { ReportKind } from './reports';

// Lost and found pins differ in symbol as well as colour (spec 0015). The tip marks the spot:
// Google Maps uses the anchor, Apple Maps the offset from the image's centre.
export const PINS: Record<ReportKind, number> = {
  Lost: require('./assets/pin-lost.png'),
  Found: require('./assets/pin-found.png'),
};
export const PIN_ANCHOR = { x: 0.5, y: 1 };
export const PIN_OFFSET = { x: 0, y: -21 };
