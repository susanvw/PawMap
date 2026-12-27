import { ApiError } from './api';
import { SUPPORT_EMAIL } from './config';
import { DeviceIdError } from './deviceId';

/** What the user was doing when a request failed, so the message fits (spec 0015). */
export type FailedAction = 'report' | 'flag' | 'reunite' | 'delete' | 'load' | 'map' | 'hidePoster' | 'showPosters';

const RATE_LIMITED: Record<FailedAction, string> = {
  report: 'You’ve sent several reports in a short time. Please wait a few minutes and try again.',
  flag: 'You’ve reported several problems in a short time. Please wait a while and try again.',
  reunite: 'You’ve changed several reports in a short time. Please wait a while and try again.',
  delete: 'You’ve changed several reports in a short time. Please wait a while and try again.',
  load: 'PawMap is getting a lot of requests from your connection. Please wait a minute and try again.',
  map: 'PawMap is getting a lot of requests from your connection. Please wait a minute and try again.',
  hidePoster: 'You’ve made several changes in a short time. Please wait a while and try again.',
  showPosters: 'You’ve made several changes in a short time. Please wait a while and try again.',
};

const REJECTED: Record<FailedAction, { title: string; body: string }> = {
  report: {
    title: 'Report not accepted',
    body: 'Something in the report was rejected. Please check the photo and details and try again.',
  },
  flag: { title: 'Couldn’t send that', body: 'This report may already have been removed.' },
  reunite: { title: 'Couldn’t update the report', body: 'This report may already have been removed.' },
  delete: { title: 'Couldn’t delete the report', body: 'This report may already have been removed.' },
  load: { title: 'Couldn’t load your reports', body: 'Please try again in a moment.' },
  map: { title: 'Couldn’t load the reports', body: 'Please try again in a moment.' },
  hidePoster: { title: 'Couldn’t hide these reports', body: 'This report may already have been removed.' },
  showPosters: { title: 'Couldn’t show them again', body: 'Please try again in a moment.' },
};

const SERVER: Record<FailedAction, string> = {
  report: 'PawMap had a problem saving this. Please try again in a moment.',
  flag: 'PawMap had a problem sending this. Please try again in a moment.',
  reunite: 'The report wasn’t changed. Please try again in a moment.',
  delete: 'The report wasn’t deleted. Please try again in a moment.',
  load: 'PawMap had a problem loading this. Please try again in a moment.',
  map: 'PawMap had a problem loading the reports. Please try again in a moment.',
  hidePoster: 'Nothing was changed. Please try again in a moment.',
  showPosters: 'Nothing was changed. Please try again in a moment.',
};

/** A user-facing message for a failed request (specs 0005, 0006 and 0015). */
export function describeError(error: unknown, action: FailedAction): { title: string; body: string } {
  if (error instanceof DeviceIdError) {
    return {
      title: 'Secure storage unavailable',
      body: 'PawMap couldn’t use this phone’s secure storage. Unlock or restart the phone and try again.',
    };
  }
  if (error instanceof ApiError) {
    switch (error.kind) {
      case 'rateLimited':
        return { title: 'Please wait a moment', body: RATE_LIMITED[action] };
      case 'rejected':
        if (action === 'report' && error.status === 403) {
          return {
            title: 'You can’t post reports',
            body: `Posting from this phone was blocked because of earlier reports. If you think that’s a mistake, email ${SUPPORT_EMAIL}.`,
          };
        }
        return {
          title: REJECTED[action].title,
          body: error.details.length > 0 ? error.details.join('\n') : REJECTED[action].body,
        };
      case 'server':
        return { title: 'Something went wrong on our side', body: SERVER[action] };
    }
  }
  return {
    title: 'Couldn’t connect',
    body: 'We couldn’t reach PawMap. Check your connection and try again.',
  };
}
