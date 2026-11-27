// EXPO_PUBLIC_* variables are inlined at bundle time; access must be static (process.env.NAME).
function readApiUrl(): string | null {
  const value = process.env.EXPO_PUBLIC_API_URL?.trim();
  return value ? value.replace(/\/+$/, '') : null;
}

export const apiUrl = readApiUrl();
