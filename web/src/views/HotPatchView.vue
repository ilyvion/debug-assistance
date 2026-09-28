<script setup lang="ts">
import { ref, watch } from 'vue';

import { addProbe, applyHotPatch, fetchActiveHotPatches } from '../api';
import ActivePatchList from '../components/ActivePatchList.vue';
import ActiveProbeList from '../components/ActiveProbeList.vue';
import ConveniencePatchesDialog from '../components/ConveniencePatchesDialog.vue';
import DiscoveredPatchesDialog from '../components/DiscoveredPatchesDialog.vue';
import FileBrowser from '../components/FileBrowser.vue';
import LoadedAssemblyList from '../components/LoadedAssemblyList.vue';
import MethodPicker from '../components/MethodPicker.vue';
import PageHeader from '../components/PageHeader.vue';
import ReloadPatchesDialog from '../components/ReloadPatchesDialog.vue';
import ScaffoldSection from '../components/ScaffoldSection.vue';
import SyncSummaryPanel from '../components/SyncSummaryPanel.vue';
import { describeError } from '../describeError';
import { useHotPatchAssembly } from '../hotPatchAssembly';
import { toMethodRef } from '../methodRef';
import { t } from '../translations';
import type {
    ActivePatch,
    BrowsedMethod,
    HarmonyPatchTypeName,
} from '../types';

const props = defineProps<{
    // Pre-fills the target-method picker from a captured frame's own resolved method (the
    // "Patch this method" entry point); null for the topbar's from-scratch entry point. Supplied
    // by the /hotpatch route's props function, which reads it from hotPatchNav.ts.
    initialTarget?: BrowsedMethod | null;
    // Set alongside initialTarget by the same "Patch this method" entry point -- identifies which
    // captured error ScaffoldSection's debug-prompt button should describe. Null for the topbar's
    // from-scratch entry point, where there is no error to attribute a prompt to.
    dedupeKey?: string | null;
}>();

const activePatches = ref<ActivePatch[]>([]);
const activeError = ref<string | null>(null);

async function refreshActive() {
    try {
        activePatches.value = await fetchActiveHotPatches();
        activeError.value = null;
    } catch (err) {
        activeError.value = describeError(err);
    }
}

void refreshActive();

const patchMethod = ref<BrowsedMethod | null>(null);
const patchMethodPicker = ref<InstanceType<typeof MethodPicker> | null>(null);
// Reloading the same path still yields a brand-new Assembly instance server-side (see
// LiveAssemblyLoader.Load) -- bumped on every switch useHotPatchAssembly reports, so the
// patch-method picker below remounts even when `loadedPath` itself hasn't changed, instead of
// showing a stale browsed tree.
const patchMethodPickerGeneration = ref(0);

const {
    assemblyPath,
    loadedPath,
    loadedAssemblyName,
    loadedGeneration,
    removedNotice,
    syncSummary,
    syncSummaryIsAutomatic,
    loadError,
    loading,
    pendingReload,
    loadedAssemblies,
    loadedAssembliesError,
    loadedPathWatching,
    settingWatch,
    watchError,
    discoveredPatches,
    showDiscoveredPatches,
    loadAssembly,
    cancelReload,
    selectLoadedAssembly,
    setWatch,
} = useHotPatchAssembly({
    onAssemblySwitched: () => {
        patchMethod.value = null;
        patchMethodPickerGeneration.value++;
    },
    refreshActivePatches: refreshActive,
});

// Opened from either the patch-method section (once an assembly is loaded) or the placeholder in
// its place (before one is) -- convenience patches need only a target method, never a loaded
// hot-patch assembly.
const showConveniencePatches = ref(false);

const targetMethod = ref<BrowsedMethod | null>(props.initialTarget ?? null);
const patchType = ref<HarmonyPatchTypeName>('Prefix');
// Lets a player who suspects PatchCompatibility.IsCompatible got their case wrong fall back to
// browsing every method in the loaded assembly, unfiltered.
const compatibilityFilterEnabled = ref(true);
// Shared between the target-method and patch-method pickers, so toggling it once affects both.
const highlightMatchesEnabled = ref(true);
// Switching patch type can turn an already-selected patch method incompatible, so drive "Change"
// the same way a successful Apply does -- the player lands back in the type they chose it from
// and can re-select it in one click if it's still valid for the new patch type.
watch(patchType, () => {
    if (patchMethod.value) {
        patchMethodPicker.value?.change();
    }
});
const applyError = ref<string | null>(null);
const applying = ref(false);

