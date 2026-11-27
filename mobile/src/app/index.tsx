import { Button, StyleSheet, Text, View } from 'react-native';

import { useAuth } from '@/auth/AuthProvider';

export default function HomeScreen() {
  const { state, signOut } = useAuth();

  if (state.status !== 'signedIn') {
    return null;
  }

  const { displayName, role } = state.session.user;

  return (
    <View style={styles.container}>
      <Text style={styles.body}>
        Signed in as {displayName} ({role})
      </Text>
      <Button title="Sign out" onPress={() => void signOut()} />
    </View>
  );
}

const styles = StyleSheet.create({
  container: {
    flex: 1,
    alignItems: 'center',
    justifyContent: 'center',
    padding: 24,
    gap: 16,
    backgroundColor: '#fff',
  },
  body: {
    fontSize: 16,
    textAlign: 'center',
  },
});
