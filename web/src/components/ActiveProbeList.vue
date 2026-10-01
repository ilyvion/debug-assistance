<script setup lang="ts">
import { onMounted, onUnmounted, ref } from 'vue';

import { fetchActiveProbes, removeActiveProbe } from '../api';
import { describeError } from '../describeError';
import { t } from '../translations';
import type { ActiveProbe } from '../types';

const POLL_INTERVAL_MS = 3000;

const probes = ref<ActiveProbe[]>([]);
const error = ref<string | null>(null);
const pendingRemove = ref<string | null>(null);

async function refresh() {
    try {
        probes.value = await fetchActiveProbes();
        error.value = null;
    } catch (err) {
        error.value = describeError(err);
    }
}

async function remove(id: string) {
    try {
        await removeActiveProbe(id);
        pendingRemove.value = null;
        await refresh();
    } catch (err) {
        error.value = describeError(err);
    }
}

let pollHandle: number | undefined;

onMounted(() => {
    void refresh();
    pollHandle = window.setInterval(() => void refresh(), POLL_INTERVAL_MS);
});

onUnmounted(() => {
    if (pollHandle !== undefined) {
        window.clearInterval(pollHandle);
    }
});

defineExpose({ refresh });
</script>

<template>
    <section class="active-probes-section">
        <h4>{{ t('HotPatch.ActiveProbesTitle') }}</h4>
        <p v-if="error" class="status error">
            {{ error }}
        </p>
        <p v-else-if="probes.length === 0" class="status empty">
            {{ t('HotPatch.NoActiveProbes') }}
        </p>
        <ul v-else class="active-probe-list">
            <li v-for="probe in probes" :key="probe.id">
                <div class="active-probe-row">
                    <div class="target">
                        {{ probe.targetDisplayName }}
                    </div>
                    <div class="probe-summary">
                        {{
                            t(
                                'HotPatch.ProbeSummary',
                                probe.totalInvocationCount,
                                probe.uniqueHitCount,
                            )
                        }}
                    </div>
                    <p
                        v-if="!probe.isActive"
                        class="status warning probe-capped"
                    >
                        {{
                            probe.capReason === 'Failed'
                                ? t('HotPatch.ProbeStoppedOnFailure')
                                : t('HotPatch.ProbeCapReached')
                        }}
                    </p>
                    <button
                        type="button"
                        class="remove-probe"
                        :title="t('HotPatch.StopProbe')"
                        @click="pendingRemove = probe.id"
                    >
                        🗑
                    </button>
                </div>
                <div v-if="pendingRemove === probe.id" class="confirm">
                    {{ t('HotPatch.StopProbeConfirm') }}
                    <button type="button" @click="remove(probe.id)">
                        {{ t('HotPatch.Confirm') }}
                    </button>
                    <button type="button" @click="pendingRemove = null">
                        {{ t('HotPatch.Cancel') }}
                    </button>
                </div>
            </li>
        </ul>
    </section>
</template>

<style scoped>
.active-probes-section {
    margin-top: 16px;
    padding-top: 12px;
    border-top: 1px solid var(--border);
}

section h4 {
    margin: 0 0 8px;
    font-size: 13px;
}

.status {
    margin: 6px 0 0;
    font-size: 13px;
}

.status.warning {
    color: var(--danger);
}

.status.empty {
    color: var(--text-muted);
}

.active-probe-list {
    list-style: none;
    margin: 0;
    padding: 0;
}

.active-probe-list li {
    padding: 6px 0;
    border-top: 1px solid var(--border);
}

.active-probe-list li:first-child {
    border-top: none;
}

.active-probe-row {
    display: flex;
    align-items: center;
    gap: 8px;
}

.target {
    flex: 1;
    min-width: 0;
    font-size: 13px;
    font-weight: 600;
    overflow-wrap: anywhere;
}

.probe-summary {
    font-size: 12px;
    color: var(--text-muted);
    white-space: nowrap;
}

.probe-capped {
    margin: 2px 0 0;
    width: 100%;
}

.remove-probe {
    background: transparent;
    border: none;
    padding: 4px 6px;
    font-size: 12px;
}

.remove-probe:hover:not(:disabled) {
    background: var(--bg-danger-hover);
}

.confirm {
    display: flex;
    align-items: center;
    gap: 8px;
    flex-wrap: wrap;
    color: var(--text-muted);
    font-size: 13px;
    margin-top: 6px;
    width: 100%;
}
</style>
