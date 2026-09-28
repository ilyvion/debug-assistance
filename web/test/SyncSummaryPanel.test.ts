import { mount } from '@vue/test-utils';
import { describe, expect, it, vi } from 'vitest';

import SyncSummaryPanel from '../src/components/SyncSummaryPanel.vue';
import type { ActivePatch, SyncFailure, SyncSummary } from '../src/types';

// The real t() falls back to the raw, argument-free key when no translation was fetched (not
// mocked here) -- this stand-in substitutes args the same way the real translated strings would,
// so the message assertions below can check for the actual interpolated text.
vi.mock('../src/translations', () => ({
    t: (key: string, ...args: (string | number)[]) =>
        args.length > 0 ? `${key}(${args.join(', ')})` : key,
}));

function emptySummary(): SyncSummary {
    return { replaced: [], added: [], removed: [], failed: [], skipped: [] };
}

function patch(targetDescription: string): ActivePatch {
    return {
        id: targetDescription,
        targetDescription,
        patchMethodDescription: 'MyPatch.Fixes.Prefix',
        patchType: 'Prefix',
        sourceAssemblyPath: '/dev/patch.dll',
        sourceAssemblyName: 'MyPatch',
        sourceAssemblyGeneration: 2,
    };
}

function failure(reason: SyncFailure['reason'], error?: string): SyncFailure {
    return {
        targetDescription: `${reason}.Target`,
        patchMethodDescription: 'MyPatch.Fixes.Prefix',
        patchType: 'Prefix',
        reason,
        error,
    };
}

function mountPanel(summary: SyncSummary, automatic = false) {
    return mount(SyncSummaryPanel, { props: { summary, automatic } });
}

describe('SyncSummaryPanel', () => {
    it('titles a summary from a load the player ran', () => {
        const wrapper = mountPanel(emptySummary());

        expect(wrapper.find('.sync-summary-header').text()).toContain(
            'HotPatch.SyncSummaryTitle',
        );
    });

    it('titles a summary from a reload the server ran on its own', () => {
        const wrapper = mountPanel(emptySummary(), true);

        expect(wrapper.find('.sync-summary-header').text()).toContain(
            'HotPatch.AutoSyncSummaryTitle',
        );
    });

    it('says so when the sync had nothing to do', () => {
        const wrapper = mountPanel(emptySummary());

        expect(wrapper.find('.status.empty').text()).toBe(
            'HotPatch.SyncNothing',
        );
        expect(wrapper.find('.sync-group').exists()).toBe(false);
    });

    it('lists only the non-empty groups, each with its count', () => {
        const wrapper = mountPanel({
            ...emptySummary(),
            replaced: [patch('Replaced.One'), patch('Replaced.Two')],
            removed: [patch('Removed.Target')],
        });

        expect(wrapper.find('.status.empty').exists()).toBe(false);
        expect(wrapper.find('.sync-replaced p').text()).toBe(
            'HotPatch.SyncReplaced(2)',
        );
        expect(wrapper.findAll('.sync-replaced li')).toHaveLength(2);
        expect(wrapper.find('.sync-removed').text()).toContain(
            'Removed.Target',
        );
        expect(wrapper.find('.sync-added').exists()).toBe(false);
        expect(wrapper.find('.sync-skipped').exists()).toBe(false);
        expect(wrapper.find('.sync-failed').exists()).toBe(false);
    });

    it('describes why each patch could not be carried over', () => {
        const wrapper = mountPanel({
            ...emptySummary(),
            failed: [
                failure('NotFound'),
                failure('Incompatible'),
                failure('ApplyFailed', 'Harmony said no'),
                failure('ApplyFailed'),
            ],
        });

        expect(wrapper.find('.sync-failed p').text()).toBe(
            'HotPatch.SyncFailed(4)',
        );
        const reasons = wrapper
            .findAll('.sync-failure-reason')
            .map((reason) => reason.text());
        expect(reasons).toEqual([
            'HotPatch.SyncReasonNotFound',
            'HotPatch.SyncReasonIncompatible',
            'Harmony said no',
            'HotPatch.ApplyFailed',
        ]);
    });

    it('emits dismiss from its close button', async () => {
        const wrapper = mountPanel(emptySummary());

        await wrapper.find('.dismiss-sync-summary').trigger('click');

        expect(wrapper.emitted('dismiss')).toHaveLength(1);
    });
});
