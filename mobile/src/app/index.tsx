import { StyleSheet, Text, View } from 'react-native';

import { apiUrl } from '@/config';

export default function HomeScreen() {
  return (
    <View style={styles.container}>
      <Text style={styles.title}>FleetOps</Text>
      {apiUrl ? (
        <Text style={styles.body}>Backend: {apiUrl}</Text>
      ) : (
        <Text style={[styles.body, styles.error]}>
          EXPO_PUBLIC_API_URL is not set. Copy mobile/.env.example to mobile/.env and restart Expo.
        </Text>
      )}
    </View>
  );
}

const styles = StyleSheet.create({
  container: {
    flex: 1,
    alignItems: 'center',
    justifyContent: 'center',
    padding: 24,
    gap: 12,
    backgroundColor: '#fff',
  },
  title: {
    fontSize: 28,
    fontWeight: '600',
  },
  body: {
    fontSize: 16,
    textAlign: 'center',
  },
  error: {
    color: '#b00020',
  },
});
