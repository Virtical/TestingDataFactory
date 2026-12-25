import { useCallback, useEffect, useMemo, useReducer, useRef, useState } from 'react';
import { useLocation, useNavigate, useSearchParams } from 'react-router-dom';
import { stringify } from 'yaml';
import { validateSpecification, type SpecificationValidation } from '../api/specifications';
import { type ApiError } from '../api/request';
import { createProject, getProject, updateProject, type ProjectSnapshot, type SavedProject } from '../api/projects';
import {
    ArrowLeft,
    ArrowReturnLeft,
    ArrowReturnRight,
    ArrowRight,
    ChevronDown,
    Download,
} from 'react-bootstrap-icons';
import { useAuth } from '../context/AuthContext';
import { BuilderSidebar } from '../components/builder/BuilderSidebar';
import { BuilderCanvas } from '../components/builder/BuilderCanvas';
import { BuilderInspector } from '../components/builder/BuilderInspector';
import { BuilderBottomPanel, type BuilderBottomTab, type BuilderEvent } from '../components/builder/BuilderBottomPanel';
import { BuilderDialog, CreateItemDialog } from '../components/builder/BuilderDialog';
import { BuilderYamlEditor } from '../components/builder/BuilderYamlEditor';
import { readBuilderYaml } from '../lib/builderYaml';
import { projectDraftStorageKey, projectSnapshotKey, readProjectDraft, type ProjectDraft } from '../lib/projectDraft';
import {
    createSpecificationFile,
    isSpecificationFile,
    readSpecification,
    specificationTitle,
    type SpecificationFile,
} from '../lib/specificationDocument';
import {
    baseType,
    effectiveFieldType,
    emptyDocument,
    newField,
    newId,
    newReference,
    readDraft,
    removeField,
    removeTable,
    serializeSpecification,
    updateField,
    updateTable,
    type BuilderDocument,
    type Diagnostic,
    type Selection,
} from '../lib/builderModel';
import './BuilderPage.css';

type History = { past: BuilderDocument[]; present: BuilderDocument; future: BuilderDocument[] };
type HistoryAction = { type: 'change' | 'reset'; doc: BuilderDocument } | { type: 'undo' | 'redo' };
function historyReducer(state: History, action: HistoryAction): History {
    if (action.type === 'reset') return { past: [], present: action.doc, future: [] };
    if (action.type === 'undo') {
        if (!state.past.length) return state;
        return {
            past: state.past.slice(0, -1),
            present: state.past[state.past.length - 1],
            future: [state.present, ...state.future],
        };
    }
    if (action.type === 'redo') {
        if (!state.future.length) return state;
        return {
            past: [...state.past, state.present],
            present: state.future[0],
            future: state.future.slice(1),
        };
    }
    if ('doc' in action && JSON.stringify(action.doc) !== JSON.stringify(state.present))
        return { past: [...state.past.slice(-59), state.present], present: action.doc, future: [] };
    return state;
}
type Dialog = { kind: 'table' | 'type' } | { kind: 'field'; tableId: string } | { kind: 'delete' };

function hasDuplicateNames(doc: BuilderDocument) {
    const names = [
        doc.tables.map(table => table.name),
        doc.types.map(type => type.name),
        ...doc.tables.map(table => table.fields.map(field => field.name)),
    ];
    return names.some(items => new Set(items).size !== items.length);
}

type ValidationState = {
    source: string;
    result?: SpecificationValidation;
    error?: string;
};

type EditorFile = SpecificationFile & { builderDocument?: BuilderDocument | null; revision?: number };
type SaveAction = 'save' | 'generation' | 'chat';

