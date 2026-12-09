import type { DatasetDownload, DatasetFormat } from '../api/datasets';
import type { ApiError } from '../api/request';

type RunDetails = {
    id: string;
    date: string;
    format: DatasetFormat | null;
    version: string;
};

type RunOutcome =
    | { status: 'ready'; result: DatasetDownload }
    | { status: 'failed'; error: ApiError };

export type DatasetRun = RunDetails & (RunOutcome | { status: 'pending' });
type FinishedDatasetRun = RunDetails & RunOutcome;

const STORE = 'runs';
const SCOPE_INDEX = 'scope';

function openHistory(): Promise<IDBDatabase> {
    return new Promise((resolve, reject) => {
        const request = indexedDB.open('dataforge-dataset-history', 1);
        request.onupgradeneeded = () => {
            const store = request.result.createObjectStore(STORE, { keyPath: 'id' });
            store.createIndex(SCOPE_INDEX, 'scope');
        };
        request.onsuccess = () => resolve(request.result);
        request.onerror = () => reject(request.error);
    });
}

export async function listDatasetRuns(scope: string): Promise<FinishedDatasetRun[]> {
    const database = await openHistory();
    try {
        const transaction = database.transaction(STORE, 'readonly');
        const request = transaction.objectStore(STORE).index(SCOPE_INDEX).getAll(scope);
        return await new Promise((resolve, reject) => {
            request.onsuccess = () => resolve(request.result);
            request.onerror = () => reject(request.error);
            transaction.onabort = () => reject(transaction.error);
        });
    } finally {
        database.close();
    }
}

export async function saveDatasetRun(scope: string, run: FinishedDatasetRun): Promise<void> {
    const database = await openHistory();
    try {
        const transaction = database.transaction(STORE, 'readwrite');
        await new Promise<void>((resolve, reject) => {
            transaction.oncomplete = () => resolve();
            transaction.onabort = () => reject(transaction.error);
            transaction.objectStore(STORE).put({ ...run, scope });
        });
    } finally {
        database.close();
    }
}
