export interface ErrorListEntry {
    dedupeKey: string;
    code: string;
    errorTypeName: string;
    message: string;
    occurrenceCount: number;
    firstSeen: string;
    lastSeen: string;
    harmonyRefHash: number | null;
    topFrameModName: string | null;
}

export interface PatchInfo {
    index: number;
    ownerModId: string;
    patchKind: string;
    declaringTypeName: string | null;
    methodName: string | null;
    displayName: string | null;
}

export interface FrameInfo {
    index: number;
    rawText: string;
    declaringTypeName: string | null;
    methodName: string | null;
    displayName: string | null;
    fileName: string | null;
    lineNumber: number | null;
    columnNumber: number | null;
    ilOffset: number | null;
    resolvedModName: string | null;
    resolvedAssemblyShortName: string | null;
    patches: PatchInfo[];
    patchTarget: BrowsedMethod | null;
}

export interface ErrorCause {
    errorTypeName: string;
    message: string;
    rawStackTrace: string;
    frames: FrameInfo[];
}

export interface ErrorDetail {
    dedupeKey: string;
    code: string;
    errorTypeName: string;
    message: string;
    rawStackTrace: string;
    occurrenceCount: number;
    firstSeen: string;
    lastSeen: string;
    harmonyRefHash: number | null;
    frames: FrameInfo[];
    innerCauses: ErrorCause[];
}

export interface DecompileResult {
    code?: string;
    highlightLine?: number | null;
    error?: string;
}

export interface SaveFileEntry {
    fileName: string;
    lastWriteTime: string;
}

export interface FileBrowserEntry {
    name: string;
    path: string;
    isDirectory: boolean;
    size: number | null;
    lastWriteTime: string | null;
}

export interface FileBrowserShortcut {
    kind: string;
    path: string;
}

export interface FileBrowserList {
    currentPath: string | null;
    parentPath: string | null;
    entries: FileBrowserEntry[];
    shortcuts: FileBrowserShortcut[];
}

export interface BrowsedMethod {
    assemblyName: string;
    assemblyFullName: string;
    metadataToken: number;
    declaringTypeName: string;
    namespace: string;
    methodName: string;
    signature: string;
    isStatic: boolean;
}

// totalCount/hasMore describe the full (possibly cached, server-side) search result methods is
// one page of -- fetchHotPatchMethods requests further pages via its offset parameter.
export interface MethodSearchResult {
    methods: BrowsedMethod[];
    totalCount: number;
    hasMore: boolean;
}

export interface AssemblyEntry {
    name: string;
    fullName: string;
    typeCount: number;
}

export interface NamespaceEntry {
    name: string;
    typeCount: number;
}

export interface TypeEntry {
    name: string;
    fullName: string;
    methodCount: number;
}

export interface MethodRef {
    assemblyFullName: string;
    metadataToken: number;
}

export type HarmonyPatchTypeName =
    'Prefix' | 'Postfix' | 'Transpiler' | 'Finalizer' | 'Replace';

// Narrows the patch-method picker to methods PatchCompatibility.IsCompatible accepts for a given
// target method + patch type.
export interface CompatibleWith {
    target: MethodRef;
    patchType: HarmonyPatchTypeName;
}

// Where in the Assembly -> Namespace -> Type tree a method search is being issued from, so
// results declared there rank above equally-matching results elsewhere. assemblyFullName is
// required whenever this is set at all; namespaceName/typeFullName narrow it further.
export interface MethodSearchScope {
    assemblyFullName: string;
    namespaceName?: string;
    typeFullName?: string;
}

// One Prefix/Postfix/Transpiler/Finalizer patch method PatchAttributeScanner found together with
// the target its [HarmonyPatch] attribute(s) or TargetMethod/TargetMethods resolve to -- the same
// target/patchMethod/patchType shape applyHotPatch expects, so applying one is a direct
// pass-through to it. excluded is true when the player left it out earlier, so sync loads of its
// assembly skip it.
export interface DiscoveredPatch {
    target: MethodRef;
    targetDescription: string;
    patchMethod: MethodRef;
    patchMethodDescription: string;
    patchType: HarmonyPatchTypeName;
    excluded: boolean;
}

// One [ConveniencePatch]-attributed method the server currently knows about -- a ready-made
// Harmony patch body offered against whatever target method the player currently has selected,
// unlike DiscoveredPatch, which already carries its own resolved target. Applying one is
// applyHotPatch(target, patchMethod, patchType) with no sourceAssemblyPath, since its patchMethod
// always lives in an assembly already loaded into the process.
export interface ConveniencePatch {
    name: string;
    description: string;
    patchType: HarmonyPatchTypeName;
    patchMethod: MethodRef;
    patchMethodDescription: string;
    sourceAssemblyName: string;
}

