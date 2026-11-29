import { useState } from 'react';
import {
  KeyboardAvoidingView,
  Platform,
  ScrollView,
  StyleSheet,
  Text,
  TextInput,
  View,
  type TextInputProps,
} from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';

import { ApiError, type FieldErrors } from '@/api/client';
import { useAuth } from '@/auth/AuthProvider';
import { Button } from '@/components/Button';
import { apiUrl, apiUrlSource } from '@/config';
import { strings } from '@/strings';
import { colors, fontSize, fontWeight, radius, spacing } from '@/theme';

type SignInFieldErrors = { email?: string; password?: string };

export default function SignInScreen() {
  const { signIn } = useAuth();
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [sending, setSending] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [fieldErrors, setFieldErrors] = useState<SignInFieldErrors>({});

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
    <SafeAreaView style={styles.safeArea}>
      <KeyboardAvoidingView style={styles.flex} behavior={Platform.OS === 'ios' ? 'padding' : undefined}>
        <ScrollView contentContainerStyle={styles.content} keyboardShouldPersistTaps="handled">
          <View style={styles.brand}>
            <View style={styles.accentRule} />
            <Text style={styles.appName}>{strings.appName}</Text>
            <Text style={styles.subtitle}>{strings.signIn.subtitle}</Text>
          </View>

          <View style={styles.form}>
            <Field
              label={strings.signIn.email}
              error={fieldErrors.email}
              value={email}
              onChangeText={setEmail}
              autoCapitalize="none"
              autoCorrect={false}
              autoComplete="email"
              keyboardType="email-address"
              textContentType="username"
              editable={!sending}
              returnKeyType="next"
            />
            <Field
              label={strings.signIn.password}
              error={fieldErrors.password}
              value={password}
              onChangeText={setPassword}
              secureTextEntry
              autoCapitalize="none"
              autoCorrect={false}
              autoComplete="password"
              textContentType="password"
              editable={!sending}
              returnKeyType="go"
              onSubmitEditing={() => void handleSignIn()}
            />

            {error ? (
              <View style={styles.errorBox} accessibilityRole="alert">
                <Text style={styles.errorBoxText}>{error}</Text>
              </View>
            ) : null}

            <Button
              title={sending ? strings.signIn.submitting : strings.signIn.submit}
              onPress={() => void handleSignIn()}
              disabled={sending}
              style={styles.submit}
            />
          </View>

          {__DEV__ ? (
            <Text style={apiUrl ? styles.devHint : styles.devError}>
              {apiUrl && apiUrlSource ? strings.common.backendLine(apiUrl, apiUrlSource) : strings.common.missingApiUrl}
            </Text>
          ) : null}
        </ScrollView>
      </KeyboardAvoidingView>
    </SafeAreaView>
  );
}

function Field({ label, error, ...inputProps }: TextInputProps & { label: string; error?: string }) {
  const [focused, setFocused] = useState(false);

  return (
    <View style={styles.field}>
      <Text style={styles.label}>{label}</Text>
      <TextInput
        {...inputProps}
        accessibilityLabel={label}
        onFocus={() => setFocused(true)}
        onBlur={() => setFocused(false)}
        placeholderTextColor={colors.textSubtle}
        cursorColor={colors.accent}
        selectionColor={colors.accent}
        style={[styles.input, focused && styles.inputFocused, error ? styles.inputError : null]}
      />
      {error ? <Text style={styles.fieldError}>{error}</Text> : null}
    </View>
  );
}

function describeError(e: unknown): { message: string | null; fields: SignInFieldErrors } {
  if (!(e instanceof ApiError)) {
    return { message: strings.common.unexpectedError, fields: {} };
  }
  switch (e.kind) {
    case 'config':
      return { message: strings.common.missingApiUrl, fields: {} };
    case 'network':
      return { message: strings.common.backendUnreachable(apiUrl ?? ''), fields: {} };
    case 'http':
      if (e.status === 401) return { message: strings.signIn.invalidCredentials, fields: {} };
      if (e.status === 400 && e.fieldErrors) return { message: null, fields: toTurkishFieldErrors(e.fieldErrors) };
      return { message: strings.common.unexpectedError, fields: {} };
  }
}

// The backend's validation texts are English. Show one neutral Turkish text per field,
// whatever the backend's reason was.
function toTurkishFieldErrors(errors: FieldErrors): SignInFieldErrors {
  const fields: SignInFieldErrors = {};
  if (errors.email?.length) fields.email = strings.signIn.emailInvalid;
  if (errors.password?.length) fields.password = strings.signIn.passwordInvalid;
  return fields;
}

const styles = StyleSheet.create({
  safeArea: {
    flex: 1,
    backgroundColor: colors.background,
  },
  flex: {
    flex: 1,
  },
  content: {
    flexGrow: 1,
    justifyContent: 'center',
    padding: spacing.xl,
    gap: spacing.xxl,
  },
  brand: {
    gap: spacing.xs,
  },
  accentRule: {
    width: 32,
    height: 4,
    backgroundColor: colors.accent,
    marginBottom: spacing.md,
  },
  appName: {
    fontSize: fontSize.display,
    fontWeight: fontWeight.bold,
    color: colors.text,
    letterSpacing: -0.5,
  },
  subtitle: {
    fontSize: fontSize.title,
    color: colors.textMuted,
  },
  form: {
    gap: spacing.lg,
  },
  field: {
    gap: spacing.xs + 2,
  },
  label: {
    fontSize: fontSize.caption,
    fontWeight: fontWeight.semibold,
    color: colors.textMuted,
    textTransform: 'uppercase',
    letterSpacing: 0.6,
  },
  input: {
    minHeight: 48,
    paddingHorizontal: spacing.md,
    fontSize: fontSize.body,
    color: colors.text,
    backgroundColor: colors.surface,
    borderWidth: 1,
    borderColor: colors.borderStrong,
    borderRadius: radius.sm,
  },
  inputFocused: {
    borderColor: colors.accent,
    borderWidth: 2,
    paddingHorizontal: spacing.md - 1,
  },
  inputError: {
    borderColor: colors.status.danger.solid,
  },
  fieldError: {
    fontSize: fontSize.caption,
    color: colors.status.danger.text,
  },
  errorBox: {
    padding: spacing.md,
    borderRadius: radius.sm,
    backgroundColor: colors.status.danger.tint,
    borderLeftWidth: 3,
    borderLeftColor: colors.status.danger.solid,
  },
  errorBoxText: {
    fontSize: fontSize.body,
    color: colors.status.danger.text,
  },
  submit: {
    marginTop: spacing.sm,
  },
  devHint: {
    fontSize: fontSize.caption,
    color: colors.textSubtle,
  },
  devError: {
    fontSize: fontSize.caption,
    color: colors.status.danger.text,
  },
});
