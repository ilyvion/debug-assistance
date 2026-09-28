import { mount } from '@vue/test-utils';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import {
    fetchHotPatchDebugPrompt,
    fetchSuggestedScaffoldProjectName,
    scaffoldHotPatchProject,
} from '../src/api';
import ScaffoldSection from '../src/components/ScaffoldSection.vue';
import { settings } from '../src/settings';
import type { BrowsedMethod } from '../src/types';

vi.mock('../src/api', () => ({
    fetchFiles: vi.fn(),
    fetchHotPatchDebugPrompt: vi.fn(),
    fetchSuggestedScaffoldProjectName: vi.fn(),
    scaffoldHotPatchProject: vi.fn(),
}));

// The real t() falls back to the raw, argument-free key when no translation was fetched (not
// mocked here) -- this stand-in substitutes args the same way the real translated strings would,
// so the message assertions below can check for the actual interpolated text.
vi.mock('../src/translations', () => ({
    t: (key: string, ...args: (string | number)[]) =>
        args.length > 0 ? `${key}(${args.join(', ')})` : key,
}));

vi.mock('../src/settings', () => ({
    settings: { aiPromptGeneratorEnabled: true },
}));

function flushMicrotasks(): Promise<void> {
    return new Promise((resolve) => setTimeout(resolve, 0));
}

function method(methodName: string, metadataToken: number): BrowsedMethod {
    return {
        assemblyName: 'Assembly-CSharp',
        assemblyFullName: 'Assembly-CSharp, Version=0.0.0.0',
        metadataToken,
        declaringTypeName: 'RimWorld.SomeClass',
        namespace: 'RimWorld',
        methodName,
        signature: `void ${methodName}()`,
        isStatic: false,
    };
}

async function mountSection(
    props: {
        initialTarget?: BrowsedMethod | null;
        targetMethod?: BrowsedMethod | null;
        dedupeKey?: string | null;
    } = {},
) {
    const wrapper = mount(ScaffoldSection, {
        props: {
            initialTarget: props.initialTarget ?? null,
            targetMethod: props.targetMethod ?? null,
            dedupeKey: props.dedupeKey ?? null,
        },
    });
    await flushMicrotasks();
    return wrapper;
}

async function generate(
    wrapper: Awaited<ReturnType<typeof mountSection>>,
    directory = '/dev/patches/Generated',
) {
    await wrapper.find('.path-input').setValue(directory);
    await wrapper.find('button.primary').trigger('click');
    await flushMicrotasks();
}

