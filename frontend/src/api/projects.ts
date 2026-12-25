import type { BuilderDocument } from '../lib/builderModel';
import type { SpecificationJob } from './specifications';
import { request } from './request';

export type ProjectSnapshot = {
    name: string;
    builderDocument: BuilderDocument;
    yamlSource: string | null;
    editorView: 'builder' | 'yaml';
};

export type ProjectSummary = { id: string; name: string; updatedAt: string; hasChat: boolean };
export type SavedProject = ProjectSnapshot & Omit<ProjectSummary, 'hasChat'> & { createdAt: string; revision: number };

export type ChatEntry = {
    revision: number;
    prompt: string | null;
    jobId: string | null;
    status: SpecificationJob['status'] | null;
    errorMessage: string | null;
    fileName: string | null;
    specification: string | null;
    builderDocument: BuilderDocument | null;
};

export type ProjectChat = { name: string; revision: number; entries: ChatEntry[] };

const projectUrl = (id: string) => `/api/projects/${encodeURIComponent(id)}`;

export function createChat(
    snapshot: ProjectSnapshot,
    start: { prompt: string } | { fileName: string },
    signal: AbortSignal,
): Promise<ProjectSummary> {
    return request('/api/projects/chat', { method: 'POST', body: { ...snapshot, ...start }, signal });
}

export function getChat(id: string, signal: AbortSignal): Promise<ProjectChat> {
    return request(`${projectUrl(id)}/chat`, { signal });
}

export function sendPrompt(id: string, prompt: string, expectedRevision: number, signal: AbortSignal): Promise<void> {
    return request(`${projectUrl(id)}/chat`, { method: 'POST', body: { prompt, expectedRevision }, signal });
}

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
    chatSpecification?: string,
): Promise<SavedProject> {
    return request(projectUrl(id), {
        method: 'PUT',
        body: { ...snapshot, expectedRevision, chatSpecification },
        signal,
    });
}
