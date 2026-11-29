import { DefaultHttpClient, HttpError, type HttpRequest, type HttpResponse } from '@microsoft/signalr';

import { notifyUnauthorized } from '@/api/client';

/**
 * SignalR's HTTP client (negotiate, long polling) with the REST client's 401 behaviour: sign the user out.
 * Needed because the connection wraps a failed negotiate in an error that no longer carries the status code.
 */
export class SignOutOnUnauthorizedHttpClient extends DefaultHttpClient {
  /** Sends as usual; a `401` signs the user out before the error is rethrown. */
  override async send(request: HttpRequest): Promise<HttpResponse> {
    try {
      return await super.send(request);
    } catch (error) {
      if (error instanceof HttpError && error.statusCode === 401) {
        notifyUnauthorized();
      }
      throw error;
    }
  }
}