describe('ScaffoldSection', () => {
    beforeEach(() => {
        vi.clearAllMocks();
        localStorage.clear();
        settings.aiPromptGeneratorEnabled = true;
        vi.mocked(fetchSuggestedScaffoldProjectName).mockResolvedValue(
            'DebugAssistancePatch',
        );
    });

    it('seeds the project name from the initial target, not the current one', async () => {
        const initialTarget = method('Initial', 1);
        await mountSection({
            initialTarget,
            targetMethod: method('Current', 2),
        });

        expect(fetchSuggestedScaffoldProjectName).toHaveBeenCalledWith({
            assemblyFullName: initialTarget.assemblyFullName,
            metadataToken: 1,
        });
    });

    it('disables Generate until both a directory and a project name are given', async () => {
        const wrapper = await mountSection();
        const generateButton = wrapper.find('button.primary');

        expect(generateButton.attributes('disabled')).toBeDefined();

        await wrapper.find('.path-input').setValue('/dev/patches/Generated');
        expect(generateButton.attributes('disabled')).toBeUndefined();

        await wrapper.find('.scaffold-name-input').setValue('  ');
        expect(generateButton.attributes('disabled')).toBeDefined();
    });

    it('generates the project for the current target method, trimming its inputs', async () => {
        const targetMethod = method('Current', 2);
        const wrapper = await mountSection({ targetMethod });
        vi.mocked(scaffoldHotPatchProject).mockResolvedValueOnce({
            success: true,
            agentFiles: [],
        });

        await wrapper.find('.scaffold-name-input').setValue(' MyProject ');
        await generate(wrapper, ' /dev/patches/Generated ');

        expect(scaffoldHotPatchProject).toHaveBeenCalledWith(
            '/dev/patches/Generated',
            'MyProject',
            {
                assemblyFullName: targetMethod.assemblyFullName,
                metadataToken: 2,
            },
            null,
        );
        expect(wrapper.find('.status:not(.error)').text()).toBe(
            'HotPatch.ScaffoldSuccess(/dev/patches/Generated)',
        );
    });

    it('emits where the generated project will build to, when the server says', async () => {
        const wrapper = await mountSection();
        vi.mocked(scaffoldHotPatchProject).mockResolvedValueOnce({
            success: true,
            projectDirectory: '/dev/patches/Generated',
            expectedAssemblyPath: '/dev/patches/Generated/bin/Generated.dll',
            agentFiles: [],
        });

        await generate(wrapper);

        expect(wrapper.emitted('expectedAssemblyPath')).toEqual([
            ['/dev/patches/Generated/bin/Generated.dll'],
        ]);
    });

    it('emits nothing when the server does not say where the project will build to', async () => {
        const wrapper = await mountSection();
        vi.mocked(scaffoldHotPatchProject).mockResolvedValueOnce({
            success: true,
            agentFiles: [],
        });

        await generate(wrapper);

        expect(wrapper.emitted('expectedAssemblyPath')).toBeUndefined();
    });

    it('shows a generic failure when the server gives no error', async () => {
        const wrapper = await mountSection();
        vi.mocked(scaffoldHotPatchProject).mockResolvedValueOnce({
            success: false,
            agentFiles: [],
        });

        await generate(wrapper);

        expect(wrapper.find('.status.error').text()).toBe(
            'HotPatch.ScaffoldFailed',
        );
        expect(wrapper.emitted('expectedAssemblyPath')).toBeUndefined();
    });

    it('copies a debug prompt pointing at the directory the server reported', async () => {
        const writeText = vi.fn().mockResolvedValueOnce(undefined);
        Object.defineProperty(navigator, 'clipboard', {
            value: { writeText },
            configurable: true,
        });
        const wrapper = await mountSection({ dedupeKey: 'error-key' });
        vi.mocked(scaffoldHotPatchProject).mockResolvedValueOnce({
            success: true,
            projectDirectory: '/dev/patches/Generated/MyProject',
            agentFiles: [],
        });
        await generate(wrapper);
        vi.mocked(fetchHotPatchDebugPrompt).mockResolvedValueOnce(
            '# the prompt',
        );

        await wrapper.find('.copy-debug-prompt').trigger('click');
        await flushMicrotasks();

        expect(fetchHotPatchDebugPrompt).toHaveBeenCalledWith(
            'error-key',
            '/dev/patches/Generated/MyProject',
            null,
        );
        expect(writeText).toHaveBeenCalledWith('# the prompt');
        expect(wrapper.text()).toContain('HotPatch.CopyDebugPromptCopied');
    });

    it('names the error or probe hit it was opened from as the project source', async () => {
        const wrapper = await mountSection({ dedupeKey: 'error-key' });
        vi.mocked(scaffoldHotPatchProject).mockResolvedValueOnce({
            success: true,
            agentFiles: [],
        });

        await generate(wrapper);

        expect(scaffoldHotPatchProject).toHaveBeenCalledWith(
            '/dev/patches/Generated',
            'DebugAssistancePatch',
            null,
            'error-key',
        );
    });

    it('tells the player about the DEBUG-TASK.md when one was written', async () => {
        const wrapper = await mountSection({ dedupeKey: 'error-key' });
        vi.mocked(scaffoldHotPatchProject).mockResolvedValueOnce({
            success: true,
            agentFiles: ['CLAUDE.md', 'DEBUG-TASK.md'],
        });

        await generate(wrapper);

        expect(wrapper.find('.agent-files-note').text()).toBe(
            'HotPatch.ScaffoldWroteDebugTask',
        );
    });

    it('tells the player about the CLAUDE.md when only that was written', async () => {
        const wrapper = await mountSection();
        vi.mocked(scaffoldHotPatchProject).mockResolvedValueOnce({
            success: true,
            agentFiles: ['CLAUDE.md'],
        });

        await generate(wrapper);

        expect(wrapper.find('.agent-files-note').text()).toBe(
            'HotPatch.ScaffoldWroteAgentInstructions',
        );
    });

    it('says nothing about agent files when none were written', async () => {
        const wrapper = await mountSection();
        vi.mocked(scaffoldHotPatchProject).mockResolvedValueOnce({
            success: true,
            agentFiles: [],
        });

        await generate(wrapper);

        expect(wrapper.find('.agent-files-note').exists()).toBe(false);
    });
});
