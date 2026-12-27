import { useEffect, useState } from 'react';
import { ActivityIndicator, Alert, Modal, Pressable, ScrollView, StyleSheet, Text, View } from 'react-native';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import { useAnnounce } from './announce';
import { ApiError, apiFetch, LOAD_TIMEOUT_MS } from './api';
import { PRIVACY_URL, SUPPORT_URL, TERMS_URL } from './config';
import { getDeviceId } from './deviceId';
import { describeError } from './errors';
import { openContact, openPage } from './links';
import { confirmOwnerAction } from './ownerActions';
import PetPhoto from './PetPhoto';
import { hidePoster, isOwnReport, loadReport, reportTitle, timeAgo, type Report } from './reports';
import { colors, MIN_TOUCH } from './theme';

const FLAG_REASONS: { key: string; label: string }[] = [
  { key: 'Spam', label: 'Spam or fake' },
  { key: 'Inappropriate', label: 'Inappropriate photo' },
  { key: 'WrongLocation', label: 'Wrong location' },
  { key: 'Other', label: 'Other' },
];

/** One report, opened from its pin or from the list. */
export default function ReportDetails({
  report,
  onClose,
  onPosterHidden,
}: {
  report: Report | null;
  onClose: () => void;
  onPosterHidden: (report: Report) => void;
}) {
  return (
    <Modal visible={report !== null} animationType="slide" presentationStyle="pageSheet" onRequestClose={onClose}>
      {report && <Details key={report.id} report={report} onClose={onClose} onPosterHidden={onPosterHidden} />}
    </Modal>
  );
}

function Details({
  report,
  onClose,
  onPosterHidden,
}: {
  report: Report;
  onClose: () => void;
  onPosterHidden: (report: Report) => void;
}) {
  const insets = useSafeAreaInsets();
  return (
    <ScrollView contentContainerStyle={styles.details}>
      <View style={styles.detailsHeader}>
        <Text style={[styles.detailsSpecies, report.kind === 'Lost' && styles.lostText]} accessibilityRole="header">
          {reportTitle(report)}
        </Text>
        <Pressable onPress={onClose} style={styles.touch} accessibilityRole="button" accessibilityLabel="Close">
          <Text style={styles.closeX}>✕</Text>
        </Pressable>
      </View>
      <PetPhoto
        url={report.photoUrl}
        size="detail"
        style={styles.detailsPhoto}
        label={`Photo of the ${report.kind.toLowerCase()} ${report.species.toLowerCase()}`}
      />
      {report.comment && <Text style={styles.detailsComment}>{report.comment}</Text>}
      <Text style={styles.detailsTimestamp}>
        Reported {timeAgo(report.createdAt)} · {new Date(report.createdAt).toLocaleString()}
      </Text>
      <Contact report={report} />
      {isOwnReport(report.id) ? (
        <View style={styles.ownerRow}>
          <Text style={styles.detailsTimestamp}>You posted this report.</Text>
          <Pressable onPress={() => confirmOwnerAction('reunited', report)} accessibilityRole="button" style={styles.touch}>
            <Text style={styles.link}>Mark reunited</Text>
          </Pressable>
          <Pressable onPress={() => confirmOwnerAction('delete', report)} accessibilityRole="button" style={styles.touch}>
            <Text style={[styles.link, styles.deleteText]}>Delete</Text>
          </Pressable>
        </View>
      ) : (
        <>
          <ReportProblem petId={report.id} />
          <HidePoster report={report} onHidden={onPosterHidden} />
        </>
      )}
      <View style={styles.ownerRow}>
        <Pressable onPress={() => openPage(SUPPORT_URL)} accessibilityRole="link" style={styles.touch}>
          <Text style={styles.privacyLink}>Help</Text>
        </Pressable>
        <Pressable onPress={() => openPage(PRIVACY_URL)} accessibilityRole="link" style={styles.touch}>
          <Text style={styles.privacyLink}>Privacy</Text>
        </Pressable>
        <Pressable onPress={() => openPage(TERMS_URL)} accessibilityRole="link" style={styles.touch}>
          <Text style={styles.privacyLink}>Terms</Text>
        </Pressable>
      </View>
      <Pressable
        style={[styles.closeButton, { marginBottom: insets.bottom }]}
        onPress={onClose}
        accessibilityRole="button"
        accessibilityLabel="Close"
      >
        <Text style={styles.closeButtonText}>Close</Text>
      </Pressable>
    </ScrollView>
  );
}

