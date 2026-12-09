import { useEffect, useId, useRef, useState, type ReactNode } from 'react';
import { ChevronDown, CodeSlash, DatabaseFill, ShieldCheck } from 'react-bootstrap-icons';
import {
    downloadDataset, generateDataset, listProjectDatasets, type DatasetArtifact, type DatasetFormat,
} from '../api/datasets';
import type { ApiError } from '../api/request';
import { downloadFile } from '../lib/downloadFile';

const dateFormat = new Intl.DateTimeFormat('ru-RU', {
    day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit',
});
const timeFormat = new Intl.DateTimeFormat('ru-RU', { hour: '2-digit', minute: '2-digit' });

function formatRunDate(value: string) {
    const date = new Date(value);
    const today = new Date();
    today.setHours(0, 0, 0, 0);
    if (date >= today) return 'Сегодня, ' + timeFormat.format(date);
    const yesterday = new Date(today);
    yesterday.setDate(yesterday.getDate() - 1);
    return date >= yesterday ? 'Вчера, ' + timeFormat.format(date) : dateFormat.format(date);
}

export function DatasetGenerator({
    projectId, specification, initialFormat, sourceError,
}: {
    projectId: string;
    specification: string;
    initialFormat: DatasetFormat | null;
    sourceError?: string | null;
}) {
    const actionsId = useId();
    const runsId = useId();
    const [format, setFormat] = useState(initialFormat);
    const [isGenerating, setIsGenerating] = useState(false);
    const [generationError, setGenerationError] = useState<ApiError | null>(null);
    const [artifacts, setArtifacts] = useState<DatasetArtifact[]>([]);
    const [loadingArtifacts, setLoadingArtifacts] = useState(true);
    const [artifactsError, setArtifactsError] = useState('');
    const [listAttempt, setListAttempt] = useState(0);
    const [downloading, setDownloading] = useState<string | null>(null);
    const [downloadError, setDownloadError] = useState('');
    const request = useRef<AbortController | null>(null);
    const downloadRequest = useRef<AbortController | null>(null);

    const refreshArtifacts = () => {
        setArtifactsError('');
        setLoadingArtifacts(true);
        setListAttempt(value => value + 1);
    };
    useEffect(() => () => {
        request.current?.abort();
        downloadRequest.current?.abort();
    }, []);

    useEffect(() => {
        const controller = new AbortController();
        void listProjectDatasets(projectId, controller.signal).then(items => {
            if (!controller.signal.aborted) setArtifacts(items);
        }).catch(() => {
            if (!controller.signal.aborted) setArtifactsError('Не удалось загрузить датасеты проекта.');
        }).finally(() => {
            if (!controller.signal.aborted) setLoadingArtifacts(false);
        });
        return () => controller.abort();
    }, [projectId, listAttempt]);

    const generate = async () => {
        if (request.current || sourceError) return;
        const controller = new AbortController();
        request.current = controller;
        setIsGenerating(true);
        setGenerationError(null);
        try {
            const result = await generateDataset(projectId, specification, format, controller.signal);
            if (controller.signal.aborted) return;

            if (result.id) refreshArtifacts();
            else downloadFile(result.blob, result.fileName);
        } catch (error) {
            if (!controller.signal.aborted) setGenerationError(error as ApiError);
        } finally {
            request.current = null;
            if (!controller.signal.aborted) setIsGenerating(false);
        }
    };

    const download = async (artifact: DatasetArtifact) => {
        if (downloadRequest.current) return;
        const controller = new AbortController();
        downloadRequest.current = controller;
        setDownloading(artifact.id);
        setDownloadError('');
        try {
            const result = await downloadDataset(artifact, controller.signal);
            if (!controller.signal.aborted) downloadFile(result.blob, result.fileName);
        } catch (error) {
            if (!controller.signal.aborted) {
                setDownloadError((error as ApiError).message || 'Не удалось скачать датасет.');
            }
        } finally {
            downloadRequest.current = null;
            if (!controller.signal.aborted) setDownloading(null);
        }
    };

    return (
        <>
            <section className="specification-actions" aria-labelledby={actionsId}>
                <h2 className="section-title" id={actionsId}>Что сделать по спецификации</h2>
                <div className="specification-actions__grid">
                    <div className="action-card action-card--generate">
                        <button
                            type="button"
                            className="action-card__trigger"
                            disabled={isGenerating || Boolean(sourceError)}
                            onClick={() => void generate()}
                        >
                            <ActionCardHeading
                                icon={<DatabaseFill size={27} aria-hidden="true" />}
                                title={isGenerating ? 'Генерируем данные…' : 'Сгенерировать данные'}
                                description="Датасет по всем таблицам спецификации"
                            />
                        </button>
                        <span className="action-card__format-picker">
                            <select
                                className="action-card__format form-select"
                                aria-label="Формат датасета"
                                disabled={isGenerating || Boolean(sourceError)}
                                value={format ?? ''}
                                onChange={event => {
                                    const value = event.target.value;
                                    setFormat(value === 'csv' || value === 'json' ? value : null);
                                }}
                            >
                                {initialFormat === null && <option value="">Из спецификации</option>}
                                <option value="json">JSON</option>
                                <option value="csv">CSV</option>
                            </select>
                            <ChevronDown size={12} aria-hidden="true" />
                        </span>
                    </div>
                    <div className="action-card">
                        <ActionCardHeading
                            icon={<CodeSlash size={27} aria-hidden="true" />}
                            title="Сгенерировать SQL-скрипт"
                            description="Скрипт для заполнения базы данных"
                        />
                        <span className="action-card__formats">PostgreSQL · MySQL · SQLite</span>
                    </div>
                    <div className="action-card">
                        <ActionCardHeading
                            icon={<ShieldCheck size={26} aria-hidden="true" />}
                            title="Проверить данные"
                            description="Сверим готовые данные со спецификацией"
                        />
                        <span className="action-card__formats">.csv · .json · .db</span>
                    </div>
                </div>
            </section>
            {(sourceError || generationError) && (
                <div className="dataset-error" role="alert">
                    <p>{sourceError || (generationError?.status === 413 ? 'Размер спецификации превышает 5 МБ.'
                        : generationError?.message || 'Не удалось сгенерировать данные.')}</p>
                    {generationError?.fields && (
                        <ul>{Object.entries(generationError.fields).map(([field, message]) => (
                            <li key={field}><code>{field}</code> — {message}</li>
                        ))}</ul>
                    )}
                </div>
            )}
            <section className="runs-card" aria-labelledby={runsId}>
                <h2 id={runsId} className="runs-card__title">Запуски</h2>
                {artifactsError && (
                    <p className="spec-info-card__details" role="status">
                        {artifactsError}{' '}
                        <button type="button" className="link" onClick={refreshArtifacts}>
                            Повторить
                        </button>
                    </p>
                )}
                {downloadError && <p className="spec-info-card__details" role="alert">{downloadError}</p>}
                <div className="runs-table-scroll" tabIndex={0} aria-label="Таблица запусков">
                    <table className="runs-table generation-runs">
                        <thead>
                            <tr>
                                <th scope="col">Когда</th>
                                <th scope="col">Действие</th>
                                <th scope="col">Параметры</th>
                                <th scope="col">Статус</th>
                                <th scope="col" aria-label="Файл результата" />
                            </tr>
                        </thead>
                        <tbody>
                            {artifacts.length === 0 && (
                                <tr>
                                    <td colSpan={5} className="runs-table__empty-cell">
                                        {loadingArtifacts ? 'Загружаем запуски…'
                                            : artifactsError ? 'История запусков недоступна' : 'Запусков пока не было'}
                                    </td>
                                </tr>
                            )}
                            {artifacts.map(artifact => (
                                <RunRow key={artifact.id} artifact={artifact} downloading={downloading} onDownload={download} />
                            ))}
                        </tbody>
                    </table>
                </div>
            </section>
        </>
    );
}

