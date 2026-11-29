import Constants from 'expo-constants';

// Port the backend is published on (docker-compose.yml, launchSettings.json).
const BACKEND_PORT = 5210;

export type ApiUrlSource = 'env' | 'metro';

// The trimmed env URL without trailing slashes; null if unset or blank.
function normalizeEnvApiUrl(envApiUrl: string | undefined): string | null {
  const value = envApiUrl?.trim();
  return value ? value.replace(/\/+$/, '') : null;
}

// In development the bundle comes from Metro on the developer's machine, e.g. "192.168.1.26:8081";
// the backend runs on the same machine, so use that host with the backend port.
// Release builds have no hostUri and need EXPO_PUBLIC_API_URL.
function deriveApiUrlFromMetroHost(hostUri: string | null | undefined): string | null {
  if (!hostUri) return null;

  const hostAndPort = hostUri.split('/')[0];
  const portSeparator = hostAndPort.lastIndexOf(':');
  const host = portSeparator > 0 ? hostAndPort.slice(0, portSeparator) : hostAndPort;
  return host ? `http://${host}:${BACKEND_PORT}` : null;
}

/** EXPO_PUBLIC_API_URL wins; otherwise the backend is assumed on the Metro host. */
export function resolveApiUrl(
  envApiUrl: string | undefined,
  hostUri: string | null | undefined,
): { url: string; source: ApiUrlSource } | null {
  const fromEnv = normalizeEnvApiUrl(envApiUrl);
  if (fromEnv) return { url: fromEnv, source: 'env' };

  const fromMetro = deriveApiUrlFromMetroHost(hostUri);
  return fromMetro ? { url: fromMetro, source: 'metro' } : null;
}

// EXPO_PUBLIC_* variables are inlined at bundle time; access must be static (process.env.NAME).
const resolved = resolveApiUrl(process.env.EXPO_PUBLIC_API_URL, Constants.expoConfig?.hostUri);

export const apiUrl: string | null = resolved?.url ?? null;
export const apiUrlSource: ApiUrlSource | null = resolved?.source ?? null;
