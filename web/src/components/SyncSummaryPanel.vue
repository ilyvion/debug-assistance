<script setup lang="ts">
import { computed } from 'vue';

import { t } from '../translations';
import type { SyncFailure, SyncSummary } from '../types';

const props = defineProps<{
    summary: SyncSummary;
    // Whether the summary came from a reload the server ran on its own for a watched assembly.
    automatic: boolean;
}>();

const emit = defineEmits<{
    dismiss: [];
}>();

const isEmpty = computed(
    () =>
        props.summary.replaced.length +
            props.summary.added.length +
            props.summary.removed.length +
            props.summary.failed.length +
            props.summary.skipped.length ===
        0,
);

const groups = computed(() => [
    {
        key: 'replaced',
        label: 'HotPatch.SyncReplaced',
        patches: props.summary.replaced,
    },
    {
        key: 'added',
        label: 'HotPatch.SyncAdded',
        patches: props.summary.added,
    },
    {
        key: 'removed',
        label: 'HotPatch.SyncRemoved',
        patches: props.summary.removed,
    },
    {
        key: 'skipped',
        label: 'HotPatch.SyncSkipped',
        patches: props.summary.skipped,
    },
]);

function describeFailure(failure: SyncFailure): string {
    switch (failure.reason) {
        case 'NotFound':
            return t('HotPatch.SyncReasonNotFound');
        case 'Incompatible':
            return t('HotPatch.SyncReasonIncompatible');
        case 'ApplyFailed':
            return failure.error ?? t('HotPatch.ApplyFailed');
    }
}
</script>

<template>
    <div class="sync-summary">
        <div class="sync-summary-header">
            <p>
                {{
                    automatic
                        ? t('HotPatch.AutoSyncSummaryTitle')
                        : t('HotPatch.SyncSummaryTitle')
                }}
            </p>
            <button
                type="button"
                class="dismiss-sync-summary"
                :title="t('HotPatch.Close')"
                @click="emit('dismiss')"
            >
                ✕
            </button>
        </div>
        <p v-if="isEmpty" class="status empty">
            {{ t('HotPatch.SyncNothing') }}
        </p>
        <template v-for="group in groups" :key="group.key">
            <div
                v-if="group.patches.length > 0"
                :class="['sync-group', `sync-${group.key}`]"
            >
                <p>
                    {{ t(group.label, group.patches.length) }}
                </p>
                <ul>
                    <li v-for="(patch, index) in group.patches" :key="index">
                        {{ patch.patchType }}
                        {{ patch.targetDescription }}
                        <span class="sync-patch-method">{{
                            patch.patchMethodDescription
                        }}</span>
                    </li>
                </ul>
            </div>
        </template>
        <div v-if="summary.failed.length > 0" class="sync-group sync-failed">
            <p>
                {{ t('HotPatch.SyncFailed', summary.failed.length) }}
            </p>
            <ul>
                <li v-for="(failure, index) in summary.failed" :key="index">
                    {{ failure.patchType }}
                    {{ failure.targetDescription }}
                    <span class="sync-patch-method">{{
                        failure.patchMethodDescription
                    }}</span>
                    <span class="sync-failure-reason">{{
                        describeFailure(failure)
                    }}</span>
                </li>
            </ul>
        </div>
    </div>
</template>

<style scoped>
.sync-summary {
    margin-top: 8px;
    padding: 8px 10px;
    border: 1px solid var(--border);
    border-radius: 6px;
    font-size: 13px;
}

.sync-summary p {
    margin: 0;
}

.status {
    font-size: 13px;
}

.status.empty {
    color: var(--text-muted);
}

.sync-summary-header {
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 8px;
    font-weight: 600;
}

.dismiss-sync-summary {
    border: none;
    background: transparent;
    padding: 2px 6px;
}

.sync-group {
    margin-top: 6px;
}

.sync-group ul {
    margin: 2px 0 0;
    padding-left: 18px;
}

.sync-group li {
    overflow-wrap: anywhere;
}

.sync-patch-method,
.sync-failure-reason {
    display: block;
    font-size: 12px;
    color: var(--text-muted);
}

.sync-failed .sync-failure-reason {
    color: var(--danger);
}
</style>
