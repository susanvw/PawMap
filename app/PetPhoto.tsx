import { useState } from 'react';
import { Image, StyleSheet, Text, View, type ImageStyle, type StyleProp } from 'react-native';
import { photoUri, type PhotoSize } from './config';
import { colors } from './theme';

/**
 * A report's photo in a suitable size. Falls back to the stored photo, then to a message
 * (spec 0016). Give it a key when the photo can change.
 */
export default function PetPhoto({
  url,
  size,
  style,
  label,
}: {
  url: string;
  size: PhotoSize;
  style: StyleProp<ImageStyle>;
  /** Leave out when the text next to the photo already says what it is. */
  label?: string;
}) {
  const sources = [...new Set([photoUri(url, size), photoUri(url)])];
  const [failed, setFailed] = useState(0);

  if (failed >= sources.length) {
    return (
      <View style={[style, styles.missing]}>
        <Text style={styles.text}>{size === 'thumb' ? 'No photo' : 'Photo unavailable'}</Text>
      </View>
    );
  }
  return (
    <Image
      source={{ uri: sources[failed] }}
      style={style}
      onError={() => setFailed((n) => n + 1)}
      accessible={!!label}
      accessibilityLabel={label}
      accessibilityIgnoresInvertColors
    />
  );
}

const styles = StyleSheet.create({
  missing: { alignItems: 'center', justifyContent: 'center', backgroundColor: colors.surface },
  text: { fontSize: 14, color: colors.textSecondary, textAlign: 'center' },
});
