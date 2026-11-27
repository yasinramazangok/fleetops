import { apiRequest } from '@/api/client';

import type { DroneSummary } from './types';

/** Drones visible to the signed-in user, with their current state. The backend filters by access. */
export function fetchDrones(): Promise<DroneSummary[]> {
  return apiRequest<DroneSummary[]>('/api/drones');
}
