<script setup lang="ts">
import { ref, watch } from 'vue';

import {
    fetchHotPatchDebugPrompt,
    fetchSuggestedScaffoldProjectName,
    scaffoldHotPatchProject,
} from '../api';
import { describeError } from '../describeError';
import { loadLastPath, saveLastPath } from '../lastPaths';
import { toMethodRef } from '../methodRef';
import { settings } from '../settings';
import { t } from '../translations';
import type { BrowsedMethod } from '../types';
import FileBrowser from './FileBrowser.vue';

const props = defineProps<{
    // The target the hot patch view opened with; only read once, to seed the project name.
    initialTarget: BrowsedMethod | null;
    targetMethod: BrowsedMethod | null;
    // Identifies which captured error or probe hit the debug-prompt button and the generated
    // project's DEBUG-TASK.md describe. Null when there is none to attribute a prompt to, so that
    // button never renders at all.
    dedupeKey: string | null;
}>();

const emit = defineEmits<{
    // Where the generated project will build its assembly to.
    expectedAssemblyPath: [path: string];
}>();

const directory = ref(loadLastPath('scaffold-directory'));
watch(directory, (value) => {
    saveLastPath('scaffold-directory', value);
});
const projectName = ref('');
const scaffolding = ref(false);
const scaffoldError = ref<string | null>(null);
const scaffoldSuccess = ref<string | null>(null);
const scaffoldAgentFilesNote = ref<string | null>(null);
// The last successfully scaffolded project's directory -- the debug-prompt button below needs a
// real, existing project to point the AI agent at, so it stays disabled until this is set.
const scaffoldedProjectDirectory = ref<string | null>(null);

const copyingDebugPrompt = ref(false);
const debugPromptError = ref<string | null>(null);
const debugPromptCopied = ref(false);

// Seeded once from whichever target the panel opened with (the pre-filled frame, or the
// generic default for the from-scratch entry point) -- the player can freely retype it afterwards,
// it doesn't track further changes to targetMethod. Fetched from the server rather than built here
// so it always matches ProjectScaffolder.SuggestProjectName, including its truncation to
// RimWorld's file name length limit.
void fetchSuggestedScaffoldProjectName(
    props.initialTarget ? toMethodRef(props.initialTarget) : null,
).then((name) => {
    projectName.value = name;
});

async function scaffold() {
    const trimmedDirectory = directory.value.trim();
    const trimmedProjectName = projectName.value.trim();
    if (!trimmedDirectory || !trimmedProjectName) {
        return;
    }
    scaffolding.value = true;
    scaffoldError.value = null;
    scaffoldSuccess.value = null;
    scaffoldAgentFilesNote.value = null;
    try {
        const result = await scaffoldHotPatchProject(
            trimmedDirectory,
            trimmedProjectName,
            props.targetMethod ? toMethodRef(props.targetMethod) : null,
            props.dedupeKey,
        );
        if (result.success) {
            scaffoldedProjectDirectory.value =
                result.projectDirectory ?? trimmedDirectory;
            if (result.expectedAssemblyPath) {
                emit('expectedAssemblyPath', result.expectedAssemblyPath);
            }
            scaffoldSuccess.value = t(
                'HotPatch.ScaffoldSuccess',
                result.projectDirectory ?? trimmedDirectory,
            );
            scaffoldAgentFilesNote.value = result.agentFiles.includes(
                'DEBUG-TASK.md',
            )
                ? t('HotPatch.ScaffoldWroteDebugTask')
                : result.agentFiles.includes('CLAUDE.md')
                  ? t('HotPatch.ScaffoldWroteAgentInstructions')
                  : null;
        } else {
            scaffoldError.value = result.error ?? t('HotPatch.ScaffoldFailed');
        }
    } catch (err) {
        scaffoldError.value = describeError(err);
    } finally {
        scaffolding.value = false;
    }
}

async function copyDebugPrompt() {
    if (!props.dedupeKey || !scaffoldedProjectDirectory.value) {
        return;
    }
    debugPromptError.value = null;
    debugPromptCopied.value = false;
    copyingDebugPrompt.value = true;
    try {
        const prompt = await fetchHotPatchDebugPrompt(
            props.dedupeKey,
            scaffoldedProjectDirectory.value,
            props.targetMethod ? toMethodRef(props.targetMethod) : null,
        );
        await navigator.clipboard.writeText(prompt);
        debugPromptCopied.value = true;
    } catch (err) {
        debugPromptError.value = describeError(err);
    } finally {
        copyingDebugPrompt.value = false;
    }
}
</script>

<template>
    <section class="scaffold-section">
        <h4>{{ t('HotPatch.ScaffoldSectionTitle') }}</h4>
        <label class="scaffold-name-label">
            {{ t('HotPatch.ScaffoldProjectNameLabel') }}
            <input
                v-model="projectName"
                type="text"
                class="scaffold-name-input"
            />
        </label>
        <FileBrowser v-model="directory" mode="dir" />
        <div class="scaffold-buttons">
            <button
                type="button"
                class="primary"
                :disabled="
                    scaffolding ||
                    directory.trim() === '' ||
                    projectName.trim() === ''
                "
                @click="scaffold"
            >
                {{ t('HotPatch.Generate') }}
            </button>
            <button
                v-if="dedupeKey && settings.aiPromptGeneratorEnabled"
                type="button"
                class="copy-debug-prompt"
                :disabled="copyingDebugPrompt || !scaffoldedProjectDirectory"
                :title="
                    scaffoldedProjectDirectory
                        ? t('HotPatch.CopyDebugPromptTooltip')
                        : t('HotPatch.CopyDebugPromptNeedsScaffold')
                "
                @click="copyDebugPrompt"
            >
                <span v-if="copyingDebugPrompt" class="spinner" />
                {{ t('HotPatch.CopyDebugPrompt') }}
            </button>
        </div>
        <p v-if="scaffoldError" class="status error">
            {{ scaffoldError }}
        </p>
        <p v-if="scaffoldSuccess" class="status">
            {{ scaffoldSuccess }}
        </p>
        <p v-if="scaffoldAgentFilesNote" class="status agent-files-note">
            {{ scaffoldAgentFilesNote }}
        </p>
        <p v-if="debugPromptCopied" class="status">
            {{ t('HotPatch.CopyDebugPromptCopied') }}
        </p>
        <p v-if="debugPromptError" class="status error">
            {{ t('HotPatch.CopyDebugPromptFailed', debugPromptError) }}
        </p>
    </section>
</template>

<style scoped>
section h4 {
    margin: 0 0 8px;
    font-size: 13px;
}

.status {
    margin: 6px 0 0;
    font-size: 13px;
}

.scaffold-name-label {
    display: flex;
    align-items: center;
    gap: 8px;
    margin-bottom: 8px;
    font-size: 13px;
}

.scaffold-name-input {
    flex: 1;
}

.scaffold-buttons {
    display: flex;
    align-items: center;
    gap: 8px;
    margin-top: 8px;
}

.copy-debug-prompt {
    display: inline-flex;
    align-items: center;
    gap: 6px;
}
</style>
