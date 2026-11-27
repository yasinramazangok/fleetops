import { useFocusEffect } from 'expo-router';
import { useCallback, useState } from 'react';

/** Current time in ms, refreshed every `intervalMs` while the screen is focused. */
export function useNow(intervalMs = 1000): number {
  const [now, setNow] = useState(() => Date.now());

  useFocusEffect(
    useCallback(() => {
      setNow(Date.now());
      const timer = setInterval(() => setNow(Date.now()), intervalMs);
      return () => clearInterval(timer);
    }, [intervalMs]),
  );

  return now;
}
