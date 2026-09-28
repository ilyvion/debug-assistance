import { mount } from '@vue/test-utils';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { removeManyHotPatches } from '../src/api';
import ActivePatchList from '../src/components/ActivePatchList.vue';
import type { ActivePatch } from '../src/types';

vi.mock('../src/api', () => ({
    removeManyHotPatches: vi.fn(),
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

function patch(id: string, patchType = 'Prefix'): ActivePatch {
    return {
        id,
        targetDescription: `Some.Type.Method_${id}`,
        patchMethodDescription: `MyPatch.Fixes.${patchType}`,
        patchType,
        sourceAssemblyPath: '/dev/patch.dll',
        sourceAssemblyName: 'MyPatch',
        sourceAssemblyGeneration: 3,
    };
}

function mountList(patches: ActivePatch[], error: string | null = null) {
    return mount(ActivePatchList, { props: { patches, error } });
}

function rowCheckboxes(wrapper: ReturnType<typeof mountList>) {
    return wrapper.findAll<HTMLInputElement>(
        '.active-list-row .patch-checkbox',
    );
}

describe('ActivePatchList', () => {
    beforeEach(() => {
        vi.clearAllMocks();
    });

    it('says so when there are no active patches', () => {
        const wrapper = mountList([]);

        expect(wrapper.find('.status.empty').text()).toBe(
            'HotPatch.NoActivePatches',
        );
        expect(wrapper.find('.active-list').exists()).toBe(false);
    });

    it('shows the error instead of the list', () => {
        const wrapper = mountList([patch('patch-1')], 'server unreachable');

        expect(wrapper.find('.status.error').text()).toBe('server unreachable');
        expect(wrapper.find('.active-list').exists()).toBe(false);
    });

    it('lists each patch with its type badge, target, patch method and source generation', () => {
        const wrapper = mountList([patch('patch-1', 'Postfix')]);

        const row = wrapper.find('.active-list-row');
        expect(row.find('.patch-type-badge').text()).toBe('Postfix');
        expect(
            row.find('.patch-type-badge').classes('patch-type-postfix'),
        ).toBe(true);
        expect(row.find('.target').text()).toBe('Some.Type.Method_patch-1');
        expect(row.find('.patch-summary-method').text()).toBe(
            'MyPatch.Fixes.Postfix',
        );
        expect(row.find('.patch-summary-source').text()).toBe('MyPatch#3');
    });

    it('disables Remove selected until a patch is selected, and counts the selection', async () => {
        const wrapper = mountList([patch('patch-1'), patch('patch-2')]);
        const removeSelected = wrapper.find('.active-list-toolbar button');

        expect(removeSelected.attributes('disabled')).toBeDefined();

        await rowCheckboxes(wrapper)[1].setValue(true);

        expect(removeSelected.attributes('disabled')).toBeUndefined();
        expect(removeSelected.text()).toBe('HotPatch.RemoveSelected(1)');
    });

    it('offers only the selected patches to the remove dialog', async () => {
        const wrapper = mountList([patch('patch-1'), patch('patch-2')]);

        await rowCheckboxes(wrapper)[1].setValue(true);
        await wrapper.find('.active-list-toolbar button').trigger('click');

        const offered = wrapper.findAll('.patch-list li');
        expect(offered).toHaveLength(1);
        expect(offered[0].text()).toContain('Some.Type.Method_patch-2');
    });

    it("offers just one patch to the remove dialog from its row's trash button", async () => {
        const wrapper = mountList([patch('patch-1'), patch('patch-2')]);

        await wrapper.findAll('.remove-patch')[0].trigger('click');

        const offered = wrapper.findAll('.patch-list li');
        expect(offered).toHaveLength(1);
        expect(offered[0].text()).toContain('Some.Type.Method_patch-1');
    });

    it('clears the selection, closes the dialog and emits removed once the dialog removes patches', async () => {
        const wrapper = mountList([patch('patch-1'), patch('patch-2')]);
        await wrapper.find('.select-all-label input').setValue(true);
        await wrapper.find('.active-list-toolbar button').trigger('click');
        vi.mocked(removeManyHotPatches).mockResolvedValueOnce([
            'patch-1',
            'patch-2',
        ]);

        await wrapper.find('.remove-confirm').trigger('click');
        await flushMicrotasks();

        expect(wrapper.emitted('removed')).toHaveLength(1);
        expect(wrapper.find('.patch-list').exists()).toBe(false);
        for (const checkbox of rowCheckboxes(wrapper)) {
            expect(checkbox.element.checked).toBe(false);
        }
    });

    it('closes the dialog without emitting removed when cancelled', async () => {
        const wrapper = mountList([patch('patch-1')]);
        await wrapper.find('.remove-patch').trigger('click');

        await wrapper.find('.cancel').trigger('click');

        expect(wrapper.find('.patch-list').exists()).toBe(false);
        expect(wrapper.emitted('removed')).toBeUndefined();
        expect(removeManyHotPatches).not.toHaveBeenCalled();
    });

    it('drops patches that are no longer active from the selection', async () => {
        const wrapper = mountList([patch('patch-1'), patch('patch-2')]);
        await wrapper.find('.select-all-label input').setValue(true);

        await wrapper.setProps({ patches: [patch('patch-2')] });

        expect(wrapper.find('.active-list-toolbar button').text()).toBe(
            'HotPatch.RemoveSelected(1)',
        );
        expect(
            wrapper.find<HTMLInputElement>('.select-all-label input').element
                .checked,
        ).toBe(true);
    });
});
