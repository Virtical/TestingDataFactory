import { Fragment, useEffect, useMemo, useRef, useState, type SubmitEvent } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import { ArrowUpCircleFill, Clipboard, ClipboardCheck, Database, Download, Pencil } from 'react-bootstrap-icons';
import { getChat, sendPrompt, type ChatEntry, type ProjectChat } from '../api/projects';
import { getSpecificationJob } from '../api/specifications';
import type { ApiError } from '../api/request';
import { useAuth } from '../context/AuthContext';
import { downloadFile } from '../lib/downloadFile';
import {
    createSpecificationFile, readSpecification, specificationMetrics, specificationTables,
} from '../lib/specificationDocument';
import './ProjectChatPage.css';

function pending(entry?: ChatEntry) {
    return entry?.status === 'Queued' || entry?.status === 'Running';
}

type ChatProps = { legacyJobId?: string; startingPrompt?: string };

export function ProjectChatPage(props: ChatProps) {
    const { id = '' } = useParams();
    return <Chat key={id} id={id} {...props} />;
}

function Chat({ id, legacyJobId, startingPrompt }: ChatProps & { id: string }) {
    const { user } = useAuth();
    const [chat, setChat] = useState<ProjectChat>();
    const [attempt, setAttempt] = useState(0);
    const [error, setError] = useState('');
    const [text, setText] = useState('');
    const [sending, setSending] = useState(startingPrompt ?? '');
    const request = useRef<AbortController | null>(null);
    const log = useRef<HTMLDivElement>(null);
    const last = chat?.entries.at(-1);
    const busy = !!sending || pending(last);
    const versions = useMemo(() => {
        const numbers = new Map<number, number>();
        for (const entry of chat?.entries ?? []) {
            if (entry.specification !== null) numbers.set(entry.revision, numbers.size + 1);
        }
        return numbers;
    }, [chat]);

    useEffect(() => () => request.current?.abort(), []);

    useEffect(() => {
        if (!id && !legacyJobId) return;
        const controller = new AbortController();
        const { signal } = controller;
        let timer: number | undefined;
        const refresh = async (jobId?: string) => {
            try {
                // При опросе статуса не загружаем заново все версии проекта.
                if (jobId) {
                    const job = await getSpecificationJob(jobId, signal);
                    if (signal.aborted) return;
                    if (legacyJobId || job.status === 'Queued' || job.status === 'Running') {
                        const entry: ChatEntry = {
                            revision: 1, prompt: null, jobId, status: job.status, errorMessage: job.errorMessage,
                            fileName: null, specification: job.specificationYaml, builderDocument: null,
                        };
                        setChat(previous => !legacyJobId && previous ? {
                            ...previous,
                            entries: previous.entries.map(item => item.jobId === jobId ? { ...item, status: job.status } : item),
                        } : { name: 'Черновик спецификации', revision: 1, entries: [entry] });
                        setError('');
                        if (pending(entry)) timer = window.setTimeout(() => void refresh(jobId), 2000);
                        return;
                    }
                }
                const result = await getChat(id, signal);
                if (signal.aborted) return;
                setChat(result);
                setSending('');
                setError('');
                const entry = result.entries.at(-1);
                if (entry?.jobId && pending(entry)) timer = window.setTimeout(() => void refresh(entry.jobId!), 2000);
            } catch (err) {
                if (signal.aborted) return;
                const apiError = err as ApiError;
                if (jobId && (!apiError.status || apiError.status >= 500)) {
                    setError('Не удалось обновить статус. Повторяем запрос…');
                    timer = window.setTimeout(() => void refresh(jobId), 2000);
                } else {
                    setError(apiError.message);
                    setSending('');
                }
            }
        };
        void refresh(legacyJobId);
        return () => {
            controller.abort();
            window.clearTimeout(timer);
        };
    }, [id, attempt, legacyJobId]);

    useEffect(() => {
        if (log.current) log.current.scrollTop = log.current.scrollHeight;
    }, [last?.revision, last?.status, sending, error]);

    const submit = async (event: SubmitEvent) => {
        event.preventDefault();
        const prompt = text.trim();
        if (!chat || !prompt || busy || request.current) return;
        const controller = new AbortController();
        request.current = controller;
        setSending(prompt);
        setText('');
        setError('');
        try {
            await sendPrompt(id, prompt, chat.revision, controller.signal);
            if (!controller.signal.aborted) setAttempt(value => value + 1);
        } catch (err) {
            if (controller.signal.aborted) return;
            const apiError = err as ApiError;
            setError(apiError.fields?.prompt ?? apiError.message);
            setSending('');
            setText(prompt);
        } finally {
            request.current = null;
        }
    };

    return (
        <div className="layout__main project-chat">
            <header className="topbar">
                <h1 className="topbar__title">{chat?.name ?? 'Чат проекта'}</h1>
                <div className="topbar__avatar">{user?.firstName[0]}</div>
            </header>
            <main className="project-chat__body">
                <div className="project-chat__log" ref={log} role="log" aria-label="История чата">
                    {chat?.entries.map(entry => (
                        <Fragment key={entry.revision}>
                            {entry.prompt && <p className="project-chat__prompt">{entry.prompt}</p>}
                            {entry.specification !== null && (
                                <VersionCard entry={entry} id={id} chat={chat} busy={busy}
                                    version={versions.size > 1 ? versions.get(entry.revision) : undefined} />
                            )}
                            {entry.status === 'Failed' && (
                                <p role="alert">{entry.errorMessage || 'Не удалось сгенерировать спецификацию.'}</p>
                            )}
                        </Fragment>
                    ))}
                    {sending && <p className="project-chat__prompt">{sending}</p>}
                    {(busy || (!chat && !error)) && (
                        <p className="project-chat__status" role="status">
                            <span className="project-chat__spinner" aria-hidden="true" />
                            {!chat && !sending ? 'Открываем чат…' : !sending && last?.status === 'Queued'
                                ? 'Задача в очереди…' : 'Генерация спецификации…'}
                        </p>
                    )}
                    {error && (
                        <div role="alert">
                            {error}{' '}
                            <button className="btn btn--outline" onClick={() => setAttempt(value => value + 1)}>
                                Обновить чат
                            </button>
                        </div>
                    )}
                </div>
                {!legacyJobId && (
                    <form className="project-chat__composer" onSubmit={submit}>
                        <textarea
                            aria-label="Уточните описание данных"
                            placeholder="Уточните описание данных…"
                            rows={1}
                            disabled={!chat}
                            value={text}
                            onChange={event => setText(event.target.value)}
                            onKeyDown={event => {
                                if (event.key === 'Enter' && !event.shiftKey && !event.nativeEvent.isComposing) {
                                    event.preventDefault();
                                    event.currentTarget.form?.requestSubmit();
                                }
                            }}
                        />
                        <button type="submit" aria-label="Отправить уточнение" disabled={!chat || busy || !text.trim()}>
                            <ArrowUpCircleFill size={24} />
                        </button>
                    </form>
                )}
            </main>
        </div>
    );
}

