import { useCallback, useEffect, useState } from 'react';
import { ActivityIndicator, Alert, FlatList, Modal, Pressable, StyleSheet, Text, View } from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import { describeError } from './errors';
import { confirmOwnerAction } from './ownerActions';
import PetPhoto from './PetPhoto';
import { loadMyReports, reportTitle, showHiddenPosters, type Report } from './reports';
import { colors, MIN_TOUCH } from './theme';

export function reportStatus(report: Report) {
  if (report.hidden) return 'Hidden for review';
  if (report.status === 'Reunited') return 'Reunited 🎉';
  return report.listed === false ? 'No longer on the map' : 'On the map';
}

export default function MyReportsScreen({ visible, onClose }: { visible: boolean; onClose: () => void }) {
  const insets = useSafeAreaInsets();
  const [reports, setReports] = useState<Report[] | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [busyId, setBusyId] = useState<number | null>(null);
  const [more, setMore] = useState(false);
  const [loadingMore, setLoadingMore] = useState(false);

  const load = useCallback(async () => {
    setError(null);
    try {
      const page = await loadMyReports();
      setReports(page.reports);
      setMore(page.more);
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

  async function loadMore() {
    const last = reports?.at(-1);
    if (!last || loadingMore) return;
    setLoadingMore(true);
    try {
      const page = await loadMyReports(last.id);
      setReports((current) => [...(current ?? []), ...page.reports]);
      setMore(page.more);
    } catch (e) {
      const { title, body } = describeError(e, 'load');
      Alert.alert(title, body);
    } finally {
      setLoadingMore(false);
    }
  }

  async function showPostersAgain() {
    try {
      await showHiddenPosters();
      Alert.alert('Done', 'Reports from everyone show on the map again.');
    } catch (e) {
      const { title, body } = describeError(e, 'showPosters');
      Alert.alert(title, body);
    }
  }

  async function act(action: 'reunited' | 'delete', report: Report) {
    setBusyId(report.id);
    if (await confirmOwnerAction(action, report)) {
      // Changed here instead of loading again, which would go back to the first page.
      setReports((current) =>
        action === 'delete'
          ? (current?.filter((r) => r.id !== report.id) ?? null)
          : (current?.map((r) => (r.id === report.id ? { ...r, status: 'Reunited' } : r)) ?? null),
      );
    }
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
            style={styles.listBox}
            contentContainerStyle={styles.list}
            ListFooterComponent={
              more ? (
                <Pressable onPress={loadMore} disabled={loadingMore} style={styles.touch} accessibilityRole="button">
                  {loadingMore ? <ActivityIndicator /> : <Text style={styles.link}>Show more</Text>}
                </Pressable>
              ) : null
            }
            renderItem={({ item }) => {
              const reunited = item.status === 'Reunited';
              const busy = busyId === item.id;
              return (
                <View style={styles.row}>
                  <PetPhoto url={item.photoUrl} size="thumb" style={styles.thumb} />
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
                        <Pressable onPress={() => void act('reunited', item)} style={styles.touch} accessibilityRole="button">
                          <Text style={styles.link}>Mark reunited</Text>
                        </Pressable>
                      )}
                      {!busy && (
                        <Pressable onPress={() => void act('delete', item)} style={styles.touch} accessibilityRole="button">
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

        <Pressable onPress={showPostersAgain} style={styles.touch} accessibilityRole="button">
          <Text style={styles.link}>Show hidden posters again</Text>
        </Pressable>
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
  listBox: { flex: 1 },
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
