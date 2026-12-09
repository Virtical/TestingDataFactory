import type { BuilderDocument } from '../lib/builderModel';
import { request } from './request';

export type ProjectSnapshot = {
    name: string;
    builderDocument: BuilderDocument;
    yamlSource: string | null;
    editorView: 'builder' | 'yaml';
};

export type SavedProject = ProjectSnapshot & {
    id: string;
    revision: number;
};

export function getProject(id: string, signal: AbortSignal): Promise<SavedProject> {
    return request(`/api/projects/${encodeURIComponent(id)}`, { signal });
}

export function createProject(snapshot: ProjectSnapshot, signal: AbortSignal): Promise<SavedProject> {
    return request('/api/projects', { method: 'POST', body: snapshot, signal });
}

export function updateProject(project: SavedProject, snapshot: ProjectSnapshot, signal: AbortSignal): Promise<SavedProject> {
    return request(`/api/projects/${encodeURIComponent(project.id)}`, {
        method: 'PUT',
        body: { ...snapshot, expectedRevision: project.revision },
        signal,
    });
}