/** Loads the contact details, which the map list leaves out (spec 0016). */
function Contact({ report }: { report: Report }) {
  const none = report.hasContact === false;
  const [loaded, setLoaded] = useState<Report | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [attempt, setAttempt] = useState(0);

  useEffect(() => {
    if (none) return;
    const controller = new AbortController();
    loadReport(report.id, controller.signal)
      .then((full) => !controller.signal.aborted && setLoaded(full))
      .catch((e) => {
        if (controller.signal.aborted) return;
        const gone = e instanceof ApiError && e.status === 404;
        setError(gone ? 'This report has been removed.' : describeError(e, 'map').body);
      });
    return () => controller.abort();
  }, [report.id, none, attempt]);

  if (none) return <ContactButtons report={report} />;
  if (loaded) return <ContactButtons report={loaded} />;
  if (error) {
    return (
      <View>
        <Text style={styles.flagError} accessibilityLiveRegion="polite">
          Couldn’t load the contact details. {error}
        </Text>
        <Pressable
          onPress={() => {
            setError(null);
            setAttempt((n) => n + 1);
          }}
          accessibilityRole="button"
          style={styles.touch}
        >
          <Text style={styles.link}>Try again</Text>
        </Pressable>
      </View>
    );
  }
  return <ActivityIndicator accessibilityLabel="Loading contact details" />;
}

/** Call, text or email the person who posted (spec 0014). */
function ContactButtons({ report }: { report: Report }) {
  const subject = `About the ${report.kind.toLowerCase()} ${report.species.toLowerCase()} on PawMap`;
  if (!report.contactPhone && !report.contactEmail) {
    return (
      <Text style={styles.detailsTimestamp}>No contact details. Check back here or with local shelters.</Text>
    );
  }
  const phone = report.contactPhone?.replace(/[^0-9+]/g, '');
  const buttons: { label: string; url: string }[] = [];
  if (phone) {
    buttons.push({ label: 'Call', url: `tel:${phone}` });
    buttons.push({ label: 'Text', url: `sms:${phone}` });
  }
  if (report.contactEmail) {
    buttons.push({ label: 'Email', url: `mailto:${report.contactEmail}?subject=${encodeURIComponent(subject)}` });
  }
  return (
    <View style={styles.contactRow}>
      {buttons.map((b) => (
        <Pressable
          key={b.label}
          style={styles.contactButton}
          onPress={() => openContact(b.label, b.url)}
          accessibilityRole="button"
          accessibilityLabel={`${b.label} the person who posted`}
        >
          <Text style={styles.contactButtonText}>{b.label}</Text>
        </Pressable>
      ))}
    </View>
  );
}

/** Stops showing this poster's reports on this phone (spec 0017). */
function HidePoster({ report, onHidden }: { report: Report; onHidden: (report: Report) => void }) {
  const [busy, setBusy] = useState(false);

  async function hide() {
    setBusy(true);
    try {
      await hidePoster(report.id);
      onHidden(report);
    } catch (e) {
      setBusy(false);
      const { title, body } = describeError(e, 'hidePoster');
      Alert.alert(title, body);
    }
  }

  function confirm() {
    Alert.alert(
      'Hide this poster’s reports?',
      'You won’t see anything they post, now or later. They aren’t told, and other people still see their reports. You can undo this in My reports.',
      [
        { text: 'Cancel', style: 'cancel' },
        { text: 'Hide', style: 'destructive', onPress: hide },
      ],
    );
  }

  return (
    <Pressable onPress={confirm} disabled={busy} accessibilityRole="button" style={styles.touch}>
      {busy ? <ActivityIndicator /> : <Text style={styles.link}>Hide this poster’s reports</Text>}
    </Pressable>
  );
}