// When needsConfirmation is true, the load has not happened yet -- only
// patchesFromPreviousLoad is set, listing the previous generation's active patches so the player
// can pick which ones a removePatchIds follow-up call should remove. Otherwise the load already
// happened and the remaining fields describe its result. syncSummary is set only for a sync load;
// removedPatchDescriptions and discoveredPatches only for an advanced one, with discoveredPatches
// unset/empty unless the freshly loaded assembly had at least one
// [HarmonyPrefix]/[HarmonyPostfix]/[HarmonyTranspiler]/[HarmonyFinalizer]-attributed method with a
// resolvable target.
export interface LoadAssemblyResult {
    needsConfirmation: boolean;
    patchesFromPreviousLoad?: ActivePatch[];
    assemblyName?: string;
    assemblyFullName?: string;
    generation?: number;
    removedPatchDescriptions?: string[];
    discoveredPatches?: DiscoveredPatch[];
    syncSummary?: SyncSummary;
}

// What a sync load did: replaced/added are the newly applied patches, removed the previous ones
// with no counterpart in the new build, skipped the discovered ones the player left out earlier.
export interface SyncSummary {
    replaced: ActivePatch[];
    added: ActivePatch[];
    removed: ActivePatch[];
    failed: SyncFailure[];
    skipped: DiscoveredPatch[];
}

export type SyncFailureReason = 'NotFound' | 'Incompatible' | 'ApplyFailed';

// error is set only when reason is ApplyFailed.
export interface SyncFailure {
    targetDescription: string;
    patchMethodDescription: string;
    patchType: HarmonyPatchTypeName;
    reason: SyncFailureReason;
    error?: string;
}

// One assembly path already loaded this session, at its current generation -- offered by the
// "already loaded" picker so switching patch assemblies never needs a fresh load from disk.
export interface LoadedAssemblyEntry {
    path: string;
    assemblyName: string;
    generation: number;
    watching: boolean;
    // Null until the server has reloaded this path on its own while it was being watched.
    lastAutoReload: AutoReload | null;
}

// One reload the server ran on its own after a watched assembly was rebuilt: generation and
// syncSummary on success, error otherwise. sequence counts up across every path, so a newer
// reload always has a higher one.
export interface AutoReload {
    sequence: number;
    generation: number | null;
    syncSummary: SyncSummary | null;
    error: string | null;
}

export interface SetWatchResult {
    path: string;
    watching: boolean;
}

export interface ActivePatch {
    id: string;
    targetDescription: string;
    patchMethodDescription: string;
    patchType: string;
    sourceAssemblyPath: string;
    sourceAssemblyName: string;
    sourceAssemblyGeneration: number;
}

export interface ApplyPatchResult {
    success: boolean;
    error?: string;
    patch?: ActivePatch;
}

export interface ScaffoldResult {
    success: boolean;
    error?: string;
    projectDirectory?: string;
    expectedAssemblyPath?: string;
    // File names of the AI agent files (CLAUDE.md, DEBUG-TASK.md) written into the project.
    agentFiles: string[];
}

export interface SuggestedProjectName {
    projectName: string;
}

export interface ModSettings {
    aiPromptGeneratorEnabled: boolean;
    errorCaptureEnabled: boolean;
}

export interface ProbeListEntry {
    dedupeKey: string;
    code: string;
    targetDeclaringTypeName: string;
    targetMethodName: string;
    targetDisplayName: string;
    occurrenceCount: number;
    firstSeen: string;
    lastSeen: string;
    topFrameModName: string | null;
}

export interface ProbeDetail {
    dedupeKey: string;
    code: string;
    targetDeclaringTypeName: string;
    targetMethodName: string;
    targetDisplayName: string;
    rawStackTrace: string;
    occurrenceCount: number;
    firstSeen: string;
    lastSeen: string;
    frames: FrameInfo[];
}

export interface AddProbeRequest {
    target: MethodRef;
}

export interface ActiveProbe {
    id: string;
    targetDeclaringTypeName: string;
    targetMethodName: string;
    targetDisplayName: string;
    appliedAt: string;
    totalInvocationCount: number;
    uniqueHitCount: number;
    isActive: boolean;
    capReason: 'None' | 'InvocationCapReached' | 'ManuallyRemoved' | 'Failed';
}

export interface AddProbeResult {
    success: boolean;
    error?: string;
    probe?: ActiveProbe;
}
