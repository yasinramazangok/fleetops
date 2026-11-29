// The version rule for live states: only a higher version wins; a snapshot also drops drones no longer visible.
import { describe, expect, it } from '@jest/globals';

import { makeDrone, makeState } from '@/testing/fixtures';

import { applySnapshot, applyState, type HeldStates } from '../applyState';

describe('applyState', () => {
  it('adds the state of a drone that has none yet', () => {
    const incoming = makeState({ droneId: 'a', version: 1 });

    expect(applyState({}, incoming)).toEqual({ a: incoming });
  });

  it('replaces the held state with a higher version', () => {
    const held: HeldStates = { a: makeState({ droneId: 'a', version: 3 }) };
    const incoming = makeState({ droneId: 'a', version: 4, batteryPct: 70 });

    expect(applyState(held, incoming).a).toBe(incoming);
  });

  it('ignores an equal version and returns the same object', () => {
    const held: HeldStates = { a: makeState({ droneId: 'a', version: 3 }) };

    expect(applyState(held, makeState({ droneId: 'a', version: 3, batteryPct: 1 }))).toBe(held);
  });

  it('ignores an older version and returns the same object', () => {
    const held: HeldStates = { a: makeState({ droneId: 'a', version: 3 }) };

    expect(applyState(held, makeState({ droneId: 'a', version: 2 }))).toBe(held);
  });

  it('leaves other drones untouched and does not mutate the input', () => {
    const b = makeState({ droneId: 'b', version: 9 });
    const held: HeldStates = { a: makeState({ droneId: 'a', version: 1 }), b };

    const next = applyState(held, makeState({ droneId: 'a', version: 2 }));

    expect(next.b).toBe(b);
    expect(held.a.version).toBe(1);
  });
});

describe('applySnapshot', () => {
  it('applies newer states from the snapshot', () => {
    const held: HeldStates = { a: makeState({ droneId: 'a', version: 1 }) };
    const newer = makeState({ droneId: 'a', version: 2 });

    expect(applySnapshot(held, [makeDrone('a', newer)]).a).toBe(newer);
  });

  it('keeps a held state that is newer than the snapshot state', () => {
    const live = makeState({ droneId: 'a', version: 5 });

    const next = applySnapshot({ a: live }, [makeDrone('a', makeState({ droneId: 'a', version: 4 }))]);

    expect(next.a).toBe(live);
  });

  it('keeps the held state of a drone the snapshot lists without state', () => {
    const live = makeState({ droneId: 'a', version: 5 });

    expect(applySnapshot({ a: live }, [makeDrone('a', null)]).a).toBe(live);
  });

  it('drops states of drones missing from the snapshot', () => {
    const held: HeldStates = {
      a: makeState({ droneId: 'a', version: 1 }),
      gone: makeState({ droneId: 'gone', version: 7 }),
    };

    const next = applySnapshot(held, [makeDrone('a', null)]);

    expect(Object.keys(next)).toEqual(['a']);
  });

  it('returns an empty map for an empty snapshot', () => {
    expect(applySnapshot({ a: makeState({ droneId: 'a' }) }, [])).toEqual({});
  });

  it('returns the same object when nothing changes', () => {
    const state = makeState({ droneId: 'a', version: 2 });
    const held: HeldStates = { a: state };

    expect(applySnapshot(held, [makeDrone('a', state)])).toBe(held);
  });
});
