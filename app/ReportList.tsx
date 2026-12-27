import { FlatList, Pressable, StyleSheet, Text, View } from 'react-native';
import PetPhoto from './PetPhoto';
import { reportTitle, timeAgo, type Report } from './reports';
import { colors, MIN_TOUCH } from './theme';

/** The reports in the current map area as a list, for anyone who can't use the map (spec 0018). */
export default function ReportList({
  reports,
  loading,
  onOpen,
  onWiden,
}: {
  reports: Report[];
  loading: boolean;
  onOpen: (report: Report) => void;
  /** Left out when the area is already as wide as it gets. */
  onWiden?: () => void;
}) {
  return (
    <FlatList
      data={reports}
      keyExtractor={(r) => String(r.id)}
      contentContainerStyle={styles.list}
      ListEmptyComponent={loading ? null : <Text style={styles.empty}>No matching pets reported here recently.</Text>}
      ListFooterComponent={
        onWiden ? (
          <Pressable onPress={onWiden} style={styles.widen} accessibilityRole="button">
            <Text style={styles.widenText}>Search a wider area</Text>
          </Pressable>
        ) : null
      }
      renderItem={({ item }) => {
        const age = `Reported ${timeAgo(item.createdAt).toLowerCase()}`;
        return (
          <Pressable
            style={styles.row}
            onPress={() => onOpen(item)}
            accessibilityRole="button"
            accessibilityLabel={[reportTitle(item), age, item.comment].filter(Boolean).join('. ')}
          >
            <PetPhoto url={item.photoUrl} size="thumb" style={styles.thumb} />
            <View style={styles.body}>
              <Text style={[styles.title, item.kind === 'Lost' && styles.lost]}>{reportTitle(item)}</Text>
              <Text style={styles.age}>{age}</Text>
              {item.comment && (
                <Text style={styles.comment} numberOfLines={2}>
                  {item.comment}
                </Text>
              )}
            </View>
          </Pressable>
        );
      }}
    />
  );
}

const styles = StyleSheet.create({
  // Room at the end for the buttons that float over the list.
  list: { gap: 12, padding: 12, paddingBottom: 96 },
  row: { flexDirection: 'row', gap: 12, padding: 8, borderRadius: 10, borderWidth: 1, borderColor: colors.border },
  thumb: { width: 72, height: 72, borderRadius: 8, backgroundColor: colors.surface },
  body: { flex: 1, gap: 4 },
  title: { fontSize: 16, fontWeight: '700', color: colors.text },
  lost: { color: colors.lost },
  age: { fontSize: 14, color: colors.textMuted },
  comment: { fontSize: 14, color: colors.text },
  empty: { fontSize: 16, color: colors.textSecondary, textAlign: 'center', marginTop: 24 },
  widen: { minHeight: MIN_TOUCH, alignItems: 'center', justifyContent: 'center' },
  widenText: { fontSize: 16, fontWeight: '600', color: colors.primary },
});
