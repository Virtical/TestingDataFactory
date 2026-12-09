import { useEffect, useId, useRef, useState, type ReactNode } from 'react';
import { CodeSlash, DatabaseFill, ShieldCheck } from 'react-bootstrap-icons';
import {
    downloadDataset, generateDataset, listProjectDatasets, type DatasetArtifact, type DatasetFormat,
} from '../api/datasets';
import type { ApiError } from '../api/request';
import { listDatasetRuns, saveDatasetRun, type DatasetRun } from '../lib/datasetRunHistory';
import { downloadFile } from '../lib/downloadFile';

type ProjectRun = DatasetRun | {
    id: string;
    date: string;
    format: DatasetFormat;
    version: null;
    status: 'ready';
    result: DatasetArtifact;
};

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
    projectId, specification, initialFormat, version, sourceError, historyScope,
}: {
    projectId: string;
    specification: string;
    initialFormat: DatasetFormat | null;
    version: string;
    sourceError?: string | null;
    historyScope?: string;
}) {
    const actionsId = useId();
    const runsId = useId();
    const [format, setFormat] = useState(initialFormat);
    const [localRuns, setLocalRuns] = useState<DatasetRun[]>([]);
    const [historyError, setHistoryError] = useState('');
    const [artifacts, setArtifacts] = useState<DatasetArtifact[]>([]);
    const [loadingArtifacts, setLoadingArtifacts] = useState(true);
    const [artifactsError, setArtifactsError] = useState('');
    const [listAttempt, setListAttempt] = useState(0);
    const [downloading, setDownloading] = useState<string | null>(null);
    const [downloadError, setDownloadError] = useState('');
    const request = useRef<AbortController | null>(null);
    const downloadRequest = useRef<AbortController | null>(null);
    const isGenerating = localRuns.some(run => run.status === 'pending');
    const localArtifactIds = new Set(localRuns.flatMap(run =>
        run.status === 'ready' && run.result.id ? [run.result.id] : [],
    ));
    const remoteRuns = artifacts.filter(artifact => !localArtifactIds.has(artifact.id)).map((artifact): ProjectRun => ({
        id: artifact.id, date: artifact.createdAt, format: artifact.format, version: null, status: 'ready', result: artifact,
    }));
    const runs = [...localRuns, ...remoteRuns].sort((left, right) => Date.parse(right.date) - Date.parse(left.date));
    const latestRun = runs[0];
    const error = latestRun?.status === 'failed' ? latestRun.error : undefined;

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

    useEffect(() => {
        if (!historyScope) return;
        let cancelled = false;
        void listDatasetRuns(historyScope).then(saved => {
            if (cancelled) return;
            setLocalRuns(current => {
                const currentIds = new Set(current.map(run => run.id));
                return [...current, ...saved.filter(run => !currentIds.has(run.id))]
                    .sort((left, right) => right.date.localeCompare(left.date));
            });
        }).catch(() => {
            if (!cancelled) setHistoryError('Не удалось загрузить историю запусков из браузера.');
        });
        return () => { cancelled = true; };
    }, [historyScope]);

    const generate = async () => {
        if (request.current || sourceError) return;
        const controller = new AbortController();
        request.current = controller;
        const run = { id: crypto.randomUUID(), date: new Date().toISOString(), format, version };
        setLocalRuns(previous => [{ ...run, status: 'pending' }, ...previous]);
        try {
            const completed = await generateDataset(projectId, specification, format, controller.signal).then(
                result => ({ ...run, status: 'ready' as const, result }),
                (error: ApiError) => ({ ...run, status: 'failed' as const, error: {
                    code: error.code ?? 'DATASET_GENERATION_FAILED',
                    message: error.message || 'Не удалось сгенерировать данные.',
                    fields: error.fields,
                    status: error.status,
                } }),
            );
            if (controller.signal.aborted) return;
            if (historyScope) {
                try {
                    await saveDatasetRun(historyScope, completed);
                } catch {
                    if (!controller.signal.aborted) setHistoryError('Не удалось сохранить запуск в браузере.');
                }
            }
            if (!controller.signal.aborted) {
                setLocalRuns(previous => previous.map(item => item.id === run.id ? completed : item));
            }
        } finally {
            request.current = null;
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
                <div className="action-cards">
                    <div className="action-card action-card--data">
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
                        <div className="action-card__format">
                            <select
                                className="form-select"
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
                        </div>
                    </div>
                    <div className="action-card">
                        <ActionCardHeading
                            icon={<CodeSlash size={27} aria-hidden="true" />}
                            title="Сгенерировать SQL-скрипт"
                            description="Скрипт для заполнения базы данных"
                        />
                        <span className="action-card__formats">Пока недоступно</span>
                    </div>
                    <div className="action-card">
                        <ActionCardHeading
                            icon={<ShieldCheck size={26} aria-hidden="true" />}
                            title="Проверить данные"
                            description="Сверим готовые данные со спецификацией"
                        />
                        <span className="action-card__formats">Пока недоступно</span>
                    </div>
                </div>
            </section>
            {(sourceError || error) && (
                <div className="dataset-error" role="alert">
                    <p>{sourceError || (error?.status === 413 ? 'Размер спецификации превышает 5 МБ.'
                        : error?.message || 'Не удалось сгенерировать данные.')}</p>
                    {error?.fields && (
                        <ul>{Object.entries(error.fields).map(([field, message]) => (
                            <li key={field}><code>{field}</code> — {message}</li>
                        ))}</ul>
                    )}
                </div>
            )}
            <section className="runs-card" aria-labelledby={runsId}>
                <h2 id={runsId} className="runs-card__title">Запуски</h2>
                {historyError && <p className="spec-info-card__details" role="status">{historyError}</p>}
                {artifactsError && (
                    <p className="spec-info-card__details" role="status">
                        {artifactsError}{' '}
                        <button type="button" className="link" onClick={() => {
                            setArtifactsError('');
                            setLoadingArtifacts(true);
                            setListAttempt(value => value + 1);
                        }}>
                            Повторить
                        </button>
                    </p>
                )}
                {downloadError && <p className="spec-info-card__details" role="alert">{downloadError}</p>}
                <div className="runs-table-scroll" tabIndex={0} aria-label="Таблица запусков">
                    <table className="runs-table">
                        <thead>
                            <tr>
                                <th scope="col">Когда</th>
                                <th scope="col">Действие</th>
                                <th scope="col">Параметры</th>
                                <th scope="col">Спецификация</th>
                                <th scope="col">Статус</th>
                                <th scope="col" aria-label="Файл результата" />
                            </tr>
                        </thead>
                        <tbody>
                            {runs.length === 0 && (
                                <tr>
                                    <td colSpan={6} className="runs-table__empty-cell">
                                        {loadingArtifacts ? 'Загружаем запуски…'
                                            : artifactsError ? 'История запусков недоступна' : 'Запусков пока не было'}
                                    </td>
                                </tr>
                            )}
                            {runs.map(run => (
                                <RunRow key={run.id} run={run} downloading={downloading} onDownload={download} />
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

function RunRow({ run, downloading, onDownload }: {
    run: ProjectRun;
    downloading: string | null;
    onDownload: (artifact: DatasetArtifact) => Promise<void>;
}) {
    const result = run.status === 'ready' ? run.result : undefined;
    const format = result?.format ?? run.format;
    return (
        <tr>
            <td><time dateTime={run.date}>{formatRunDate(run.date)}</time></td>
            <td>Данные</td>
            <td>{format?.toUpperCase() ?? 'Из спецификации'}{result?.seed != null ? ' · seed ' + result.seed : ''}</td>
            <td>{run.version ? 'v' + run.version : '—'}</td>
            <td aria-live="polite">
                {run.status === 'pending' && <span className="badge badge--warning">В процессе…</span>}
                {run.status === 'ready' && <span className="badge badge--success">Готово</span>}
                {run.status === 'failed' && <span className="badge badge--danger">Ошибка</span>}
            </td>
            <td className="text-right">
                {result && (
                    <button
                        type="button"
                        className="link"
                        title={result.fileName}
                        aria-label={'Скачать ' + result.fileName}
                        disabled={!('blob' in result) && downloading !== null}
                        onClick={() => {
                            if ('blob' in result) downloadFile(result.blob, result.fileName);
                            else void onDownload(result);
                        }}
                    >
                        {downloading !== null && downloading === result.id ? 'Скачиваем…' : 'Скачать'}
                    </button>
                )}
            </td>
        </tr>
    );
}
