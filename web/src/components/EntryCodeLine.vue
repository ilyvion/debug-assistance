<script setup lang="ts">
import { ref, watch } from 'vue';

import { t } from '../translations';

// A captured error's or probe hit's short code, with a button to copy it.
const props = defineProps<{
    code: string;
}>();

const copied = ref(false);

watch(
    () => props.code,
    () => {
        copied.value = false;
    },
);

async function copy() {
    await navigator.clipboard.writeText(props.code);
    copied.value = true;
}
</script>

<template>
    <p class="entry-code">
        {{ t('Common.EntryCode', code) }}
        <button
            type="button"
            class="copy-entry-code"
            :title="t('Common.CopyEntryCodeTooltip')"
            @click="copy"
        >
            {{ t('Common.CopyEntryCode') }}
        </button>
        <span v-if="copied" class="copied">
            {{ t('Common.CopyEntryCodeCopied') }}
        </span>
    </p>
</template>

<style scoped>
.entry-code {
    display: flex;
    align-items: center;
    gap: 6px;
    margin: 2px 0;
    color: var(--text-muted);
    font-size: 12px;
}

.copy-entry-code {
    font-size: 11px;
    padding: 1px 6px;
}
</style>
