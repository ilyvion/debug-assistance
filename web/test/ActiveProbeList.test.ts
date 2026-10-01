import { mount } from '@vue/test-utils';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import { fetchActiveProbes, removeActiveProbe } from '../src/api';
import ActiveProbeList from '../src/components/ActiveProbeList.vue';
import type { ActiveProbe } from '../src/types';

vi.mock('../src/api', () => ({
    fetchActiveProbes: vi.fn(),
    removeActiveProbe: vi.fn(),
}));

// The real t() falls back to the raw, argument-free key when no translation was fetched (not
// mocked here) -- this stand-in substitutes args the same way the real translated strings would,
// so the message assertions below can check for the actual interpolated text.
vi.mock('../src/translations', () => ({
    t: (key: string, ...args: (string | number)[]) =>
        args.length > 0 ? `${key}(${args.join(', ')})` : key,
}));

function flushMicrotasks(): Promise<void> {
    return new Promise((resolve) => setTimeout(resolve, 0));
}

function probe(id: string, overrides: Partial<ActiveProbe> = {}): ActiveProbe {
    return {
        id,
        targetDeclaringTypeName: 'RimWorld.SomeClass',
        targetMethodName: 'SomeMethod',
        targetDisplayName: `RimWorld.SomeClass.SomeMethod_${id}`,
        appliedAt: '2026-01-01T00:00:00Z',
        totalInvocationCount: 12,
        uniqueHitCount: 3,
        isActive: true,
        capReason: 'None',
        ...overrides,
    };
}

async function mountList(probes: ActiveProbe[]) {
    vi.mocked(fetchActiveProbes).mockResolvedValueOnce(probes);
    const wrapper = mount(ActiveProbeList);
    await flushMicrotasks();
    return wrapper;
}

describe('ActiveProbeList', () => {
    beforeEach(() => {
        vi.clearAllMocks();
        // Only the poll's setInterval is faked; setTimeout stays real so flushMicrotasks still
        // works.
        vi.useFakeTimers({ toFake: ['setInterval', 'clearInterval'] });
        vi.mocked(fetchActiveProbes).mockResolvedValue([]);
    });

    afterEach(() => {
        vi.useRealTimers();
    });

    it('says so when there are no active probes', async () => {
        const wrapper = await mountList([]);

        expect(wrapper.find('.status.empty').text()).toBe(
            'HotPatch.NoActiveProbes',
        );
    });

    it('lists each probe with its hit counts, and flags ones that hit their cap', async () => {
        const wrapper = await mountList([
            probe('a'),
            probe('b', {
                isActive: false,
                capReason: 'InvocationCapReached',
            }),
        ]);

        const rows = wrapper.findAll('.active-probe-list li');
        expect(rows).toHaveLength(2);
        expect(rows[0].find('.target').text()).toBe(
            'RimWorld.SomeClass.SomeMethod_a',
        );
        expect(rows[0].find('.probe-summary').text()).toBe(
            'HotPatch.ProbeSummary(12, 3)',
        );
        expect(rows[0].find('.probe-capped').exists()).toBe(false);
        expect(rows[1].find('.probe-capped').text()).toBe(
            'HotPatch.ProbeCapReached',
        );
    });

    it('flags a probe that stopped because it failed', async () => {
        const wrapper = await mountList([
            probe('a', { isActive: false, capReason: 'Failed' }),
        ]);

        expect(wrapper.find('.probe-capped').text()).toBe(
            'HotPatch.ProbeStoppedOnFailure',
        );
    });

    it('shows a fetch failure', async () => {
        vi.mocked(fetchActiveProbes).mockRejectedValueOnce(
            new Error('server unreachable'),
        );
        const wrapper = mount(ActiveProbeList);
        await flushMicrotasks();

        expect(wrapper.find('.status.error').text()).toBe('server unreachable');
    });

    it('polls for the latest probes while mounted, and stops once unmounted', async () => {
        const wrapper = await mountList([]);

        vi.mocked(fetchActiveProbes).mockResolvedValueOnce([probe('a')]);
        vi.advanceTimersByTime(3000);
        await flushMicrotasks();

        expect(wrapper.findAll('.active-probe-list li')).toHaveLength(1);

        wrapper.unmount();
        const callsAtUnmount = vi.mocked(fetchActiveProbes).mock.calls.length;
        vi.advanceTimersByTime(9000);

        expect(vi.mocked(fetchActiveProbes).mock.calls.length).toBe(
            callsAtUnmount,
        );
    });

    it('asks for confirmation before stopping a probe, and refreshes once stopped', async () => {
        const wrapper = await mountList([probe('a')]);

        await wrapper.find('.remove-probe').trigger('click');
        expect(wrapper.find('.confirm').text()).toContain(
            'HotPatch.StopProbeConfirm',
        );
        expect(removeActiveProbe).not.toHaveBeenCalled();

        vi.mocked(removeActiveProbe).mockResolvedValueOnce({ removed: true });
        vi.mocked(fetchActiveProbes).mockResolvedValueOnce([]);
        await wrapper.findAll('.confirm button')[0].trigger('click');
        await flushMicrotasks();

        expect(removeActiveProbe).toHaveBeenCalledWith('a');
        expect(wrapper.find('.confirm').exists()).toBe(false);
        expect(wrapper.find('.status.empty').exists()).toBe(true);
    });

    it('cancels stopping a probe without removing it', async () => {
        const wrapper = await mountList([probe('a')]);

        await wrapper.find('.remove-probe').trigger('click');
        await wrapper.findAll('.confirm button')[1].trigger('click');

        expect(wrapper.find('.confirm').exists()).toBe(false);
        expect(removeActiveProbe).not.toHaveBeenCalled();
    });

    it('shows a failure to stop a probe', async () => {
        const wrapper = await mountList([probe('a')]);
        await wrapper.find('.remove-probe').trigger('click');
        vi.mocked(removeActiveProbe).mockRejectedValueOnce(
            new Error('probe not found'),
        );

        await wrapper.findAll('.confirm button')[0].trigger('click');
        await flushMicrotasks();

        expect(wrapper.find('.status.error').text()).toBe('probe not found');
    });

    it('refetches the probes when refresh is called on it', async () => {
        const wrapper = await mountList([]);
        vi.mocked(fetchActiveProbes).mockResolvedValueOnce([probe('a')]);

        await wrapper.vm.refresh();

        expect(wrapper.findAll('.active-probe-list li')).toHaveLength(1);
    });
});
