import { request, requestResponse } from './request';

export type DatasetFormat = 'csv' | 'json';

export type DatasetDownload = {
    id: string | null;
    blob: Blob;
    fileName: string;
    seed: string | null;
    format: DatasetFormat;
};

export type DatasetArtifact = {
    id: string;
    projectId: string;
    createdAt: string;
    format: DatasetFormat;
    fileName: string;
    contentType: string;
    sizeBytes: number;
    seed: number;
};

export function listProjectDatasets(projectId: string, signal: AbortSignal): Promise<DatasetArtifact[]> {
    const query = new URLSearchParams({ projectId });
    return request(`/api/datasets?${query}`, { signal });
}

export async function generateDataset(
    projectId: string, specification: string, format: DatasetFormat | null, signal: AbortSignal,
): Promise<DatasetDownload> {
    const response = await requestResponse('/api/datasets/generate', {
        method: 'POST',
        body: { projectId, specification, format },
        signal,
    });
    const contentType = response.headers.get('Content-Type');
    const resultFormat = contentType?.includes('application/json') ? 'json' : 'csv';
    const extension = contentType?.includes('application/zip') ? 'zip' : resultFormat;
    return readDatasetDownload(response, `dataset.${extension}`, resultFormat);
}

export async function downloadDataset(artifact: DatasetArtifact, signal: AbortSignal): Promise<DatasetDownload> {
    const response = await requestResponse(`/api/datasets/${encodeURIComponent(artifact.id)}/download`, { signal });
    return readDatasetDownload(response, artifact.fileName, artifact.format);
}

async function readDatasetDownload(response: Response, fileName: string, format: DatasetFormat): Promise<DatasetDownload> {
    const disposition = response.headers.get('Content-Disposition');
    return {
        id: response.headers.get('X-Dataset-Id'),
        blob: await response.blob(),
        fileName: disposition?.match(/filename="([^"]+)"/i)?.[1] ?? fileName,
        seed: response.headers.get('X-Generation-Seed'),
        format,
    };
}
