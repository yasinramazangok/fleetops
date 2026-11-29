import Constants from 'expo-constants';

// Port the backend is published on (docker-compose.yml, launchSettings.json).
const BACKEND_PORT = 5210;

export type ApiUrlSource = 'env' | 'metro';

// EXPO_PUBLIC_* variables are inlined at bundle time; access must be static (process.env.NAME).
function readEnvApiUrl(): string | null {
  const value = process.env.EXPO_PUBLIC_API_URL?.trim();
  return value ? value.replace(/\/+$/, '') : null;
}

// In development the bundle comes from Metro on the developer's machine, e.g. "192.168.1.26:8081";
// the backend runs on the same machine, so use that host with the backend port.
// Release builds have no hostUri and need EXPO_PUBLIC_API_URL.
function deriveApiUrlFromMetroHost(): string | null {
  const hostUri = Constants.expoConfig?.hostUri;
  if (!hostUri) return null;

  const hostAndPort = hostUri.split('/')[0];
  const portSeparator = hostAndPort.lastIndexOf(':');
  const host = portSeparator > 0 ? hostAndPort.slice(0, portSeparator) : hostAndPort;
  return host ? `http://${host}:${BACKEND_PORT}` : null;
}

function resolveApiUrl(): { url: string; source: ApiUrlSource } | null {
  const fromEnv = readEnvApiUrl();
  if (fromEnv) return { url: fromEnv, source: 'env' };

  const fromMetro = deriveApiUrlFromMetroHost();
  return fromMetro ? { url: fromMetro, source: 'metro' } : null;
}

const resolved = resolveApiUrl();

export const apiUrl: string | null = resolved?.url ?? null;
export const apiUrlSource: ApiUrlSource | null = resolved?.source ?? null;
