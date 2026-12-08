import { ApiError } from './api';

/** A user-facing message for a failed request (specs 0005 and 0006). */
export function describeError(error: unknown): { title: string; body: string } {
  if (error instanceof ApiError) {
    switch (error.kind) {
      case 'rateLimited':
        return {
          title: 'Please wait a moment',
          body: 'You’ve sent several reports in a short time. Please wait a few minutes and try again.',
        };
      case 'rejected':
        return {
          title: 'Report not accepted',
          body:
            error.details.length > 0
              ? error.details.join('\n')
              : 'Something in the report was rejected. Please check the photo and details and try again.',
        };
      case 'server':
        return {
          title: 'Something went wrong on our side',
          body: 'PawMap had a problem saving this. Please try again in a moment.',
        };
    }
  }
  return {
    title: 'Couldn’t connect',
    body: 'We couldn’t reach PawMap. Check your connection and try again.',
  };
}
