<script setup lang="ts">
import { ref } from 'vue';

import { t } from '../translations';
import type { LoadedAssemblyEntry } from '../types';

defineProps<{
    entries: LoadedAssemblyEntry[];
    error: string | null;
}>();

const emit = defineEmits<{
    select: [entry: LoadedAssemblyEntry];
}>();

const expanded = ref(false);

function select(entry: LoadedAssemblyEntry) {
    expanded.value = false;
    emit('select', entry);
}
</script>

<template>
    <div class="loaded-assemblies">
        <button type="button" @click="expanded = !expanded">
            {{ t('HotPatch.LoadedAssembliesTitle') }}
        </button>
        <div v-if="expanded" class="panel browse-panel">
            <p v-if="error" class="status error">
                {{ error }}
            </p>
            <p v-else-if="entries.length === 0" class="status empty">
                {{ t('HotPatch.NoLoadedAssemblies') }}
            </p>
            <ul v-else class="browse-list">
                <li
                    v-for="entry in entries"
                    :key="entry.path"
                    class="entry"
                    @click="select(entry)"
                >
                    <span class="name"
                        >{{ entry.assemblyName }}#{{ entry.generation }}</span
                    >
                    <span v-if="entry.watching" class="watching-tag">{{
                        t('HotPatch.WatchingTag')
                    }}</span>
                    <span class="meta">{{ entry.path }}</span>
                </li>
            </ul>
        </div>
    </div>
</template>

<style scoped>
.loaded-assemblies {
    margin-top: 8px;
}

.browse-panel {
    margin-top: 6px;
}

.status {
    margin: 6px 0 0;
    font-size: 13px;
}

.status.empty {
    color: var(--text-muted);
}

.entry {
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 8px;
    padding: 6px 8px;
    cursor: pointer;
    font-size: 13px;
}

.entry:hover {
    background: var(--bg-hover);
}

.name {
    flex-shrink: 0;
    font-weight: 600;
}

.meta {
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
    color: var(--text-muted);
    font-size: 12px;
}

.watching-tag {
    flex-shrink: 0;
    color: var(--text-muted);
    font-size: 12px;
}
</style>
