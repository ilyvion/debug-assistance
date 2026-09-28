import { computed, onMounted, onUnmounted, ref, watch } from 'vue';

import {
    fetchLoadedHotPatchAssemblies,
    loadHotPatchAssembly,
    setHotPatchAssemblyWatch,
} from './api';
import { describeError } from './describeError';
import { loadLastPath, saveLastPath } from './lastPaths';
import { t } from './translations';
import type {
    ActivePatch,
    DiscoveredPatch,
    LoadedAssemblyEntry,
    SyncSummary,
} from './types';

const LOADED_ASSEMBLIES_POLL_INTERVAL_MS = 2000;

interface HotPatchAssemblyOptions {
    // Called whenever the loaded assembly becomes a different Assembly instance: a load, a switch to
    // another already-loaded assembly, or a reload the server ran on its own.
    onAssemblySwitched: () => void;
    refreshActivePatches: () => Promise<void>;
}

// The hot patch view's patch-assembly state: loading/reloading one, switching between those already
// loaded this session, watching one for rebuilds, and reflecting the reloads the server runs on its
// own for watched ones. Must be called from a component's setup, since it polls while mounted.
export function useHotPatchAssembly({
    onAssemblySwitched,
    refreshActivePatches,
}: HotPatchAssemblyOptions) {
    const assemblyPath = ref(loadLastPath('assembly'));
    watch(assemblyPath, (value) => {
        saveLastPath('assembly', value);
    });
    const loadedPath = ref<string | null>(null);
    const loadedAssemblyName = ref<string | null>(null);
    const loadedGeneration = ref<number | null>(null);
    const removedNotice = ref<string[] | null>(null);
    // Set after a sync load, until dismissed or replaced by the next load.
    const syncSummary = ref<SyncSummary | null>(null);
    // Whether syncSummary came from a reload the server ran on its own for a watched assembly.
    const syncSummaryIsAutomatic = ref(false);
    const loadError = ref<string | null>(null);
    const loading = ref(false);
    // Set while an advanced reload of a path with patches still active from its previous
    // generation is awaiting the player's remove/keep choice, via ReloadPatchesDialog -- the load
    // itself hasn't happened yet at this point.
    const pendingReload = ref<{ path: string; patches: ActivePatch[] } | null>(
        null,
    );

    const loadedAssemblies = ref<LoadedAssemblyEntry[]>([]);
    const loadedAssembliesError = ref<string | null>(null);

    const loadedPathWatching = computed(
        () =>
            loadedAssemblies.value.find(
                (entry) => entry.path === loadedPath.value,
            )?.watching ?? false,
    );
    const settingWatch = ref(false);
    const watchError = ref<string | null>(null);

    // The highest AutoReload.sequence already seen. Null until the first fetch, which only records
    // it, so reloads that happened before the panel opened aren't reported as new.
    let lastSeenAutoReloadSequence: number | null = null;

    // Set right after a successful advanced load when PatchAttributeScanner found at least one
    // [Harmony*]-attributed method with a resolvable target -- offered as a checklist so the player
    // doesn't have to pick target/patch method/patch type by hand for a project that already
    // carries them.
    const discoveredPatches = ref<DiscoveredPatch[]>([]);
    const showDiscoveredPatches = ref(false);

    async function refreshLoadedAssemblies() {
        try {
            loadedAssemblies.value = await fetchLoadedHotPatchAssemblies();
            loadedAssembliesError.value = null;
        } catch (err) {
            loadedAssembliesError.value = describeError(err);
            return;
        }
        await showNewAutoReloads();
    }

    // Reflects reloads the server ran on its own for watched assemblies: the active-patch list for
    // any of them, and the load status and sync summary for the one currently loaded here.
    async function showNewAutoReloads() {
        const reloads = loadedAssemblies.value.flatMap((entry) =>
            entry.lastAutoReload
                ? [{ entry, reload: entry.lastAutoReload }]
                : [],
        );
        const highestSequence = Math.max(
            0,
            ...reloads.map(({ reload }) => reload.sequence),
        );
        const previousSequence = lastSeenAutoReloadSequence;
        lastSeenAutoReloadSequence = Math.max(
            previousSequence ?? 0,
            highestSequence,
        );
        if (previousSequence === null || highestSequence <= previousSequence) {
            return;
        }

        const current = reloads.find(
            ({ entry, reload }) =>
                entry.path === loadedPath.value &&
                reload.sequence > previousSequence,
        );
        if (current) {
            const { entry, reload } = current;
            removedNotice.value = null;
            if (reload.error !== null) {
                loadError.value = t('HotPatch.AutoReloadFailed', reload.error);
                syncSummary.value = null;
            } else {
                loadError.value = null;
                loadedAssemblyName.value = entry.assemblyName;
                loadedGeneration.value = reload.generation ?? entry.generation;
                onAssemblySwitched();
                syncSummary.value = reload.syncSummary;
                syncSummaryIsAutomatic.value = true;
            }
        }
        await refreshActivePatches();
    }

    async function setWatch(watching: boolean) {
        if (!loadedPath.value) {
            return;
        }
        settingWatch.value = true;
        watchError.value = null;
        try {
            await setHotPatchAssemblyWatch(loadedPath.value, watching);
            await refreshLoadedAssemblies();
        } catch (err) {
            watchError.value = describeError(err);
        } finally {
            settingWatch.value = false;
        }
    }

    void refreshLoadedAssemblies();

    let loadedAssembliesPollHandle: number | undefined;

    onMounted(() => {
        loadedAssembliesPollHandle = window.setInterval(
            () => void refreshLoadedAssemblies(),
            LOADED_ASSEMBLIES_POLL_INTERVAL_MS,
        );
    });

    onUnmounted(() => {
        if (loadedAssembliesPollHandle !== undefined) {
            window.clearInterval(loadedAssembliesPollHandle);
        }
    });

    // A sync load (advanced false) replaces whatever an earlier build of the same path applied with
    // what this build declares, and reports what it did; an advanced load lets the player choose
    // through ReloadPatchesDialog and DiscoveredPatchesDialog instead.
    async function loadAssembly(advanced: boolean, removePatchIds?: string[]) {
        const path = assemblyPath.value.trim();
        if (!path) {
            return;
        }
        loading.value = true;
        loadError.value = null;
        removedNotice.value = null;
        syncSummary.value = null;
        syncSummaryIsAutomatic.value = false;
        watchError.value = null;
        try {
            const result = await loadHotPatchAssembly(
                path,
                advanced,
                removePatchIds,
            );
            if (result.needsConfirmation) {
                pendingReload.value = {
                    path,
                    patches: result.patchesFromPreviousLoad ?? [],
                };
                return;
            }
            loadedPath.value = path;
            loadedAssemblyName.value = result.assemblyName ?? null;
            loadedGeneration.value = result.generation ?? null;
            onAssemblySwitched();
            await refreshLoadedAssemblies();
            if (result.syncSummary) {
                syncSummary.value = result.syncSummary;
                await refreshActivePatches();
            }
            if (
                result.removedPatchDescriptions &&
                result.removedPatchDescriptions.length > 0
            ) {
                removedNotice.value = result.removedPatchDescriptions;
                await refreshActivePatches();
            }
            // Cleared here rather than as soon as the result comes back, so that if
            // ReloadPatchesDialog was open, it stays open (unchanged) through the awaits above
            // instead of closing early and leaving a gap before DiscoveredPatchesDialog can open --
            // setting both refs in the same synchronous step lets Vue batch the transition into one
            // render.
            pendingReload.value = null;
            if (
                result.discoveredPatches &&
                result.discoveredPatches.length > 0
            ) {
                discoveredPatches.value = result.discoveredPatches;
                showDiscoveredPatches.value = true;
            }
        } catch (err) {
            loadError.value = describeError(err);
        } finally {
            loading.value = false;
        }
    }

    function cancelReload() {
        pendingReload.value = null;
    }

    // Switches straight into a patch assembly already loaded this session.
    function selectLoadedAssembly(entry: LoadedAssemblyEntry) {
        assemblyPath.value = entry.path;
        loadedPath.value = entry.path;
        loadedAssemblyName.value = entry.assemblyName;
        loadedGeneration.value = entry.generation;
        onAssemblySwitched();
        loadError.value = null;
        removedNotice.value = null;
        syncSummary.value = null;
        watchError.value = null;
    }

    return {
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
    };
}
