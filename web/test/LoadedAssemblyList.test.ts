import { mount } from '@vue/test-utils';
import { describe, expect, it, vi } from 'vitest';

import LoadedAssemblyList from '../src/components/LoadedAssemblyList.vue';
import type { LoadedAssemblyEntry } from '../src/types';

vi.mock('../src/translations', () => ({
    t: (key: string) => key,
}));

function entry(
    overrides: Partial<LoadedAssemblyEntry> = {},
): LoadedAssemblyEntry {
    return {
        path: '/dev/patch.dll',
        assemblyName: 'MyPatch',
        generation: 2,
        watching: false,
        lastAutoReload: null,
        ...overrides,
    };
}

function mountList(
    entries: LoadedAssemblyEntry[],
    error: string | null = null,
) {
    return mount(LoadedAssemblyList, { props: { entries, error } });
}

describe('LoadedAssemblyList', () => {
    it('stays collapsed until its button is clicked', async () => {
        const wrapper = mountList([entry()]);

        expect(wrapper.find('.browse-panel').exists()).toBe(false);

        await wrapper.find('.loaded-assemblies > button').trigger('click');

        expect(wrapper.find('.browse-panel').exists()).toBe(true);
    });

    it('says so when nothing has been loaded yet', async () => {
        const wrapper = mountList([]);

        await wrapper.find('.loaded-assemblies > button').trigger('click');

        expect(wrapper.find('.status.empty').text()).toBe(
            'HotPatch.NoLoadedAssemblies',
        );
    });

    it('shows the error instead of the list', async () => {
        const wrapper = mountList([entry()], 'server unreachable');

        await wrapper.find('.loaded-assemblies > button').trigger('click');

        expect(wrapper.find('.status.error').text()).toBe('server unreachable');
        expect(wrapper.find('.entry').exists()).toBe(false);
    });

    it('lists each assembly with its generation and path, tagging watched ones', async () => {
        const wrapper = mountList([
            entry(),
            entry({
                path: '/dev/other.dll',
                assemblyName: 'Other',
                generation: 5,
                watching: true,
            }),
        ]);

        await wrapper.find('.loaded-assemblies > button').trigger('click');

        const entries = wrapper.findAll('.entry');
        expect(entries[0].find('.name').text()).toBe('MyPatch#2');
        expect(entries[0].find('.meta').text()).toBe('/dev/patch.dll');
        expect(entries[0].find('.watching-tag').exists()).toBe(false);
        expect(entries[1].find('.name').text()).toBe('Other#5');
        expect(entries[1].find('.watching-tag').text()).toBe(
            'HotPatch.WatchingTag',
        );
    });

    it('emits the clicked entry and collapses', async () => {
        const other = entry({ path: '/dev/other.dll', assemblyName: 'Other' });
        const wrapper = mountList([entry(), other]);
        await wrapper.find('.loaded-assemblies > button').trigger('click');

        await wrapper.findAll('.entry')[1].trigger('click');

        expect(wrapper.emitted('select')).toEqual([[other]]);
        expect(wrapper.find('.browse-panel').exists()).toBe(false);
    });
});