function initialBuilderState(storageKey: string, file: EditorFile | null, project?: SavedProject, newProject = false) {
    if (project && !file) {
        let draft: ProjectDraft | null = null;
        try {
            draft = readProjectDraft(sessionStorage, projectDraftStorageKey(storageKey, project.id));
            if (!draft) {
                const legacyKey = `${storageKey}:${project.id}:${project.revision}`;
                const legacyDoc = readDraft(localStorage.getItem(legacyKey));
                const legacyYaml = localStorage.getItem(`${legacyKey}:yaml`);
                if (legacyDoc || legacyYaml !== null) {
                    const builderDocument = legacyDoc ?? project.builderDocument;
                    draft = {
                        revision: project.revision,
                        snapshot: {
                            name: builderDocument.name.trim() || 'Без названия',
                            builderDocument,
                            yamlSource: legacyYaml,
                            editorView: legacyYaml === null ? 'builder' : 'yaml',
                        },
                    };
                }
            }
        } catch {
            // The server snapshot is still available if browser storage is blocked.
        }
        const snapshot = draft?.snapshot ?? project;
        return {
            doc: snapshot.builderDocument,
            yamlContent: snapshot.yamlSource,
            view: snapshot.editorView,
            error: null,
            conflict: draft && draft.revision !== project.revision ? project : null,
            revision: draft?.revision ?? project.revision,
        };
    }
    if (file) {
        const conflict = project && file.revision !== project.revision ? project : null;
        const restored = file.builderDocument && readDraft(JSON.stringify(file.builderDocument));
        if (restored) return {
            doc: restored, yamlContent: null, view: 'builder' as const, error: null, conflict, revision: file.revision,
        };
        const parsed = readSpecification(file);
        const base = {
            ...emptyDocument(),
            name: project?.name ?? specificationTitle(file, parsed.data),
        };
        const content =
            parsed.format === 'JSON' && parsed.data ? stringify(parsed.data) : file.content;
        const imported = parsed.error
            ? { document: null, error: parsed.error }
            : readBuilderYaml(content, base);

        return {
            doc: imported.document ?? base,
            yamlContent: imported.error ? content : null,
            view: imported.error ? 'yaml' as const : 'builder' as const,
            error: imported.error,
            conflict,
            revision: file.revision,
        };
    }

    if (newProject) {
        return { doc: emptyDocument(), yamlContent: null, view: 'builder' as const, error: null, conflict: null };
    }

    try {
        const draft = readProjectDraft(localStorage, projectDraftStorageKey(storageKey));
        if (draft) return {
            doc: draft.snapshot.builderDocument,
            yamlContent: draft.snapshot.yamlSource,
            view: draft.snapshot.editorView,
            error: null,
            conflict: null,
        };
        const doc = readDraft(localStorage.getItem(storageKey)) ?? emptyDocument();
        const yamlContent = localStorage.getItem(`${storageKey}:yaml`);
        return { doc, yamlContent, view: yamlContent === null ? 'builder' as const : 'yaml' as const, error: null, conflict: null };
    } catch {
        return { doc: emptyDocument(), yamlContent: null, view: 'builder' as const, error: null, conflict: null };
    }
}

export function BuilderPage({ project }: { project?: SavedProject }) {
    const { user } = useAuth();
    const storageKey = `dataforge:builder:v1:${user?.email ?? 'local'}`;
    return <BuilderEditor key={storageKey} storageKey={storageKey} project={project} />;
}