/** "Report a problem" on a report (spec 0007). */
function ReportProblem({ petId }: { petId: number }) {
  const [state, setState] = useState<'idle' | 'choosing' | 'sending' | 'sent'>('idle');
  const [errorText, setErrorText] = useState<string | null>(null);

  useAnnounce(state === 'sent' ? 'Thanks for letting us know. We’ll review this report.' : errorText);

  async function send(reason: string) {
    setState('sending');
    setErrorText(null);
    try {
      await apiFetch(
        `/found-pets/${petId}/flags`,
        {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ reason, deviceId: await getDeviceId() }),
        },
        { timeoutMs: LOAD_TIMEOUT_MS },
      );
      setState('sent');
    } catch (error) {
      setErrorText(describeError(error, 'flag').body);
      setState('choosing');
    }
  }

  if (state === 'sent') {
    return (
      <Text style={styles.detailsTimestamp} accessibilityLiveRegion="polite">
        Thanks for letting us know. We’ll review this report.
      </Text>
    );
  }

  if (state === 'idle') {
    return (
      <Pressable onPress={() => setState('choosing')} accessibilityRole="button" style={styles.touch}>
        <Text style={styles.link}>Report a problem</Text>
      </Pressable>
    );
  }

  return (
    <View style={styles.flagBox}>
      <Text style={styles.flagTitle}>What’s wrong with this report?</Text>
      {FLAG_REASONS.map((r) => (
        <Pressable
          key={r.key}
          style={styles.flagOption}
          onPress={() => send(r.key)}
          disabled={state === 'sending'}
          accessibilityRole="button"
          accessibilityLabel={r.label}
        >
          <Text style={styles.flagOptionText}>{r.label}</Text>
        </Pressable>
      ))}
      {state === 'sending' && <ActivityIndicator />}
      {errorText && <Text style={styles.flagError}>{errorText}</Text>}
      <Pressable onPress={() => setState('idle')} accessibilityRole="button" style={styles.touch}>
        <Text style={styles.link}>Cancel</Text>
      </Pressable>
    </View>
  );
}

const styles = StyleSheet.create({
  details: {
    flexGrow: 1,
    padding: 24,
    gap: 12,
    backgroundColor: colors.background,
  },
  detailsHeader: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
  },
  closeX: {
    fontSize: 22,
    color: colors.textSecondary,
  },
  detailsPhoto: {
    width: '100%',
    height: 280,
    borderRadius: 12,
    backgroundColor: colors.surface,
  },
  detailsSpecies: {
    flexShrink: 1,
    fontSize: 22,
    fontWeight: '700',
    color: colors.text,
  },
  lostText: {
    color: colors.lost,
  },
  detailsComment: {
    fontSize: 16,
    color: colors.text,
  },
  detailsTimestamp: {
    fontSize: 14,
    color: colors.textMuted,
  },
  contactRow: {
    flexDirection: 'row',
    gap: 10,
  },
  contactButton: {
    flex: 1,
    paddingVertical: 12,
    borderRadius: 10,
    alignItems: 'center',
    borderWidth: 1,
    borderColor: colors.primary,
  },
  contactButtonText: {
    fontSize: 16,
    fontWeight: '700',
    color: colors.primary,
  },
  ownerRow: {
    flexDirection: 'row',
    flexWrap: 'wrap',
    alignItems: 'center',
    gap: 16,
  },
  deleteText: {
    color: colors.error,
  },
  privacyLink: {
    fontSize: 13,
    color: colors.textSecondary,
    textDecorationLine: 'underline',
  },
  touch: {
    minHeight: MIN_TOUCH,
    minWidth: MIN_TOUCH,
    justifyContent: 'center',
    alignItems: 'center',
    alignSelf: 'flex-start',
  },
  link: {
    fontSize: 15,
    fontWeight: '600',
    color: colors.primary,
  },
  flagBox: {
    gap: 8,
    padding: 12,
    borderRadius: 10,
    borderWidth: 1,
    borderColor: colors.border,
  },
  flagTitle: {
    fontSize: 16,
    fontWeight: '700',
    color: colors.text,
  },
  flagOption: {
    minHeight: MIN_TOUCH,
    justifyContent: 'center',
    paddingVertical: 10,
    paddingHorizontal: 12,
    borderRadius: 8,
    backgroundColor: colors.background,
    borderWidth: 1,
    borderColor: colors.inputBorder,
  },
  flagOptionText: {
    fontSize: 15,
    color: colors.text,
  },
  flagError: {
    fontSize: 14,
    color: colors.error,
  },
  closeButton: {
    marginTop: 'auto',
    backgroundColor: colors.primary,
    paddingVertical: 16,
    borderRadius: 10,
    alignItems: 'center',
  },
  closeButtonText: {
    color: colors.onPrimary,
    fontSize: 18,
    fontWeight: '700',
  },
});
