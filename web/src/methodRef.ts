import type { BrowsedMethod, MethodRef } from './types';

export function toMethodRef(method: BrowsedMethod): MethodRef {
    return {
        assemblyFullName: method.assemblyFullName,
        metadataToken: method.metadataToken,
    };
}
