import { mount } from '@vue/test-utils';
import { describe, expect, it, vi } from 'vitest';

import EntryCodeLine from '../src/components/EntryCodeLine.vue';

vi.mock('../src/translations', () => ({
    t: (key: string, ...args: (string | number)[]) =>
        args.length > 0 ? `${key}(${args.join(', ')})` : key,
}));

function flushMicrotasks(): Promise<void> {
    return new Promise((resolve) => setTimeout(resolve, 0));
}

describe('EntryCodeLine', () => {
    it('shows the code', () => {
        const wrapper = mount(EntryCodeLine, { props: { code: 'K7Q2XM' } });

        expect(wrapper.text()).toContain('Common.EntryCode(K7Q2XM)');
    });

    it('copies the code to the clipboard and says so', async () => {
        const writeText = vi.fn().mockResolvedValueOnce(undefined);
        Object.defineProperty(navigator, 'clipboard', {
            value: { writeText },
            configurable: true,
        });
        const wrapper = mount(EntryCodeLine, { props: { code: 'K7Q2XM' } });

        await wrapper.find('.copy-entry-code').trigger('click');
        await flushMicrotasks();

        expect(writeText).toHaveBeenCalledWith('K7Q2XM');
        expect(wrapper.find('.copied').exists()).toBe(true);
    });

    it('forgets it was copied once it shows another code', async () => {
        Object.defineProperty(navigator, 'clipboard', {
            value: { writeText: vi.fn().mockResolvedValueOnce(undefined) },
            configurable: true,
        });
        const wrapper = mount(EntryCodeLine, { props: { code: 'K7Q2XM' } });
        await wrapper.find('.copy-entry-code').trigger('click');
        await flushMicrotasks();

        await wrapper.setProps({ code: 'ABCDEF' });

        expect(wrapper.find('.copied').exists()).toBe(false);
    });
});