const activeProbeList = ref<InstanceType<typeof ActiveProbeList> | null>(null);
const addingProbe = ref(false);
const addProbeError = ref<string | null>(null);

async function addProbeForTarget() {
    if (!targetMethod.value) {
        return;
    }
    addingProbe.value = true;
    addProbeError.value = null;
    try {
        const result = await addProbe(toMethodRef(targetMethod.value));
        if (result.success) {
            await activeProbeList.value?.refresh();
        } else {
            addProbeError.value = result.error ?? t('HotPatch.AddProbeFailed');
        }
    } catch (err) {
        addProbeError.value = describeError(err);
    } finally {
        addingProbe.value = false;
    }
}

async function apply() {
    if (!targetMethod.value || !patchMethod.value || !loadedPath.value) {
        return;
    }
    applying.value = true;
    applyError.value = null;
    try {
        const result = await applyHotPatch(
            toMethodRef(targetMethod.value),
            toMethodRef(patchMethod.value),
            patchType.value,
            loadedPath.value,
        );
        if (result.success) {
            await refreshActive();
            // Picking another patch method almost always means patching a different method off
            // the same type, not reapplying the one just applied -- so drive "Change" for the
            // player and land them back where this one was chosen from.
            patchMethodPicker.value?.change();
        } else {
            applyError.value = result.error ?? t('HotPatch.ApplyFailed');
        }
    } catch (err) {
        applyError.value = describeError(err);
    } finally {
        applying.value = false;
    }
}
</script>

