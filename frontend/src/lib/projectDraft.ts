import type { ProjectSnapshot } from '../api/projects';
import { readDraft } from './builderModel';

export type ProjectDraft = {
    snapshot: ProjectSnapshot;
    revision: number | null;
};

export function readProjectDraft(storage: Storage, key: string): ProjectDraft | null {
    try {
        const raw = storage.getItem(key);
        if (!raw) return null;
        const { snapshot, revision } = JSON.parse(raw) as ProjectDraft;
        const doc = readDraft(JSON.stringify(snapshot.builderDocument));
        if (!doc || typeof snapshot.name !== 'string' ||
            (snapshot.yamlSource !== null && typeof snapshot.yamlSource !== 'string') ||
            (snapshot.editorView !== 'builder' && snapshot.editorView !== 'yaml') ||
            (revision !== null && (!Number.isSafeInteger(revision) || revision < 1))) return null;
        return { snapshot: { ...snapshot, builderDocument: doc }, revision };
    } catch {
        return null;
    }
}

export function projectDraftStorageKey(storageKey: string, projectId?: string) {
    return projectId ? `${storageKey}:project:${projectId}` : `${storageKey}:snapshot`;
}

export function projectSnapshotKey(snapshot: ProjectSnapshot) {
    return JSON.stringify([snapshot.name, snapshot.builderDocument, snapshot.yamlSource, snapshot.editorView]);
}
