import { useEffect, useState } from 'react';
import { getProject, type SavedProject } from '../api/projects';
import type { ApiError } from '../api/request';
import { readDraft } from '../lib/builderModel';

export function useProject(id: string, attempt: number) {
    const [loaded, setLoaded] = useState<{ id: string; attempt: number; project?: SavedProject; error?: string }>();

    useEffect(() => {
        if (!id) return;

        const controller = new AbortController();
        void getProject(id, controller.signal).then(project => {
            if (controller.signal.aborted) return;

            const builderDocument = readDraft(JSON.stringify(project.builderDocument));
            setLoaded(builderDocument
                ? { id, attempt, project: { ...project, builderDocument } }
                : { id, attempt, error: 'Версия документа проекта не поддерживается редактором.' });
        }).catch((error: ApiError) => {
            if (!controller.signal.aborted) {
                setLoaded({ id, attempt, error: error.status === 404 ? 'Проект не найден.' : error.message });
            }
        });
        return () => controller.abort();
    }, [id, attempt]);

    return loaded?.id === id && loaded.attempt === attempt ? loaded : undefined;
}
