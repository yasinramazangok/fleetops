// Backend URL resolution: EXPO_PUBLIC_API_URL first, otherwise the Metro host with the backend port.
import { describe, expect, it, jest } from '@jest/globals';

import { resolveApiUrl } from '../config';

// Keeps the module-level resolution in config.ts inert; the tests only use the pure function.
jest.mock('expo-constants', () => ({ __esModule: true, default: { expoConfig: null } }));

describe('resolveApiUrl', () => {
  describe('EXPO_PUBLIC_API_URL', () => {
    it('wins over the Metro host', () => {
      expect(resolveApiUrl('http://10.0.0.5:8080', '192.168.1.26:8081')).toEqual({
        url: 'http://10.0.0.5:8080',
        source: 'env',
      });
    });

    it('has trailing slashes and surrounding whitespace removed', () => {
      expect(resolveApiUrl('  http://10.0.0.5:8080//  ', undefined)).toEqual({
        url: 'http://10.0.0.5:8080',
        source: 'env',
      });
    });

    it.each(['', '   '])('falls back to the Metro host when it is blank (%j)', (blank) => {
      expect(resolveApiUrl(blank, '192.168.1.26:8081')).toEqual({
        url: 'http://192.168.1.26:5210',
        source: 'metro',
      });
    });
  });

  describe('Metro hostUri', () => {
    it('uses the Metro host with backend port 5210', () => {
      expect(resolveApiUrl(undefined, '192.168.1.26:8081')).toEqual({
        url: 'http://192.168.1.26:5210',
        source: 'metro',
      });
    });

    it('ignores a path after the host', () => {
      expect(resolveApiUrl(undefined, '192.168.1.26:8081/--/drones')?.url).toBe('http://192.168.1.26:5210');
    });

    it('accepts a host without a port', () => {
      expect(resolveApiUrl(undefined, 'devbox.local')?.url).toBe('http://devbox.local:5210');
    });

    it('is null when hostUri has no host before the path', () => {
      expect(resolveApiUrl(undefined, '/--/drones')).toBeNull();
    });
  });

  it.each([undefined, null, ''])('is null with no env URL and hostUri %j', (hostUri) => {
    expect(resolveApiUrl(undefined, hostUri)).toBeNull();
  });
});
