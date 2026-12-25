import { useCallback, useEffect, useState } from 'react';
import { ActivityIndicator, Alert, FlatList, Image, Modal, Pressable, StyleSheet, Text, View } from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import { photoUri } from './config';
import { describeError } from './errors';
import { deleteReport, loadMyReports, markReunited, reportTitle, type Report } from './reports';
import { colors, MIN_TOUCH } from './theme';

/** Confirms, then marks a report reunited or deletes it (spec 0013). Resolves true when done. */
export function confirmOwnerAction(action: 'reunited' | 'delete', report: Report): Promise<boolean> {
  const reunited = action === 'reunited';
  return new Promise((resolve) => {
    Alert.alert(
      reunited ? 'Mark as reunited?' : 'Delete this report?',
      reunited
        ? 'The report leaves the map and your contact details stop being shown. This can’t be undone.'
        : 'The report and its photo are removed for good.',
      [
        { text: 'Cancel', style: 'cancel', onPress: () => resolve(false) },
        {
          text: reunited ? 'Mark reunited' : 'Delete',
          style: reunited ? 'default' : 'destructive',
          onPress: async () => {
            try {
              if (reunited) await markReunited(report.id);
              else await deleteReport(report.id);
              resolve(true);
            } catch (error) {
              const { title, body } = describeError(error, reunited ? 'reunite' : 'delete');
              Alert.alert(title, body);
              resolve(false);
            }
          },
        },
      ],
      { cancelable: true, onDismiss: () => resolve(false) },
    );
  });
}

// The map shows found reports for 30 days and lost ones for 60 (specs 0009, 0012).
const LISTED_DAYS = { Found: 30, Lost: 60 };

export function reportStatus(report: Report, now = Date.now()) {
  if (report.hidden) return 'Hidden for review';
  if (report.status === 'Reunited') return 'Reunited 🎉';
  const ageDays = (now - new Date(report.createdAt).getTime()) / 86_400_000;
  return ageDays > LISTED_DAYS[report.kind] ? 'No longer on the map' : 'On the map';
}

export default function MyReportsScreen({ visible, onClose }: { visible: boolean; onClose: () => void }) {
  const insets = useSafeAreaInsets();
  const [reports, setReports] = useState<Report[] | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [busyId, setBusyId] = useState<number | null>(null);

  const load = useCallback(async () => {
    setError(null);
    try {
      setReports(await loadMyReports());
    } catch (e) {
      setError(describeError(e, 'load').body);
    }
  }, []);

  useEffect(() => {
    if (visible) {
      setReports(null);
      load();
    }
  }, [visible, load]);

  async function act(action: 'reunited' | 'delete', report: Report) {
    setBusyId(report.id);
    if (await confirmOwnerAction(action, report)) await load();
    setBusyId(null);
  }

  return (
    <Modal visible={visible} animationType="slide" presentationStyle="pageSheet" onRequestClose={onClose}>
      <View style={[styles.container, { paddingBottom: insets.bottom + 16 }]}>
        <View style={styles.header}>
          <Text style={styles.title} accessibilityRole="header">
            My reports
          </Text>
          <Pressable onPress={onClose} style={styles.touch} accessibilityRole="button" accessibilityLabel="Close">
            <Text style={styles.closeX}>✕</Text>
          </Pressable>
        </View>

        {reports === null && !error && <ActivityIndicator style={styles.state} />}
        {error && (
          <View style={styles.state}>
            <Text style={styles.muted}>{error}</Text>
            <Pressable onPress={load} style={styles.touch} accessibilityRole="button">
              <Text style={styles.link}>Try again</Text>
            </Pressable>
          </View>
        )}
        {reports?.length === 0 && (
          <Text style={[styles.muted, styles.state]}>
            Reports you post from this phone show up here, so you can mark them reunited or delete them.
          </Text>
        )}

        {reports && reports.length > 0 && (
          <FlatList
            data={reports}
            keyExtractor={(r) => String(r.id)}
            contentContainerStyle={styles.list}
            renderItem={({ item }) => {
              const reunited = item.status === 'Reunited';
              const busy = busyId === item.id;
              return (
                <View style={styles.row}>
                  <Image source={{ uri: photoUri(item.photoUrl) }} style={styles.thumb} accessibilityIgnoresInvertColors />
                  <View style={styles.rowBody}>
                    <Text style={[styles.rowTitle, item.kind === 'Lost' && styles.lost]}>{reportTitle(item)}</Text>
                    <Text style={styles.muted}>
                      {new Date(item.createdAt).toLocaleDateString()} · {reportStatus(item)}
                    </Text>
                    {item.hidden && (
                      <Text style={styles.muted}>
                        People flagged this report, so only you can see it until we’ve checked it. You can still delete it.
                      </Text>
                    )}
                    <View style={styles.actions}>
                      {busy && <ActivityIndicator size="small" />}
                      {!busy && !reunited && !item.hidden && (
                        <Pressable onPress={() => act('reunited', item)} style={styles.touch} accessibilityRole="button">
                          <Text style={styles.link}>Mark reunited</Text>
                        </Pressable>
                      )}
                      {!busy && (
                        <Pressable onPress={() => act('delete', item)} style={styles.touch} accessibilityRole="button">
                          <Text style={styles.delete}>Delete</Text>
                        </Pressable>
                      )}
                    </View>
                  </View>
                </View>
              );
            }}
          />
        )}
      </View>
    </Modal>
  );
}

const styles = StyleSheet.create({
  container: { flex: 1, padding: 24, gap: 12, backgroundColor: colors.background },
  header: { flexDirection: 'row', justifyContent: 'space-between', alignItems: 'center' },
  title: { fontSize: 22, fontWeight: '700', color: colors.text },
  closeX: { fontSize: 22, color: colors.textSecondary },
  state: { marginTop: 32, alignItems: 'center', gap: 8, textAlign: 'center' },
  muted: { fontSize: 14, color: colors.textMuted },
  list: { gap: 12 },
  row: { flexDirection: 'row', gap: 12, padding: 8, borderRadius: 10, borderWidth: 1, borderColor: colors.border },
  thumb: { width: 72, height: 72, borderRadius: 8, backgroundColor: colors.border },
  rowBody: { flex: 1, gap: 4 },
  rowTitle: { fontSize: 16, fontWeight: '700', color: colors.text },
  lost: { color: colors.lost },
  actions: { flexDirection: 'row', gap: 20 },
  touch: { minHeight: MIN_TOUCH, minWidth: MIN_TOUCH, justifyContent: 'center', alignItems: 'center' },
  link: { fontSize: 15, fontWeight: '600', color: colors.primary },
  delete: { fontSize: 15, fontWeight: '600', color: colors.error },
});
