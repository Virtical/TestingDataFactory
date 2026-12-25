import { useEffect, useRef, useState, type ChangeEvent, type SubmitEvent } from 'react';
import { useNavigate, useSearchParams } from 'react-router-dom';
import { Table, FileEarmarkCode, Server } from 'react-bootstrap-icons';
import { useAuth } from '../context/AuthContext';
import { createChat } from '../api/projects';
import type { ApiError } from '../api/request';
import { emptyDocument } from '../lib/builderModel';
import { readSpecification, specificationTitle, type SpecificationFile } from '../lib/specificationDocument';
import { ProjectChatPage } from './ProjectChatPage';
import './HomePage.css';

export function HomePage() {
    const { user } = useAuth();
    const navigate = useNavigate();
    const [params] = useSearchParams();
    const jobId = params.get('job');
    const [description, setDescription] = useState('');
    const [pending, setPending] = useState<'prompt' | 'upload' | null>(null);
    const isBusy = pending !== null;
    const uploading = pending === 'upload';
    const [error, setError] = useState<string | null>(null);
    const [uploadError, setUploadError] = useState<string | null>(null);
    const fileInputRef = useRef<HTMLInputElement>(null);
    const submitRequest = useRef<AbortController | null>(null);

    useEffect(() => () => submitRequest.current?.abort(), []);

    if (jobId) return <ProjectChatPage key={jobId} legacyJobId={jobId} />;
    if (pending === 'prompt') return <ProjectChatPage startingPrompt={description.trim()} />;

    const startChat = async (upload?: File) => {
        if (isBusy || submitRequest.current) return;
        const controller = new AbortController();
        submitRequest.current = controller;
        setPending(upload ? 'upload' : 'prompt');
        setError(null);
        setUploadError(null);
        try {
            let file: SpecificationFile | undefined;
            if (upload) {
                const content = (await upload.text()).replace(/^\uFEFF/, '');
                if (controller.signal.aborted) return;
                if (!content.trim()) {
                    setUploadError('Файл пуст. Выберите файл с содержимым спецификации.');
                    return;
                }
                file = { fileName: upload.name, content };
            }
            const prompt = description.trim();
            const title = file ? specificationTitle(file, readSpecification(file).data) : prompt.split('\n')[0];
            const name = title.trim().slice(0, file ? 200 : 60) || 'Новая спецификация';
            const created = await createChat({
                name,
                builderDocument: { ...emptyDocument(), name },
                yamlSource: file?.content ?? null,
                editorView: file ? 'yaml' : 'builder',
            }, file ? { fileName: file.fileName } : { prompt }, controller.signal);
            if (!controller.signal.aborted) navigate(`/project/${created.id}/chat`);
        } catch (err) {
            if (controller.signal.aborted) return;
            const apiError = err as ApiError;
            const message = Object.values(apiError.fields ?? {})[0] ?? apiError.message;
            if (upload) setUploadError(message || 'Не удалось открыть файл.');
            else setError(message);
        } finally {
            submitRequest.current = null;
            if (!controller.signal.aborted) setPending(null);
        }
    };

    const handleCreateDraft = (event: SubmitEvent) => {
        event.preventDefault();
        if (description.trim()) void startChat();
    };

    const handleFileChange = (event: ChangeEvent<HTMLInputElement>) => {
        const file = event.target.files?.[0];
        event.target.value = '';
        if (!file || isBusy) return;

        setUploadError(null);
        if (!/\.(ya?ml|json)$/i.test(file.name)) {
            setUploadError('Выберите файл спецификации в формате .yaml, .yml или .json.');
            return;
        }
        if (file.size > 5 * 1024 * 1024) {
            setUploadError('Файл слишком большой. Максимальный размер — 5 МБ.');
            return;
        }

        void startChat(file);
    };

    return (
        <div className="layout__main">
            <header className="topbar">
                <span className="topbar__title">Новый проект</span>
                <div className="topbar__right">
                    <div className="topbar__avatar">{user?.firstName[0]}</div>
                </div>
            </header>

            <main className="layout__content layout__content--center">
                <div className="create-spec">
                    <h1 className="create-spec__title">Какие данные нужны?</h1>
                    <p className="create-spec__subtitle">
                        Начните со спецификации — по ней генерируются данные и SQL-скрипты и проверяются готовые данные
                    </p>

                    <form onSubmit={handleCreateDraft} className="create-spec__input-block">
                        <label htmlFor="specification-prompt">Опишите данные словами</label>
                        <textarea
                            id="specification-prompt"
                            placeholder="Например: интернет-магазин — клиенты, товары и заказы; у каждого клиента от 0 до 5 заказов, в заказе 1–4 позиции"
                            value={description}
                            onChange={(e) => setDescription(e.target.value)}
                            rows={4}
                            disabled={isBusy}
                        />

                        {error && (
                            <p className="create-spec__error" role="alert">
                                {error}
                            </p>
                        )}

                        <div className="create-spec__input-actions">
                            <button type="submit" className="btn btn--primary" disabled={isBusy || !description.trim()}>
                                Создать черновик
                            </button>
                        </div>
                    </form>

                    <div className="create-spec__divider">
                        <span>или</span>
                    </div>

                    <input
                        ref={fileInputRef}
                        type="file"
                        accept=".yaml,.yml,.json"
                        aria-label="Файл спецификации"
                        hidden
                        onChange={handleFileChange}
                    />
                    {uploadError && <p className="create-spec__error" role="alert">{uploadError}</p>}

                    <div className="create-spec__cards" inert={isBusy}>
                        <button
                            type="button"
                            className="spec-card spec-card--action"
                            onClick={() => navigate('/builder', { state: { newProject: true } })}
                            aria-label="Собрать в конструкторе"
                        >
                            <span className="spec-card__icon">
                                <Table size={24} />
                            </span>
                            <span className="spec-card__title">Собрать в конструкторе</span>
                            <span className="spec-card__desc">
                                Добавьте таблицы и поля, задайте типы, связи и ограничения.
                            </span>
                            <span className="spec-card__btn">Начать с пустой схемы</span>
                        </button>

                        <button
                            type="button"
                            className="spec-card spec-card--action"
                            onClick={() => fileInputRef.current?.click()}
                            disabled={uploading}
                            aria-label="Загрузить спецификацию"
                            aria-busy={uploading}
                        >
                            <span className="spec-card__icon">
                                <FileEarmarkCode size={24} />
                            </span>
                            <span className="spec-card__title">{uploading ? 'Открываем файл…' : 'Загрузить спецификацию'}</span>
                            <span className="spec-card__desc">Откройте файл в чате, чтобы уточнить схему или отредактировать её в конструкторе.</span>
                            <span className="spec-card__formats">.yaml, .json</span>
                        </button>

                        <div className="spec-card">
                            <div className="spec-card__icon">
                                <Server size={24} />
                            </div>
                            <h3 className="spec-card__title">Загрузить пример данных</h3>
                            <p className="spec-card__desc">Определим таблицы, типы и связи по данным. Подойдет и для валидации.</p>
                            <div className="spec-card__formats">.csv, .json, .db, .sql</div>
                        </div>
                    </div>
                </div>
            </main>
        </div>
    );
}