<template>
    <div class="hotpatch-view">
        <PageHeader current="hotpatch" :title="t('HotPatch.Title')">
            <p class="warning">{{ t('HotPatch.NoSandboxWarning') }}</p>
        </PageHeader>

        <div class="hotpatch-body">
            <aside class="active-patches-pane">
                <ActivePatchList
                    :patches="activePatches"
                    :error="activeError"
                    @removed="refreshActive"
                />
                <ActiveProbeList ref="activeProbeList" />
            </aside>

            <div class="hotpatch-main">
                <div class="setup-row">
                    <ScaffoldSection
                        class="setup-card"
                        :initial-target="props.initialTarget ?? null"
                        :target-method="targetMethod"
                        :dedupe-key="dedupeKey ?? null"
                        @expected-assembly-path="
                            (path) => (assemblyPath = path)
                        "
                    />

                    <section class="assembly-section setup-card">
                        <h4>{{ t('HotPatch.AssemblySectionTitle') }}</h4>
                        <FileBrowser
                            v-model="assemblyPath"
                            mode="file"
                            extension=".dll"
                        />
                        <div class="load-buttons">
                            <button
                                type="button"
                                class="primary"
                                :disabled="
                                    loading || assemblyPath.trim() === ''
                                "
                                :title="t('HotPatch.LoadTooltip')"
                                @click="loadAssembly(false)"
                            >
                                {{
                                    loadedPath !== null &&
                                    loadedPath === assemblyPath.trim()
                                        ? t('HotPatch.Reload')
                                        : t('HotPatch.Load')
                                }}
                            </button>
                            <button
                                type="button"
                                class="advanced-load"
                                :disabled="
                                    loading || assemblyPath.trim() === ''
                                "
                                :title="t('HotPatch.AdvancedLoadTooltip')"
                                @click="loadAssembly(true)"
                            >
                                {{ t('HotPatch.AdvancedLoad') }}
                            </button>
                        </div>
                        <p v-if="loadError" class="status error">
                            {{ loadError }}
                        </p>
                        <p v-if="loadedAssemblyName" class="status">
                            {{
                                t(
                                    'HotPatch.Loaded',
                                    loadedAssemblyName,
                                    loadedGeneration ?? 1,
                                )
                            }}
                        </p>
                        <label
                            v-if="loadedPath"
                            class="watch-label"
                            :title="t('HotPatch.WatchTooltip')"
                        >
                            <input
                                type="checkbox"
                                class="watch-toggle"
                                :checked="loadedPathWatching"
                                :disabled="settingWatch"
                                @change="
                                    setWatch(
                                        ($event.target as HTMLInputElement)
                                            .checked,
                                    )
                                "
                            />
                            {{ t('HotPatch.Watch') }}
                        </label>
                        <p v-if="watchError" class="status error watch-error">
                            {{ watchError }}
                        </p>
                        <ReloadPatchesDialog
                            v-if="pendingReload"
                            :patches="pendingReload.patches"
                            @cancel="cancelReload"
                            @confirm="(ids) => loadAssembly(true, ids)"
                        />
                        <SyncSummaryPanel
                            v-if="syncSummary"
                            :summary="syncSummary"
                            :automatic="syncSummaryIsAutomatic"
                            @dismiss="syncSummary = null"
                        />
                        <div v-if="removedNotice" class="status warning">
                            <p>
                                {{
                                    t(
                                        'HotPatch.PatchesRemovedBeforeReload',
                                        removedNotice.length,
                                    )
                                }}
                            </p>
                            <ul>
                                <li
                                    v-for="(
                                        description, index
                                    ) in removedNotice"
                                    :key="index"
                                >
                                    {{ description }}
                                </li>
                            </ul>
                        </div>

                        <LoadedAssemblyList
                            :entries="loadedAssemblies"
                            :error="loadedAssembliesError"
                            @select="selectLoadedAssembly"
                        />
                    </section>
                </div>

                <div class="browse-row">
                    <!-- Independent of the patch assembly below -- MethodPicker with path=null
                    browses every currently loaded assembly on its own, so the target doesn't need
                    to wait on a patch assembly being loaded first (and a pre-filled target shows
                    up immediately). -->
                    <section class="method-pane target-method-section">
                        <div class="section-header">
                            <h4>
                                {{ t('HotPatch.TargetMethodSectionTitle') }}
                            </h4>
                            <label
                                class="highlight-matches-label"
                                :title="t('HotPatch.HighlightMatchesTooltip')"
                            >
                                <input
                                    v-model="highlightMatchesEnabled"
                                    type="checkbox"
                                />
                                {{ t('HotPatch.HighlightMatches') }}
                            </label>
                        </div>
                        <MethodPicker
                            v-model="targetMethod"
                            :path="null"
                            :highlight-matches="highlightMatchesEnabled"
                        />
                        <button
                            type="button"
                            class="add-probe"
                            :disabled="addingProbe || !targetMethod"
                            :title="t('HotPatch.AddProbeTooltip')"
                            @click="addProbeForTarget"
                        >
                            <span v-if="addingProbe" class="spinner" />
                            {{ t('HotPatch.AddProbe') }}
                        </button>
                        <p v-if="addProbeError" class="status error">
                            {{ addProbeError }}
                        </p>
                    </section>

                    <div v-if="loadedPath" class="method-pane patch-pane">
                        <section class="patch-method-section">
                            <div class="section-header">
                                <h4>
                                    {{ t('HotPatch.PatchMethodSectionTitle') }}
                                </h4>
                                <label
                                    class="highlight-matches-label"
                                    :title="
                                        t('HotPatch.HighlightMatchesTooltip')
                                    "
                                >
                                    <input
                                        v-model="highlightMatchesEnabled"
                                        type="checkbox"
                                    />
                                    {{ t('HotPatch.HighlightMatches') }}
                                </label>
                            </div>

                            <button
                                type="button"
                                class="convenience-patches-button"
                                :disabled="!targetMethod"
                                @click="showConveniencePatches = true"
                            >
                                {{ t('HotPatch.BrowseConveniencePatches') }}
                            </button>

                            <label class="patch-type-label">
                                {{ t('HotPatch.PatchTypeLabel') }}
                                <select v-model="patchType">
                                    <option value="Prefix">Prefix</option>
                                    <option value="Postfix">Postfix</option>
                                    <option value="Transpiler">
                                        Transpiler
                                    </option>
                                    <option value="Finalizer">Finalizer</option>
                                    <option value="Replace">Replace</option>
                                </select>
                            </label>

                            <p v-if="patchType === 'Replace'" class="warning">
                                {{ t('HotPatch.ReplaceWarning') }}
                            </p>

                            <label
                                class="compatibility-filter-label"
                                :title="
                                    t(
                                        'HotPatch.OnlyShowCompatibleMethodsTooltip',
                                    )
                                "
                            >
                                <input
                                    v-model="compatibilityFilterEnabled"
                                    type="checkbox"
                                />
                                {{ t('HotPatch.OnlyShowCompatibleMethods') }}
                            </label>

                            <MethodPicker
                                ref="patchMethodPicker"
                                :key="patchMethodPickerGeneration"
                                v-model="patchMethod"
                                :path="loadedPath"
                                :target-method="
                                    compatibilityFilterEnabled
                                        ? targetMethod
                                        : null
                                "
                                :patch-type="patchType"
                                :highlight-matches="highlightMatchesEnabled"
                            />
                        </section>

                        <section class="apply-section">
                            <button
                                type="button"
                                class="primary"
                                :disabled="
                                    applying || !targetMethod || !patchMethod
                                "
                                @click="apply"
                            >
                                {{ t('HotPatch.Apply') }}
                            </button>
                            <p v-if="applyError" class="status error">
                                {{ applyError }}
                            </p>
                        </section>
                    </div>
                    <div v-else class="method-pane placeholder-pane">
                        <p class="status empty">
                            {{ t('HotPatch.PatchMethodNeedsAssembly') }}
                        </p>
                        <button
                            type="button"
                            :disabled="!targetMethod"
                            @click="showConveniencePatches = true"
                        >
                            {{ t('HotPatch.BrowseConveniencePatches') }}
                        </button>
                    </div>
                </div>
            </div>
        </div>

        <DiscoveredPatchesDialog
            v-if="showDiscoveredPatches && loadedPath"
            :patches="discoveredPatches"
            :source-assembly-path="loadedPath"
            @close="showDiscoveredPatches = false"
            @applied="refreshActive"
        />

        <ConveniencePatchesDialog
            v-if="showConveniencePatches && targetMethod"
            :target="toMethodRef(targetMethod)"
            @close="showConveniencePatches = false"
            @applied="refreshActive"
        />
    </div>
