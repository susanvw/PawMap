import { Alert } from 'react-native';
import { describeError } from './errors';
import { deleteReport, markReunited, type Report } from './reports';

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

