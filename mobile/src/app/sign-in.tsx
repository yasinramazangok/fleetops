import { useState } from 'react';
import {
  KeyboardAvoidingView,
  Platform,
  ScrollView,
  StyleSheet,
  Text,
  TextInput,
  useWindowDimensions,
  View,
  type TextInputProps,
} from 'react-native';
import { StatusBar } from 'expo-status-bar';
import { useSafeAreaInsets } from 'react-native-safe-area-context';

import { ApiError, type FieldErrors } from '@/api/client';
import { useAuth } from '@/auth/AuthProvider';
import { Button } from '@/components/Button';
import { Icon } from '@/components/Icon';
import { apiUrl, apiUrlSource } from '@/config';
import { strings } from '@/strings';
import { colors, layout, radius, size, spacing, typography } from '@/theme';

type SignInFieldErrors = { email?: string; password?: string };

/** Sign-in: brand block, email and password fields with per-field errors, and the backend URL in development builds. */
export default function SignInScreen() {
  const { signIn } = useAuth();
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [sending, setSending] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [fieldErrors, setFieldErrors] = useState<SignInFieldErrors>({});
  const insets = useSafeAreaInsets();
  const { height: windowHeight } = useWindowDimensions();

  // Signs in; on success the root layout switches to the drone list, on failure the error is shown.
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
    <View style={styles.screen}>
      {/* Light icons on the brand block; the root layout's dark style returns when this screen unmounts. */}
      <StatusBar style="light" />
      <KeyboardAvoidingView style={styles.flex} behavior={Platform.OS === 'ios' ? 'padding' : undefined}>
        {/* bounces is iOS-only: no overscroll that would show the light background under the white status bar icons. */}
        <ScrollView
          bounces={false}
          contentContainerStyle={[styles.content, { paddingBottom: insets.bottom + spacing.xl }]}
          keyboardShouldPersistTaps="handled"
        >
          {/* Flat block under the status bar; the brand sits on its bottom edge, on the screen margin. */}
          <View
            style={[
              styles.brandBlock,
              { minHeight: windowHeight * layout.brandBlockRatio, paddingTop: insets.top + spacing.xl },
            ]}
          >
            <View style={styles.brandMark}>
              <Icon name="quadcopter" size="xl" color={colors.onBrand} />
            </View>
            <Text style={styles.appName}>{strings.appName}</Text>
            <Text style={styles.subtitle}>{strings.signIn.subtitle}</Text>
          </View>

          <View style={styles.body}>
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
                  <Icon name="alert-circle-outline" color={colors.status.danger.solid} />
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
          </View>
        </ScrollView>
      </KeyboardAvoidingView>
    </View>
  );
}

// A labelled text field with a focus outline and an optional error below it.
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

// The message and field errors for a failed sign-in: config, network, 401 (wrong credentials) or 400 (fields).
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
  screen: {
    flex: 1,
    backgroundColor: colors.background,
  },
  flex: {
    flex: 1,
  },
  content: {
    flexGrow: 1,
    gap: spacing.xxl,
  },
  // Flat brand colour, no shadow; content aligned to its bottom edge and the screen margin.
  brandBlock: {
    justifyContent: 'flex-end',
    gap: spacing.xs,
    paddingHorizontal: layout.screenMargin,
    paddingBottom: spacing.xl,
    backgroundColor: colors.brandBlock,
  },
  // Subtle tonal container (Material 3) holding the brand icon.
  brandMark: {
    width: size.brandMark,
    height: size.brandMark,
    alignItems: 'center',
    justifyContent: 'center',
    marginBottom: spacing.md,
    borderRadius: radius.md,
    backgroundColor: colors.brandContainer,
  },
  appName: {
    ...typography.display,
    color: colors.onBrand,
  },
  subtitle: {
    ...typography.title,
    fontWeight: typography.body.fontWeight,
    color: colors.onBrand,
  },
  body: {
    gap: spacing.xxl,
    paddingHorizontal: layout.screenMargin,
  },
  form: {
    gap: spacing.lg,
  },
  field: {
    gap: spacing.sm,
  },
  label: {
    ...typography.overline,
    color: colors.textMuted,
  },
  input: {
    ...typography.body,
    minHeight: size.touchTarget,
    paddingHorizontal: spacing.md,
    color: colors.text,
    backgroundColor: colors.surface,
    borderWidth: size.outline,
    borderColor: colors.borderStrong,
    borderRadius: radius.xs,
  },
  // The thicker outline takes its width from the padding, so the text does not shift.
  inputFocused: {
    borderColor: colors.accent,
    borderWidth: size.outlineFocused,
    paddingHorizontal: spacing.md - (size.outlineFocused - size.outline),
  },
  inputError: {
    borderColor: colors.status.danger.solid,
  },
  fieldError: {
    ...typography.label,
    color: colors.status.danger.text,
  },
  errorBox: {
    flexDirection: 'row',
    alignItems: 'flex-start',
    gap: spacing.sm,
    padding: spacing.md,
    borderRadius: radius.sm,
    backgroundColor: colors.status.danger.tint,
    borderLeftWidth: size.accentBorder,
    borderLeftColor: colors.status.danger.solid,
  },
  errorBoxText: {
    ...typography.body,
    flex: 1,
    color: colors.status.danger.text,
  },
  submit: {
    marginTop: spacing.sm,
  },
  devHint: {
    ...typography.label,
    color: colors.textSubtle,
  },
  devError: {
    ...typography.label,
    color: colors.status.danger.text,
  },
});
