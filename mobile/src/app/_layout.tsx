import { Stack } from 'expo-router';
import { StatusBar } from 'expo-status-bar';
import { ActivityIndicator, StyleSheet, View } from 'react-native';
import { SafeAreaProvider } from 'react-native-safe-area-context';

import { AuthProvider, useAuth } from '@/auth/AuthProvider';
import { ConnectionBanner } from '@/components/ConnectionBanner';
import { LiveStateProvider } from '@/realtime/LiveStateProvider';
import { colors } from '@/theme';

/** App root: safe areas, then auth, then the live state layer around the navigator. */
export default function RootLayout() {
  return (
    <SafeAreaProvider>
      <StatusBar style="dark" />
      <AuthProvider>
        <LiveStateProvider>
          <RootNavigator />
        </LiveStateProvider>
      </AuthProvider>
    </SafeAreaProvider>
  );
}

// Protected routes: signed in → list and details, signed out → sign-in. The connection banner shows only when signed in.
function RootNavigator() {
  const { state } = useAuth();

  // Render no screen until the stored session is checked, so the wrong one never flashes.
  if (state.status === 'loading') {
    return (
      <View style={styles.loading}>
        <ActivityIndicator size="large" color={colors.accent} />
      </View>
    );
  }

  const signedIn = state.status === 'signedIn';

  return (
    <View style={styles.root}>
      {/* Screens draw their own headers. */}
      <Stack screenOptions={{ headerShown: false, contentStyle: { backgroundColor: colors.background } }}>
        <Stack.Protected guard={signedIn}>
          <Stack.Screen name="index" />
          <Stack.Screen name="drones/[id]" />
          <Stack.Screen name="flights/[id]" />
        </Stack.Protected>
        <Stack.Protected guard={!signedIn}>
          <Stack.Screen name="sign-in" />
        </Stack.Protected>
      </Stack>
      {signedIn ? <ConnectionBanner /> : null}
    </View>
  );
}

const styles = StyleSheet.create({
  root: {
    flex: 1,
    backgroundColor: colors.background,
  },
  loading: {
    flex: 1,
    alignItems: 'center',
    justifyContent: 'center',
    backgroundColor: colors.background,
  },
});