function ActionCardHeading({ icon, title, description }: {
    icon: ReactNode;
    title: string;
    description: string;
}) {
    return (
        <span className="action-card__top">
            <span className="action-card__icon">{icon}</span>
            <span className="action-card__text">
                <span className="action-card__title">{title}</span>
                <span className="action-card__desc">{description}</span>
            </span>
        </span>
    );
}

function RunRow({ artifact, downloading, onDownload }: {
    artifact: DatasetArtifact;
    downloading: string | null;
    onDownload: (artifact: DatasetArtifact) => Promise<void>;
}) {
    return (
        <tr>
            <td><time dateTime={artifact.createdAt}>{formatRunDate(artifact.createdAt)}</time></td>
            <td>Данные</td>
            <td>{artifact.format.toUpperCase()} · seed {artifact.seed}</td>
            <td><span className="badge badge--success">Готово</span></td>
            <td><div className="dataset-file-actions">
                <button
                    type="button"
                    className="link"
                    title={artifact.fileName}
                    aria-label={'Скачать ' + artifact.fileName}
                    disabled={downloading !== null}
                    onClick={() => void onDownload(artifact)}
                >
                    {downloading === artifact.id ? 'Скачиваем…' : 'Скачать'}
                </button>
            </div></td>
        </tr>
    );
}