function BuilderEditor({ storageKey, project }: { storageKey: string; project?: SavedProject }) {
    const location = useLocation();
    const navigate = useNavigate();
    const [searchParams] = useSearchParams();
    const chatJob = searchParams.get('job');
    const fromChat = project && searchParams.has('chat');
    const backLabel = fromChat || chatJob ? 'Вернуться к чату' : 'К проектам';
    const chatSearch = chatJob ? `?${new URLSearchParams({ job: chatJob })}` : '';
    const [importedFile] = useState<EditorFile | null>(() => isSpecificationFile(location.state) ? location.state : null);
    const [initial] = useState(() => initialBuilderState(storageKey, importedFile, project, location.state?.newProject === true));
    // Сравниваем с результатом импорта, поскольку конструктор добавляет в YAML значения по умолчанию.
    const [chatStart] = useState<{ source: string; name: string } | null>(() => fromChat
        ? location.state?.chatStart ?? {
            source: initial.yamlContent ?? serializeSpecification(initial.doc),
            name: initial.doc.name.trim() || 'Без названия',
        }
        : null);

    useEffect(() => {
        if (!isSpecificationFile(location.state) && location.state?.newProject !== true) return;
        navigate(
            { pathname: location.pathname, search: location.search, hash: location.hash },
            { replace: true, state: chatStart ? { chatStart } : null },
        );
    }, [location, navigate, chatStart]);
    const [history, dispatch] = useReducer(historyReducer, {
        past: [],
        present: initial.doc,
        future: [],
    });
    const doc = history.present;
    const [yamlContent, setYamlContent] = useState<string | null>(initial.yamlContent);
    const [yamlResetSource, setYamlResetSource] = useState(initial.yamlContent);
    const [view, setView] = useState(initial.view);
    const serialized = useMemo(() => serializeSpecification(doc), [doc]);
    const yamlResult = useMemo(() => {
        if (initial.error && doc === initial.doc && yamlContent === initial.yamlContent) {
            return { document: null, error: initial.error };
        }

        return yamlContent === null || yamlContent === serialized
            ? { document: doc, error: null }
            : readBuilderYaml(yamlContent, doc);
    }, [initial, yamlContent, doc, serialized]);
    const currentDocument = view === 'yaml' && yamlContent !== yamlResetSource
        ? (yamlResult.document ?? doc)
        : doc;
    const yamlError = view === 'yaml' ? yamlResult.error : null;
    const hasYamlChanges = yamlContent !== null && yamlContent !== serialized;
    const [selection, setSelection] = useState<Selection>({ kind: 'generation' });
    const [dialog, setDialog] = useState<Dialog | null>(null);
    const [events, setEvents] = useState<BuilderEvent[]>([]);
    const [bottomTab, setBottomTab] = useState<BuilderBottomTab>('Правила (CEL)');
    const [saved, setSaved] = useState(() => project ? {
        revision: initial.revision ?? project.revision,
        key: projectSnapshotKey(project),
    } : null);
    const [conflict, setConflict] = useState(initial.conflict);
    const [conflictAction, setConflictAction] = useState<SaveAction | null>(null);
    const [isSaving, setIsSaving] = useState(false);
    const [saveError, setSaveError] = useState('');
    const [draftError, setDraftError] = useState('');
    const [notice, setNotice] = useState('');
    const [menuOpen, setMenuOpen] = useState(false);
    const menuRef = useRef<HTMLDivElement>(null);
    const saveRequest = useRef<AbortController | null>(null);
    const snapshot = useMemo<ProjectSnapshot>(() => ({
        name: currentDocument.name.trim() || 'Без названия',
        builderDocument: currentDocument,
        yamlSource: yamlContent,
        editorView: view,
    }), [currentDocument, yamlContent, view]);
    const snapshotKey = useMemo(() => projectSnapshotKey(snapshot), [snapshot]);
    const draftKey = projectDraftStorageKey(storageKey, project?.id);
    const dirty = saved?.key !== snapshotKey;

    const source = view === 'yaml' ? (yamlContent ?? serialized) : serialized;
    const unchangedInChat = chatStart && chatStart.source === source && chatStart.name === snapshot.name;
    const serializationError = view === 'builder' && hasDuplicateNames(doc)
        ? 'Переименуйте повторяющиеся таблицы, типы или поля, чтобы их можно было записать в YAML.'
        : null;
    const [validation, setValidation] = useState<ValidationState | null>(null);
    const [validationAttempt, setValidationAttempt] = useState(0);
    const currentValidation = validation?.source === source ? validation : null;
    const validationPending = !serializationError && currentValidation === null;
    const canGenerate = !serializationError && currentValidation?.result?.isValid === true;
    const diagnostics: Diagnostic[] = currentValidation?.result?.diagnostics.map(item => ({
        message: `${item.path}${item.line == null ? '' : ` (строка ${item.line})`} — ${item.message}`,
        severity: 'error',
    })) ?? [];
    if (serializationError) diagnostics.unshift({ message: serializationError, severity: 'error' });
    const validationStatus = serializationError ?? currentValidation?.error ?? (validationPending
        ? 'Проверяем спецификацию на сервере…'
        : canGenerate ? (project ? 'Спецификация прошла проверку' : 'Спецификация готова к генерации данных')
            : `Ошибок в спецификации: ${diagnostics.length}`);
    const retryValidation = () => {
        setValidation(null);
        setValidationAttempt(attempt => attempt + 1);
    };

    useEffect(() => {
        if (serializationError) return;

        const controller = new AbortController();
        const timer = window.setTimeout(async () => {
            try {
                const result = await validateSpecification(source, controller.signal);
                if (!controller.signal.aborted) setValidation({ source, result });
            } catch (err) {
                if (!controller.signal.aborted) {
                    const error = err as ApiError;
                    setValidation({ source, error: error.fields?.specification ?? error.message });
                }
            }
        }, 350);
        return () => {
            window.clearTimeout(timer);
            controller.abort();
        };
    }, [source, serializationError, validationAttempt]);
    const selectedTable =
        'tableId' in selection ? doc.tables.find(item => item.id === selection.tableId) : undefined;
    const selectedField =
        selectedTable && 'fieldId' in selection
            ? selectedTable.fields.find(item => item.id === selection.fieldId)
            : undefined;
    const selectedType =
        selection.kind === 'type'
            ? doc.types.find(item => item.id === selection.typeId)
            : undefined;
    const activeSelection: Selection =
        selection.kind === 'generation' ||
        selectedType ||
        (selectedTable &&
            (selection.kind === 'table' ||
                (selectedField && (selection.kind !== 'relation' || selectedField.reference))))
            ? selection
            : { kind: 'generation' };

    const addEvent = useCallback(
        (message: string) =>
            setEvents(previous =>
                [
                    { id: newId(), message, time: new Date().toLocaleTimeString('ru-RU') },
                    ...previous,
                ].slice(0, 80),
            ),
        [],
    );
    const change = (next: BuilderDocument, message = 'Изменены настройки спецификации') => {
        dispatch({ type: 'change', doc: next });
        if (message !== 'Изменены настройки спецификации') addEvent(message);
    };
    const switchView = (nextView: 'builder' | 'yaml') => {
        if (nextView === view) return true;
        if (nextView === 'builder') {
            if (yamlError) {
                setNotice('Исправьте ошибку YAML или отмените изменения, чтобы вернуться к схеме.');
                return false;
            }
            if (hasYamlChanges && yamlResult.document !== doc && yamlResult.document) {
                change(yamlResult.document, 'Применены изменения из YAML');
            }
        } else {
            if (serializationError) {
                setBottomTab('Валидация');
                setNotice(serializationError);
                return false;
            }
            setYamlResetSource(null);
        }
        setYamlContent(null);
        setView(nextView);
        setMenuOpen(false);
        return true;
    };
    const selectItem = (nextSelection: Selection) => {
        if (switchView('builder')) setSelection(nextSelection);
    };
    useEffect(() => {
        let error = '';
        try {
            const storage = project ? sessionStorage : localStorage;
            if (dirty) {
                const draft: ProjectDraft = { snapshot, revision: saved?.revision ?? null };
                storage.setItem(draftKey, JSON.stringify(draft));
            } else {
                storage.removeItem(draftKey);
            }
            if (project) {
                const legacyKey = `${storageKey}:${project.id}:${project.revision}`;
                localStorage.removeItem(legacyKey);
                localStorage.removeItem(`${legacyKey}:yaml`);
            }
        } catch {
            error = 'Не удалось сохранить черновик в браузере.';
        }
        let cancelled = false;
        queueMicrotask(() => {
            if (!cancelled) setDraftError(error);
        });
        return () => { cancelled = true; };
    }, [snapshot, dirty, saved?.revision, project, draftKey, storageKey]);
    useEffect(() => () => saveRequest.current?.abort(), []);

    const leaveEditor = useCallback((id: string, action: SaveAction) => {
        if (project) {
            try {
                sessionStorage.removeItem(draftKey);
            } catch {
                // Хранилище браузера может быть недоступно.
            }
        }
        if (action === 'generation') {
            // Просмотр старой версии не должен заменять текущую спецификацию проекта.
            const selected = unchangedInChat && project ? {
                ...(importedFile ?? createSpecificationFile(snapshot.name, source)),
                builderDocument: snapshot.yamlSource === null ? snapshot.builderDocument : null,
                revision: saved?.revision ?? project.revision,
            } : null;
            navigate(`/project/${id}${fromChat ? '?chat' : ''}`, {
                replace: true,
                state: selected ?? (chatStart ? { chatStart } : null),
            });
        } else {
            navigate(action === 'chat' ? `/project/${id}/chat` : `/project/${id}/edit${chatSearch}`, { replace: true });
        }
    }, [project, draftKey, fromChat, unchangedInChat, importedFile, chatStart, chatSearch, navigate, snapshot, source, saved]);

    const save = useCallback(async ({ overwrite, action = 'save' }: {
        overwrite?: SavedProject;
        action?: SaveAction;
    } = {}) => {
        if (saveRequest.current) return;
        const openGeneration = action === 'generation';
        const returnToChat = action === 'chat';
        if (returnToChat && serializationError) {
            setSaveError(serializationError);
            return;
        }
        if (project && unchangedInChat && (returnToChat || openGeneration)) {
            leaveEditor(project.id, action);
            return;
        }
        if (conflict && !overwrite) {
            setConflictAction(action);
            return;
        }
        if (snapshot.name.length > 200) {
            setSaveError('Название проекта должно содержать не более 200 символов.');
            return;
        }
        if (project && !dirty && !overwrite && !returnToChat) {
            if (openGeneration) leaveEditor(project.id, action);
            return;
        }

        const controller = new AbortController();
        saveRequest.current = controller;
        setIsSaving(true);
        setSaveError('');
        setConflictAction(null);
        
        try {
            const serverProject = project && saved
                ? await updateProject(project.id, snapshot, overwrite?.revision ?? saved.revision, controller.signal,
                    returnToChat ? source : undefined)
                : await createProject(snapshot, controller.signal);
            if (controller.signal.aborted) return;
            if (!project) {
                try {
                    for (const key of [draftKey, storageKey, `${storageKey}:yaml`]) localStorage.removeItem(key);
                } catch {
                    // A successful server save can continue if browser storage is blocked.
                }
            }
            if (returnToChat || openGeneration || !project) {
                leaveEditor(serverProject.id, action);
                return;
            }
            setSaved({ revision: serverProject.revision, key: snapshotKey });
            if (snapshot.builderDocument !== doc) {
                dispatch({ type: 'change', doc: snapshot.builderDocument });
            }
            setYamlResetSource(snapshot.yamlSource);
            setConflict(null);
            setNotice('Проект сохранён.');
            addEvent('Проект сохранён');
        } catch (error) {
            if (controller.signal.aborted) return;
            const apiError = error as ApiError;
            if (apiError.status === 409 && project) {
                try {
                    const latest = await getProject(project.id, controller.signal);
                    if (!controller.signal.aborted) {
                        setConflict(latest);
                        setConflictAction(action);
                    }
                } catch {
                    if (!controller.signal.aborted) {
                        setSaveError('Проект изменился на сервере. Не удалось загрузить новую версию. Повторите сохранение.');
                    }
                }
            } else {
                setSaveError(apiError.status === 413
                    ? 'Размер проекта превышает допустимый предел.'
                    : Object.values(apiError.fields ?? {})[0] ?? apiError.message ?? 'Не удалось сохранить проект.');
            }
        } finally {
            if (saveRequest.current === controller) saveRequest.current = null;
            if (!controller.signal.aborted) setIsSaving(false);
        }
    }, [conflict, snapshot, doc, project, dirty, saved, snapshotKey, draftKey, storageKey, leaveEditor, addEvent,
        serializationError, source, unchangedInChat]);

    const openServerVersion = (latest: SavedProject) => {
        const builderDocument = readDraft(JSON.stringify(latest.builderDocument));
        if (!builderDocument) {
            setConflictAction(null);
            setSaveError('Версия документа проекта на сервере не поддерживается редактором.');
            return;
        }
        dispatch({ type: 'reset', doc: builderDocument });
        setYamlContent(latest.yamlSource);
        setYamlResetSource(latest.yamlSource);
        setView(latest.editorView);
        setSaved({ revision: latest.revision, key: projectSnapshotKey({ ...latest, builderDocument }) });
        setSelection({ kind: 'generation' });
        setConflict(null);
        setSaveError('');
        setConflictAction(null);
    };

    useEffect(() => {
        const handler = (event: BeforeUnloadEvent) => {
            if ((dirty && !unchangedInChat && (project || draftError)) || isSaving) event.preventDefault();
        };
        window.addEventListener('beforeunload', handler);
        return () => window.removeEventListener('beforeunload', handler);
    }, [dirty, unchangedInChat, isSaving, project, draftError]);
    useEffect(() => {
        if (!notice) return;
        const timeout = window.setTimeout(() => setNotice(''), 4500);
        return () => window.clearTimeout(timeout);
    }, [notice]);
    useEffect(() => {
        const handler = (event: KeyboardEvent) => {
            if (!(event.ctrlKey || event.metaKey)) return;
            if (event.target instanceof HTMLElement && event.target.closest('dialog')) {
                if (event.key.toLowerCase() === 's') event.preventDefault();
                return;
            }
            if (event.key.toLowerCase() === 's') {
                event.preventDefault();
                void save();
                return;
            }
            if (view === 'yaml') return;
            if (
                event.target instanceof HTMLElement &&
                (['INPUT', 'TEXTAREA', 'SELECT'].includes(event.target.tagName) ||
                    event.target.isContentEditable)
            )
                return;
            if (event.key.toLowerCase() === 'z') {
                event.preventDefault();
                dispatch({ type: event.shiftKey ? 'redo' : 'undo' });
            }
            if (event.key.toLowerCase() === 'y') {
                event.preventDefault();
                dispatch({ type: 'redo' });
            }
        };
        window.addEventListener('keydown', handler);
        return () => window.removeEventListener('keydown', handler);
    }, [save, view]);
    useEffect(() => {
        if (!menuOpen) return;
        const outside = (event: PointerEvent) => {
            if (!menuRef.current?.contains(event.target as Node)) setMenuOpen(false);
        };
        const escape = (event: KeyboardEvent) => {
            if (event.key === 'Escape') setMenuOpen(false);
        };
        document.addEventListener('pointerdown', outside);
        document.addEventListener('keydown', escape);
        return () => {
            document.removeEventListener('pointerdown', outside);
            document.removeEventListener('keydown', escape);
        };
    }, [menuOpen]);

    const file = () => createSpecificationFile(currentDocument.name, source);
    const download = async (format: 'yaml' | 'json') => {
        if (serializationError) {
            setBottomTab('Валидация');
            setNotice(serializationError);
            setMenuOpen(false);
            return;
        }
        if (!canGenerate) {
            try {
                const result = await validateSpecification(source);
                if (!result.isValid) {
                    const diagnostic = result.diagnostics[0];
                    setNotice(`${diagnostic.path} — ${diagnostic.message}`);
                    return;
                }
            } catch (err) {
                setNotice((err as ApiError).message);
                return;
            }
        }
        const data = format === 'json' ? readSpecification(file()).data : null;
        if (format === 'json' && !data) {
            setNotice('Не удалось преобразовать YAML в JSON.');
            return;
        }
        const url = URL.createObjectURL(
            new Blob(
                [data ? JSON.stringify(data, null, 2) : source],
                {
                    type: format === 'json' ? 'application/json' : 'application/yaml',
                },
            ),
        );
        const link = document.createElement('a');
        link.href = url;
        link.download = file().fileName.replace(/\.yaml$/, `.${format}`);
        link.click();
        window.setTimeout(() => URL.revokeObjectURL(url), 1000);
        setMenuOpen(false);
        addEvent(`Спецификация выгружена в ${format.toUpperCase()}`);
    };
    const create = (name: string, rows: number, type: string) => {
        if (dialog?.kind === 'table') {
            const id = newId();
            change(
                {
                    ...doc,
                    tables: [
                        ...doc.tables,
                        {
                            id,
                            name,
                            rows,
                            x: 60 + (doc.tables.length % 3) * 330,
                            y: 50 + Math.floor(doc.tables.length / 3) * 300,
                            description: '',
                            locale: '',
                            mode: 'unique',
                            fields: [],
                        },
                    ],
                },
                `Создана таблица ${name}`,
            );
            setSelection({ kind: 'table', tableId: id });
        } else if (dialog?.kind === 'field') {
            const table = doc.tables.find(item => item.id === dialog.tableId);
            if (!table) return;
            const field = newField(name, type);
            if (name === 'id' && !table.fields.length) field.primary = true;
            change(
                updateTable(doc, table.id, { fields: [...table.fields, field] }),
                `Добавлено поле ${table.name}.${name}`,
            );
            setSelection({ kind: 'field', tableId: table.id, fieldId: field.id });
        } else if (dialog?.kind === 'type') {
            const id = newId();
            change(
                {
                    ...doc,
                    types: [...doc.types, { id, name, base: type, values: [], description: '' }],
                },
                `Добавлен тип ${name}`,
            );
            setSelection({ kind: 'type', typeId: id });
        }
        setDialog(null);
    };
    const removeSelected = () => {
        if (selection.kind === 'table' && selectedTable) {
            change(removeTable(doc, selectedTable.id), `Удалена таблица ${selectedTable.name}`);
            setSelection({ kind: 'generation' });
        } else if (selectedTable && selectedField) {
            if (selection.kind === 'relation') {
                change(
                    updateField(doc, selectedTable.id, selectedField.id, { reference: undefined }),
                    `Удалена связь поля ${selectedField.name}`,
                );
                setSelection({
                    kind: 'field',
                    tableId: selectedTable.id,
                    fieldId: selectedField.id,
                });
            } else {
                change(
                    removeField(doc, selectedTable.id, selectedField.id),
                    `Удалено поле ${selectedTable.name}.${selectedField.name}`,
                );
                setSelection({ kind: 'table', tableId: selectedTable.id });
            }
        } else if (selectedType) {
            change(
                {
                    ...doc,
                    types: doc.types.filter(type => type.id !== selectedType.id),
                    tables: doc.tables.map(table => ({
                        ...table,
                        fields: table.fields.map(field =>
                            field.type === selectedType.name
                                ? {
                                      ...field,
                                      type:
                                          selectedType.base === 'enum'
                                              ? 'string'
                                              : selectedType.base,
                                  }
                                : field,
                        ),
                    })),
                },
                `Удалён тип ${selectedType.name}`,
            );
            setSelection({ kind: 'generation' });
        }
        setDialog(null);
    };
    const connect = (
        sourceTableId: string,
        sourceFieldId: string,
        targetTableId: string,
        targetFieldId: string,
    ) => {
        const source = doc.tables
            .find(table => table.id === sourceTableId)
            ?.fields.find(field => field.id === sourceFieldId);
        const target = doc.tables
            .find(table => table.id === targetTableId)
            ?.fields.find(field => field.id === targetFieldId);
        if (!source || !target) return;
        if (!target.primary && !target.unique) {
            setNotice('Выберите первичный или уникальный ключ в качестве цели связи.');
            return;
        }
        const sourceType = effectiveFieldType(source);
        if (baseType(doc, sourceType) !== baseType(doc, effectiveFieldType(target))) {
            setNotice('Для связи типы исходного и целевого полей должны совпадать.');
            return;
        }
        change(
            updateField(doc, sourceTableId, sourceFieldId, {
                reference: newReference(targetTableId, targetFieldId),
                generator: '',
                type: sourceType,
            }),
            `Создана связь ${source.name} → ${target.name}`,
        );
        setSelection({ kind: 'relation', tableId: sourceTableId, fieldId: sourceFieldId });
    };
    const deleteName =
        selection.kind === 'relation'
            ? `связь поля «${selectedField?.name}»`
            : selectedField
              ? `поле «${selectedField.name}»`
              : selectedTable
                ? `таблицу «${selectedTable.name}»`
                : `тип «${selectedType?.name}»`;

    return (
        <main
            className={`builder-layout${view === 'yaml' ? ' builder-layout--yaml' : ''}`}
            inert={isSaving}
        >
            <BuilderSidebar
                doc={doc}
                selection={activeSelection}
                onSelect={selectItem}
                onAddTable={() => {
                    if (switchView('builder')) setDialog({ kind: 'table' });
                }}
                onAddType={() => {
                    if (switchView('builder')) setDialog({ kind: 'type' });
                }}
            />
            <header className="builder-header">
                <div className="builder-header__identity">
                    <button
                        type="button"
                        className="builder-icon-button"
                        disabled={isSaving}
                        aria-label={backLabel}
                        title={backLabel}
                        onClick={() => fromChat ? void save({ action: 'chat' }) : navigate('/dashboard' + chatSearch)}
                    >
                        <ArrowLeft size={17} aria-hidden="true" />
                    </button>
                    <div className="builder-header__title">
                        <h1>Конструктор спецификации</h1>
                        <button
                            type="button"
                            title="Изменить название и настройки"
                            onClick={() => selectItem({ kind: 'generation' })}
                        >
                            {snapshot.name}
                        </button>
                    </div>
                    <span className="builder-count">v{currentDocument.version}</span>
                </div>
                <div
                    className="builder-view-tabs"
                    role="group"
                    aria-label="Режим редактирования"
                >
                    <button
                        type="button"
                        className={view === 'builder' ? 'is-active' : ''}
                        aria-pressed={view === 'builder'}
                        onClick={() => switchView('builder')}
                    >
                        Конструктор
                    </button>
                    <button
                        type="button"
                        className={view === 'yaml' ? 'is-active' : ''}
                        aria-pressed={view === 'yaml'}
                        onClick={() => switchView('yaml')}
                    >
                        YAML
                    </button>
                </div>
                <div className="builder-header__actions">
                    <div className="builder-header__history">
                        <button
                            title="Отменить (Ctrl+Z)"
                            aria-label="Отменить действие"
                            disabled={view === 'yaml' || !history.past.length}
                            onClick={() => {
                                dispatch({ type: 'undo' });
                                addEvent('Действие отменено');
                            }}
                        >
                            <ArrowReturnLeft size={19} />
                        </button>
                        <button
                            title="Повторить (Ctrl+Shift+Z)"
                            aria-label="Повторить действие"
                            disabled={view === 'yaml' || !history.future.length}
                            onClick={() => {
                                dispatch({ type: 'redo' });
                                addEvent('Действие повторено');
                            }}
                        >
                            <ArrowReturnRight size={19} />
                        </button>
                    </div>
                    <div className="builder-save" ref={menuRef}>
                        <div className="builder-save__buttons">
                            <button disabled={isSaving} onClick={() => void save()}>
                                {isSaving ? 'Сохраняем…' : 'Сохранить'}
                            </button>
                            <button
                                aria-label="Варианты сохранения"
                                aria-expanded={menuOpen}
                                onClick={() => setMenuOpen(!menuOpen)}
                            >
                                <ChevronDown size={13} />
                            </button>
                        </div>
                        {menuOpen && (
                            <div className="builder-save__menu">
                                <button onClick={() => void download('yaml')}>
                                    <Download size={16} />
                                    Скачать YAML
                                </button>
                                <button onClick={() => void download('json')}>
                                    <Download size={16} />
                                    Скачать JSON
                                </button>
                                <p>{conflict ? 'Конфликт версий' : unchangedInChat ? 'Нет изменений'
                                    : dirty ? 'Есть несохранённые изменения' : 'Проект сохранён'}</p>
                                <p role="status">{validationStatus}</p>
                                {view === 'yaml' && (
                                    <p>Для применения YAML откройте вкладку «Конструктор».</p>
                                )}
                            </div>
                        )}
                    </div>
                    <button
                        type="button"
                        className="builder-button builder-button--primary builder-header__generation"
                        disabled={isSaving || !canGenerate}
                        title={!canGenerate ? validationStatus : undefined}
                        onClick={() => void save({ action: 'generation' })}
                    >
                        Перейти к генерации
                        <ArrowRight size={15} aria-hidden="true" />
                    </button>
                </div>
            </header>
            <div
                className="builder-workspace"
                hidden={view === 'yaml'}
            >
                <BuilderCanvas
                    doc={doc}
                    selection={activeSelection}
                    onSelect={setSelection}
                    onChange={change}
                    onAddTable={() => setDialog({ kind: 'table' })}
                    onAddField={tableId => setDialog({ kind: 'field', tableId })}
                    onConnect={connect}
                />
                <BuilderBottomPanel
                    doc={doc}
                    onChange={change}
                    diagnostics={diagnostics}
                    validationStatus={validationStatus}
                    isValidated={canGenerate}
                    onRetryValidation={currentValidation?.error ? retryValidation : undefined}
                    events={events}
                    tab={bottomTab}
                    onTabChange={setBottomTab}
                    selection={activeSelection}
                    onSelect={setSelection}
                />
            </div>
            {view === 'yaml' && (
                <BuilderYamlEditor
                    content={yamlContent ?? serialized}
                    error={diagnostics.map(item => item.message).join('\n') || null}
                    validationStatus={validationStatus}
                    visualError={yamlError}
                    isValidated={canGenerate}
                    onRetryValidation={currentValidation?.error ? retryValidation : undefined}
                    hasChanges={yamlContent !== null && yamlContent !== yamlResetSource && hasYamlChanges}
                    onChange={setYamlContent}
                    onReset={() => setYamlContent(yamlResetSource)}
                />
            )}
            {view === 'builder' && (
                <BuilderInspector
                    key={JSON.stringify(activeSelection)}
                    doc={doc}
                    selection={activeSelection}
                    onChange={change}
                    onSelect={setSelection}
                    onDelete={() => setDialog({ kind: 'delete' })}
                    onAddTable={() => setDialog({ kind: 'table' })}
                />
            )}
            {(notice || saveError || draftError) && (
                <div
                    className={`builder-notice${saveError || draftError ? ' builder-notice--error' : ''}`}
                    role={saveError || draftError ? 'alert' : 'status'}
                >
                    {saveError || draftError || notice}
                    <button
                        aria-label="Закрыть уведомление"
                        onClick={() => {
                            setNotice('');
                            setSaveError('');
                            setDraftError('');
                        }}
                    >
                        ×
                    </button>
                </div>
            )}
            {conflictAction && conflict && (
                <BuilderDialog title="Проект изменился на сервере" onClose={() => setConflictAction(null)}>
                    <div className="builder-dialog__body">
                        <p className="builder-hint">
                            Ваши правки остались в редакторе. Вы можете заменить серверную версию своими правками
                            или открыть серверную версию и сбросить локальные изменения.
                        </p>
                        <div className="builder-dialog__actions">
                            <button className="builder-button" onClick={() => openServerVersion(conflict)}>
                                Открыть версию сервера
                            </button>
                            <button
                                className="builder-button builder-button--primary"
                                onClick={() => void save({ overwrite: conflict, action: conflictAction })}
                            >
                                Сохранить мои правки
                            </button>
                        </div>
                    </div>
                </BuilderDialog>
            )}
            {dialog && dialog.kind !== 'delete' && (
                <CreateItemDialog
                    kind={dialog.kind}
                    doc={doc}
                    tableId={'tableId' in dialog ? dialog.tableId : undefined}
                    onClose={() => setDialog(null)}
                    onCreate={create}
                />
            )}
            {dialog?.kind === 'delete' && (
                <BuilderDialog
                    title="Удаление элемента"
                    onClose={() => setDialog(null)}
                >
                    <div className="builder-dialog__body">
                        <p>Удалить {deleteName}?</p>
                        <p className="builder-hint">
                            {selectedType
                                ? 'У использующих этот тип полей останется базовый тип.'
                                : selection.kind === 'relation'
                                  ? 'Поля и таблицы сохранятся.'
                                  : 'Связи с удаляемым элементом также будут удалены. ' +
                                    'Проверьте правила CEL и вычисляемые выражения.'}{' '}
                            Действие можно отменить.
                        </p>
                        <div className="builder-dialog__actions">
                            <button
                                className="builder-button builder-button--danger"
                                onClick={removeSelected}
                            >
                                Удалить
                            </button>
                            <button
                                className="builder-button"
                                onClick={() => setDialog(null)}
                            >
                                Отменить
                            </button>
                        </div>
                    </div>
                </BuilderDialog>
            )}
        </main>
    );
}
