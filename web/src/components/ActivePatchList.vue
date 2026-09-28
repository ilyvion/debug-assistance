<script setup lang="ts">
import { ref, watch } from 'vue';

import { t } from '../translations';
import type { ActivePatch } from '../types';
import RemovePatchesDialog from './RemovePatchesDialog.vue';

const props = defineProps<{
    patches: ActivePatch[];
    error: string | null;
}>();

const emit = defineEmits<{
    removed: [];
}>();

const selectedIds = ref<Set<string>>(new Set());
// Set to the patch(es) a trash icon or 'Remove selected' was just clicked for -- the
// RemovePatchesDialog itself does the removing and the confirming, this just tells it what to
// offer.
const removeDialogPatches = ref<ActivePatch[] | null>(null);

watch(
    () => props.patches,
    (patches) => {
        const stillActive = new Set(patches.map((patch) => patch.id));
        selectedIds.value = new Set(
            [...selectedIds.value].filter((id) => stillActive.has(id)),
        );
    },
);

function toggleSelected(id: string) {
    const next = new Set(selectedIds.value);
    if (next.has(id)) {
        next.delete(id);
    } else {
        next.add(id);
    }
    selectedIds.value = next;
}

function toggleSelectAll() {
    selectedIds.value =
        selectedIds.value.size === props.patches.length
            ? new Set()
            : new Set(props.patches.map((patch) => patch.id));
}

function patchTypeClass(patchType: string): string {
    return `patch-type-${patchType.toLowerCase()}`;
}

function removeSelected() {
    removeDialogPatches.value = props.patches.filter((patch) =>
        selectedIds.value.has(patch.id),
    );
}

function onRemoved() {
    selectedIds.value = new Set();
    emit('removed');
}
</script>

<template>
    <section class="active-patches-section">
        <h4>{{ t('HotPatch.ActivePatchesTitle') }}</h4>
        <p v-if="error" class="status error">
            {{ error }}
        </p>
        <p v-else-if="patches.length === 0" class="status empty">
            {{ t('HotPatch.NoActivePatches') }}
        </p>
        <template v-else>
            <div class="active-list-toolbar">
                <label class="select-all-label">
                    <input
                        type="checkbox"
                        :checked="selectedIds.size === patches.length"
                        @change="toggleSelectAll"
                    />
                    {{ t('HotPatch.SelectAll') }}
                </label>
                <button
                    type="button"
                    :disabled="selectedIds.size === 0"
                    @click="removeSelected"
                >
                    {{ t('HotPatch.RemoveSelected', selectedIds.size) }}
                </button>
            </div>
            <ul class="active-list">
                <li v-for="patch in patches" :key="patch.id">
                    <div class="active-list-row">
                        <input
                            type="checkbox"
                            class="patch-checkbox"
                            :checked="selectedIds.has(patch.id)"
                            @change="toggleSelected(patch.id)"
                        />
                        <button
                            type="button"
                            class="remove-patch"
                            :title="t('HotPatch.Remove')"
                            @click="removeDialogPatches = [patch]"
                        >
                            🗑
                        </button>
                        <span
                            class="patch-type-badge"
                            :class="patchTypeClass(patch.patchType)"
                            >{{ patch.patchType }}</span
                        >
                        <div class="target">
                            {{ patch.targetDescription }}
                        </div>
                        <div class="patch-summary-method">
                            {{ patch.patchMethodDescription }}
                        </div>
                        <div class="patch-summary-source">
                            {{ patch.sourceAssemblyName }}#{{
                                patch.sourceAssemblyGeneration
                            }}
                        </div>
                    </div>
                </li>
            </ul>
        </template>
    </section>

    <RemovePatchesDialog
        v-if="removeDialogPatches"
        :patches="removeDialogPatches"
        @close="removeDialogPatches = null"
        @removed="onRemoved"
    />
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

.status.empty {
    color: var(--text-muted);
}

.active-list-toolbar {
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 8px;
    margin-bottom: 8px;
    font-size: 13px;
}

.select-all-label {
    display: flex;
    align-items: center;
    gap: 6px;
}

.active-list {
    list-style: none;
    margin: 0;
    padding: 0;
}

.active-list li {
    padding: 6px 0;
    border-top: 1px solid var(--border);
}

.active-list li:first-child {
    border-top: none;
}

/* Grid rather than flex so the checkbox/Remove button occupy a narrow first
column (stacked on their own rows) while the badge/target/method/source
lines share the full remaining width on theirs. */
.active-list-row {
    display: grid;
    grid-template-columns: auto 1fr;
    column-gap: 8px;
    row-gap: 2px;
    align-items: start;
}

.patch-checkbox {
    grid-column: 1;
    grid-row: 1;
    justify-self: center;
    margin-top: 3px;
}

.remove-patch {
    grid-column: 1;
    grid-row: 2;
    justify-self: center;
    background: transparent;
    border: none;
    padding: 4px 6px;
    font-size: 12px;
}

.remove-patch:hover:not(:disabled) {
    background: var(--bg-danger-hover);
}

.patch-type-badge {
    grid-column: 2;
    grid-row: 1;
    justify-self: start;
    padding: 1px 6px;
    border-radius: 4px;
    font-size: 11px;
    font-weight: 600;
    line-height: 1.4;
    color: var(--accent-text);
    background: var(--ctp-overlay1);
}

.patch-type-badge.patch-type-prefix {
    background: var(--ctp-blue);
}

.patch-type-badge.patch-type-postfix {
    background: var(--ctp-green);
}

.patch-type-badge.patch-type-transpiler {
    background: var(--ctp-mauve);
}

.patch-type-badge.patch-type-finalizer {
    background: var(--ctp-peach);
}

.patch-type-badge.patch-type-replace {
    background: var(--ctp-red);
}

.target,
.patch-summary-method,
.patch-summary-source {
    grid-column: 2;
    overflow-wrap: anywhere;
}

.target {
    font-size: 13px;
    font-weight: 600;
}

.patch-summary-method,
.patch-summary-source {
    font-size: 12px;
    color: var(--text-muted);
}
</style>