function VersionCard({ entry, chat, id, busy, version }: {
    entry: ChatEntry; chat: ProjectChat; id: string; busy: boolean; version?: number;
}) {
    const navigate = useNavigate();
    const [copyStatus, setCopyStatus] = useState<'copied' | 'failed'>();
    useEffect(() => {
        if (!copyStatus) return;
        const timer = window.setTimeout(() => setCopyStatus(undefined), 2500);
        return () => window.clearTimeout(timer);
    }, [copyStatus]);
    const file = useMemo(() => entry.fileName
        ? { fileName: entry.fileName, content: entry.specification! }
        : createSpecificationFile(entry.builderDocument?.name ?? chat.name, entry.specification!),
    [entry, chat.name]);
    const { format, details } = useMemo(() => {
        const { format, data, error } = readSpecification(file);
        return { format, details: error ? 'Проверьте синтаксис в редакторе' :
            specificationMetrics(specificationTables(data)).join(' · ') };
    }, [file]);
    const download = () => downloadFile(new Blob([file.content], {
        type: format === 'JSON' ? 'application/json' : 'application/yaml',
    }), file.fileName);
    const copy = async () => {
        try {
            await navigator.clipboard.writeText(file.content);
            setCopyStatus('copied');
        } catch {
            setCopyStatus('failed');
        }
    };
    const openVersion = (page: 'edit' | 'generate') => {
        if (!id) {
            navigate(`/builder?job=${encodeURIComponent(entry.jobId!)}`, { state: file });
            return;
        }
        navigate(`/project/${id}${page === 'edit' ? '/edit' : ''}?chat`, {
            state: { ...file, builderDocument: entry.builderDocument, revision: chat.revision },
        });
    };

    return (
        <article className={`project-chat__version${entry.jobId ? '' : ' project-chat__version--mine'}`}>
            <button type="button" className="project-chat__copy" onClick={copy} title={`Скопировать ${format}`}
                aria-label={copyStatus === 'copied' ? 'Скопировано' : `Скопировать ${format}`}>
                {copyStatus === 'copied' ? <ClipboardCheck /> : <Clipboard />}
            </button>
            <h2>{entry.jobId ? 'Черновик спецификации' : entry.fileName ?? 'Моя спецификация'}</h2>
            <p>{version && `Версия ${version} · `}{details}</p>
            {copyStatus === 'failed' && <p role="alert">Не удалось скопировать спецификацию.</p>}
            <pre tabIndex={0} aria-label={`Спецификация ${format}`}><code>{file.content.trimEnd()}</code></pre>
            <div className="project-chat__actions">
                <button className="btn btn--outline" onClick={download}>
                    <Download aria-hidden="true" /> Скачать {format}
                </button>
                <button className="btn btn--outline" disabled={busy} onClick={() => openVersion('edit')}>
                    <Pencil aria-hidden="true" /> Редактировать
                </button>
                {id && (
                    <button className="btn btn--primary" onClick={() => openVersion('generate')}>
                        <Database aria-hidden="true" /> Генерировать
                    </button>
                )}
            </div>
        </article>
    );
}
