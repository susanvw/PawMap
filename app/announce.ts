import { useEffect } from 'react';
import { AccessibilityInfo, Platform } from 'react-native';

/**
 * Reads a status message aloud when it changes. Android does this through
 * accessibilityLiveRegion, which iOS doesn't support (spec 0015).
 */
export function useAnnounce(message: string | null) {
  useEffect(() => {
    if (message && Platform.OS === 'ios') AccessibilityInfo.announceForAccessibility(message);
  }, [message]);
}
