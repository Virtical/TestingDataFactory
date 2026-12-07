import type { BuilderDocument } from '../lib/builderModel';
import { request } from './request';

export type ProjectSnapshot = {
    name: string;
    builderDocument: BuilderDocument;
    yamlSource: string | null;
    editorView: 'builder' | 'yaml';
};

export type ProjectSummary = { id: string; name: string; updatedAt: string };
export type SavedProject = ProjectSnapshot & ProjectSummary & { createdAt: string; revision: number };

const projectUrl = (id: string) => `/api/projects/${encodeURIComponent(id)}`;

export function listProjects(signal: AbortSignal): Promise<ProjectSummary[]> {
    return request('/api/projects', { signal });
}

export function getProject(id: string, signal: AbortSignal): Promise<SavedProject> {
    return request(projectUrl(id), { signal });
}

export function createProject(snapshot: ProjectSnapshot, signal: AbortSignal): Promise<SavedProject> {
    return request('/api/projects', { method: 'POST', body: snapshot, signal });
}

export function updateProject(
    id: string,
    snapshot: ProjectSnapshot,
    expectedRevision: number,
    signal: AbortSignal,
): Promise<SavedProject> {
    return request(projectUrl(id), {
        method: 'PUT',
        body: { ...snapshot, expectedRevision },
        signal,
    });
}
