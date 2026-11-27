import { useState } from 'react';
import { Button, StyleSheet, Text, TextInput, View } from 'react-native';

import { ApiError, type FieldErrors } from '@/api/client';
import { useAuth } from '@/auth/AuthProvider';
import { apiUrl } from '@/config';

const MISSING_URL_MESSAGE =
  'EXPO_PUBLIC_API_URL is not set. Copy mobile/.env.example to mobile/.env and restart Expo.';

export default function SignInScreen() {
  const { signIn } = useAuth();
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [sending, setSending] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [fieldErrors, setFieldErrors] = useState<FieldErrors>({});

  async function handleSignIn() {
    setSending(true);
    setError(null);
    setFieldErrors({});
    try {
      await signIn(email.trim(), password);
    } catch (e) {
      const { message, fields } = describeError(e);
      setError(message);
      setFieldErrors(fields);
      setSending(false);
    }
  }

  return (
    <View style={styles.container}>
      <Text style={styles.label}>Email</Text>
      <TextInput
        style={styles.input}
        value={email}
        onChangeText={setEmail}
        autoCapitalize="none"
        autoCorrect={false}
        autoComplete="email"
        keyboardType="email-address"
        textContentType="username"
        editable={!sending}
      />
      {fieldErrors.email?.[0] ? <Text style={styles.error}>{fieldErrors.email[0]}</Text> : null}

      <Text style={styles.label}>Password</Text>
      <TextInput
        style={styles.input}
        value={password}
        onChangeText={setPassword}
        secureTextEntry
        autoCapitalize="none"
        autoCorrect={false}
        autoComplete="password"
        textContentType="password"
        editable={!sending}
        onSubmitEditing={() => void handleSignIn()}
      />
      {fieldErrors.password?.[0] ? <Text style={styles.error}>{fieldErrors.password[0]}</Text> : null}

      <View style={styles.button}>
        <Button
          title={sending ? 'Signing in…' : 'Sign in'}
          onPress={() => void handleSignIn()}
          disabled={sending}
        />
      </View>

      {error ? <Text style={styles.error}>{error}</Text> : null}
      {apiUrl ? (
        <Text style={styles.hint}>Backend: {apiUrl}</Text>
      ) : (
        <Text style={styles.error}>{MISSING_URL_MESSAGE}</Text>
      )}
    </View>
  );
}

function describeError(e: unknown): { message: string | null; fields: FieldErrors } {
  if (!(e instanceof ApiError)) {
    return { message: 'Something went wrong. Please try again.', fields: {} };
  }
  switch (e.kind) {
    case 'config':
      return { message: MISSING_URL_MESSAGE, fields: {} };
    case 'network':
      return { message: e.message, fields: {} };
    case 'http':
      if (e.status === 401) return { message: 'Invalid email or password.', fields: {} };
      if (e.status === 400 && e.fieldErrors) return { message: null, fields: e.fieldErrors };
      return { message: e.message, fields: {} };
  }
}

const styles = StyleSheet.create({
  container: {
    flex: 1,
    padding: 24,
    gap: 8,
    backgroundColor: '#fff',
  },
  label: {
    fontSize: 14,
    fontWeight: '600',
    marginTop: 8,
  },
  input: {
    borderWidth: 1,
    borderColor: '#bbb',
    borderRadius: 6,
    paddingHorizontal: 12,
    paddingVertical: 10,
    fontSize: 16,
  },
  button: {
    marginTop: 16,
  },
  error: {
    color: '#b00020',
  },
  hint: {
    marginTop: 16,
    fontSize: 12,
    color: '#666',
  },
});