</template>

<style scoped>
.hotpatch-view {
    display: flex;
    flex-direction: column;
    height: 100vh;
}

.warning {
    margin: 0;
    color: var(--danger);
    font-size: 13px;
}

.hotpatch-body {
    flex: 1;
    display: grid;
    grid-template-columns: minmax(240px, 300px) 1fr;
    min-height: 0;
}

.active-patches-pane {
    border-right: 1px solid var(--border);
    padding: 12px;
    overflow-y: auto;
    min-height: 0;
}

.hotpatch-main {
    display: flex;
    flex-direction: column;
    gap: 16px;
    padding: 16px;
    min-height: 0;
    overflow-y: auto;
}

.setup-row {
    flex: 0 0 auto;
    display: flex;
    flex-wrap: wrap;
    gap: 16px;
}

.setup-card {
    flex: 1 1 360px;
    min-width: 0;
    background: var(--bg-alt);
    border: 1px solid var(--border);
    border-radius: 8px;
    padding: 12px 14px;
}

.browse-row {
    flex: 1;
    display: flex;
    flex-wrap: wrap;
    gap: 16px;
    min-height: 420px;
}

.method-pane {
    flex: 1 1 420px;
    min-width: 0;
    display: flex;
    flex-direction: column;
    min-height: 0;
    background: var(--bg-alt);
    border: 1px solid var(--border);
    border-radius: 8px;
    padding: 12px 14px;
}

.method-pane.patch-pane {
    gap: 14px;
}

.method-pane .patch-method-section {
    flex: 1;
    display: flex;
    flex-direction: column;
    min-height: 0;
}

.method-pane .apply-section {
    flex: 0 0 auto;
}

.placeholder-pane {
    align-items: center;
    justify-content: center;
    gap: 8px;
    background: transparent;
    border-style: dashed;
    text-align: center;
}

section h4 {
    margin: 0 0 8px;
    font-size: 13px;
}

.section-header {
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: 8px;
    margin-bottom: 8px;
}

.section-header h4 {
    margin: 0;
}

.highlight-matches-label {
    display: flex;
    align-items: center;
    gap: 6px;
    font-size: 13px;
    white-space: nowrap;
    color: var(--text-muted);
}

.load-buttons {
    display: flex;
    align-items: center;
    gap: 8px;
    margin-top: 8px;
}

.convenience-patches-button {
    margin-bottom: 8px;
}

.patch-type-label {
    display: flex;
    align-items: center;
    gap: 8px;
    margin-bottom: 8px;
    font-size: 13px;
}

.compatibility-filter-label {
    display: flex;
    align-items: center;
    gap: 6px;
    margin-bottom: 8px;
    font-size: 13px;
    width: fit-content;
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

.watch-label {
    display: flex;
    align-items: center;
    gap: 6px;
    margin-top: 6px;
    font-size: 13px;
    width: fit-content;
}

.add-probe {
    margin-top: 8px;
    display: inline-flex;
    align-items: center;
    gap: 6px;
}
</style>
