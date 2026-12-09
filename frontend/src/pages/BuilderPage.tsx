import { useCallback, useEffect, useMemo, useReducer, useRef, useState } from 'react';
import { Link, useLocation, useNavigate, useParams } from 'react-router-dom';
import { stringify } from 'yaml';
import { validateDatasetSpecification, validateSpecification, type SpecificationValidation } from '../api/specifications';
import { type ApiError } from '../api/request';
import { createProject, updateProject, type SavedProject } from '../api/projects';
import {
    ArrowLeft,
    ArrowReturnLeft,
    ArrowReturnRight,
    Check2,
    ChevronDown,
    Download,
    FileEarmarkCode,
} from 'react-bootstrap-icons';
import { useAuth } from '../context/AuthContext';
import { useProject } from '../hooks/useProject';
import { BuilderSidebar } from '../components/builder/BuilderSidebar';
import { BuilderCanvas } from '../components/builder/BuilderCanvas';
import { BuilderInspector } from '../components/builder/BuilderInspector';
import { BuilderBottomPanel, type BuilderEvent } from '../components/builder/BuilderBottomPanel';
import { BuilderDialog, CreateItemDialog } from '../components/builder/BuilderDialog';
import { BuilderYamlEditor } from '../components/builder/BuilderYamlEditor';
import { readBuilderYaml } from '../lib/builderYaml';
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
type HistoryAction = { type: 'change'; doc: BuilderDocument } | { type: 'undo' | 'redo' };
function historyReducer(state: History, action: HistoryAction): History {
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

function initialBuilderState(storageKey: string, file: SpecificationFile | null, project?: SavedProject) {
    if (file) {
        const parsed = readSpecification(file);
        const base = {
            ...emptyDocument(),
            name: specificationTitle(file, parsed.data),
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
        };
    }

    const fallback = {
        doc: project?.builderDocument ?? emptyDocument(),
        yamlContent: project?.yamlSource ?? null,
        view: project?.editorView ?? 'builder',
        error: null,
    };
    try {
        const draft = readDraft(localStorage.getItem(storageKey));
        const yamlContent = localStorage.getItem(`${storageKey}:yaml`);
        if (draft || yamlContent !== null) {
            return {
                doc: draft ?? fallback.doc,
                yamlContent,
                view: yamlContent === null ? 'builder' as const : 'yaml' as const,
                error: null,
            };
        }
    } catch {
        // Saving reports unavailable browser storage.
    }
    return fallback;
}

export function BuilderPage() {
    const { user } = useAuth();
    const location = useLocation();
    const navigate = useNavigate();
    const { id } = useParams();
    const { project, error } = useProject(id) ?? {};
    const [file] = useState(() => (isSpecificationFile(location.state) ? location.state : null));

    useEffect(() => {
        if (!isSpecificationFile(location.state)) return;

        // Consume the imported file so reload restores the edited draft, not the original file.
        navigate(
            { pathname: location.pathname, search: location.search, hash: location.hash },
            { replace: true, state: null },
        );
    }, [location, navigate]);

    if (error) return <p role="alert">{error} <Link to="/dashboard">К проектам</Link></p>;
    if (id && !project) return <p role="status">Загружаем проект…</p>;

    const draftKey = `dataforge:builder:v1:${user?.email ?? 'local'}`;
    const storageKey = project ? `${draftKey}:${project.id}:${project.revision}` : draftKey;
    return (
        <BuilderEditor
            key={storageKey}
            storageKey={storageKey}
            file={project ? null : file}
            project={project}
        />
    );
}

function BuilderEditor({
    storageKey,
    file: importedFile,
    project,
}: {
    storageKey: string;
    file: SpecificationFile | null;
    project?: SavedProject;
}) {
    const navigate = useNavigate();
    const [initial] = useState(() => initialBuilderState(storageKey, importedFile, project));
    const [history, dispatch] = useReducer(historyReducer, {
        past: [],
        present: initial.doc,
        future: [],
    });
    const doc = history.present;
    const yamlStorageKey = `${storageKey}:yaml`;
    const [yamlContent, setYamlContent] = useState<string | null>(initial.yamlContent);
    const [yamlResetSource, setYamlResetSource] = useState(initial.yamlContent);
    const [view, setView] = useState(initial.view);
    const serialized = useMemo(() => serializeSpecification(doc), [doc]);
    const yamlResult = useMemo(() => {
        if (initial.error && yamlContent === initial.yamlContent) {
            return { document: null, error: initial.error };
        }

        return yamlContent === null || yamlContent === serialized
            ? { document: doc, error: null }
            : readBuilderYaml(yamlContent, doc);
    }, [initial, yamlContent, doc, serialized]);
    const currentDocument = view === 'yaml' ? (yamlResult.document ?? doc) : doc;
    const yamlError = view === 'yaml' ? yamlResult.error : null;
    const hasYamlChanges = yamlContent !== null && yamlContent !== serialized;
    const [selection, setSelection] = useState<Selection>({ kind: 'generation' });
    const [dialog, setDialog] = useState<Dialog | null>(null);
    const [events, setEvents] = useState<BuilderEvent[]>([]);
    const [bottomTab, setBottomTab] = useState('Правила (CEL)');
    const [savedDocument, setSavedDocument] = useState<BuilderDocument | null>(null);
    const [saveError, setSaveError] = useState('');
    const [projectError, setProjectError] = useState('');
    const [isSavingProject, setIsSavingProject] = useState(false);
    const projectRequest = useRef<AbortController | null>(null);
    const [notice, setNotice] = useState('');
    const [menuOpen, setMenuOpen] = useState(false);
    const menuRef = useRef<HTMLDivElement>(null);

    useEffect(() => () => projectRequest.current?.abort(), []);

    useEffect(() => {
        if (!importedFile) return;

        try {
            localStorage.setItem(storageKey, JSON.stringify(initial.doc));
            setSavedDocument(initial.doc);
        } catch {
            setSaveError('Не удалось сохранить загруженную спецификацию в браузере.');
        }
    }, [initial, importedFile, storageKey]);

    const source = view === 'yaml' ? (yamlContent ?? serialized) : serialized;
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
        : canGenerate ? 'Спецификация готова к генерации данных'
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
                const result = await validateDatasetSpecification(source, controller.signal);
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
            if (hasYamlChanges) change(currentDocument, 'Применены изменения из YAML');
        } else {
            if (serializationError) {
                setBottomTab('Диагностика');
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
    const save = useCallback(
        (manual = false) => {
            try {
                if (yamlError && yamlContent !== null) {
                    localStorage.setItem(yamlStorageKey, yamlContent);
                    setSaveError('');
                    if (manual) setNotice('Исходный YAML сохранён в браузере.');
                    return true;
                }
                localStorage.setItem(storageKey, JSON.stringify(currentDocument));
                localStorage.removeItem(yamlStorageKey);
                if (currentDocument !== doc) {
                    dispatch({ type: 'change', doc: currentDocument });
                }
                setYamlContent(null);
                setSavedDocument(currentDocument);
                setSaveError('');
                if (manual) {
                    setNotice('Спецификация сохранена в этом браузере');
                    addEvent('Спецификация сохранена в браузере');
                }
                return true;
            } catch {
                setSaveError(
                    'Не удалось сохранить черновик в браузере. Скачайте YAML или JSON, чтобы сохранить работу.',
                );
                return false;
            }
        },
        [doc, currentDocument, yamlError, yamlContent, storageKey, yamlStorageKey, addEvent],
    );
    useEffect(() => {
        try {
            if (yamlContent === null) localStorage.removeItem(yamlStorageKey);
            else localStorage.setItem(yamlStorageKey, yamlContent);
        } catch {
            setSaveError('Не удалось сохранить черновик YAML в браузере. Не закрывайте редактор.');
        }
    }, [yamlContent, yamlStorageKey]);
    useEffect(() => {
        if (view === 'yaml') return;
        const timeout = window.setTimeout(() => save(), 350);
        return () => window.clearTimeout(timeout);
    }, [save, view]);
    useEffect(() => {
        const handler = (event: BeforeUnloadEvent) => {
            if (savedDocument !== doc || hasYamlChanges) event.preventDefault();
        };
        window.addEventListener('beforeunload', handler);
        return () => window.removeEventListener('beforeunload', handler);
    }, [doc, savedDocument, hasYamlChanges]);
    useEffect(() => {
        if (!notice) return;
        const timeout = window.setTimeout(() => setNotice(''), 4500);
        return () => window.clearTimeout(timeout);
    }, [notice]);
    useEffect(() => {
        const handler = (event: KeyboardEvent) => {
            if (!(event.ctrlKey || event.metaKey)) return;
            if (event.key.toLowerCase() === 's') {
                event.preventDefault();
                save(true);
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

    const openGeneration = async () => {
        if (projectRequest.current || !save()) return;

        const controller = new AbortController();
        projectRequest.current = controller;
        setIsSavingProject(true);
        setProjectError('');
        const snapshot = {
            name: currentDocument.name,
            builderDocument: currentDocument,
            yamlSource: view === 'yaml' ? source : null,
            editorView: view,
        };

        try {
            const saved = project
                ? await updateProject(project, snapshot, controller.signal)
                : await createProject(snapshot, controller.signal);
            if (!controller.signal.aborted) navigate(`/project/${saved.id}`, { replace: true });
        } catch (err) {
            if (!controller.signal.aborted) {
                const error = err as ApiError;
                setProjectError(error.fields?.name ?? error.message);
            }
        } finally {
            projectRequest.current = null;
            if (!controller.signal.aborted) setIsSavingProject(false);
        }
    };

    const file = () => createSpecificationFile(currentDocument.name, source);
    const download = async (format: 'yaml' | 'json') => {
        if (serializationError) {
            setBottomTab('Диагностика');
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
                    types: [...doc.types, { id, name, base: type, values: '', description: '' }],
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
        <main className={`builder-layout${view === 'yaml' ? ' builder-layout--yaml' : ''}`}>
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
                <button
                    className="builder-icon-button"
                    aria-label="Вернуться к проектам"
                    title="Вернуться к проектам"
                    onClick={() => {
                        if (save()) navigate('/dashboard');
                    }}
                >
                    <ArrowLeft size={19} />
                </button>
                <div className="builder-header__title">
                    <h1>Конструктор спецификации</h1>
                    <button
                        title="Изменить название и настройки"
                        onClick={() => selectItem({ kind: 'generation' })}
                    >
                        {doc.name || 'Без названия'}
                    </button>
                </div>
                <span className="builder-count">v{doc.version}</span>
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
                <span
                    className="builder-save-state"
                    role="status"
                >
                    {yamlError ? (
                        'Редактирование исходного YAML'
                    ) : hasYamlChanges ? (
                        'Изменения YAML не применены'
                    ) : saveError ? (
                        'Не сохранено'
                    ) : savedDocument === doc ? (
                        <>
                            <Check2 size={14} /> Сохранено в браузере
                        </>
                    ) : view === 'yaml' ? (
                        'Есть несохранённые изменения'
                    ) : (
                        'Сохранение…'
                    )}
                </span>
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
                <div
                    className="builder-save"
                    ref={menuRef}
                >
                    <div className="builder-save__buttons">
                        <button onClick={() => save(true)}>Сохранить</button>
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
                            <button
                                onClick={() => {
                                    switchView('yaml');
                                    setMenuOpen(false);
                                }}
                            >
                                <FileEarmarkCode size={16} />
                                Открыть YAML
                            </button>
                            <button
                                disabled={!canGenerate || isSavingProject}
                                title={validationStatus}
                                onClick={() => void openGeneration()}
                            >
                                <Check2 size={16} />
                                {isSavingProject ? 'Сохраняем проект…' : 'Спецификация готова'}
                            </button>
                            <p role="status">{validationStatus}</p>
                            {projectError && <p role="alert">{projectError}</p>}
                            <p>
                                {view === 'yaml'
                                    ? 'Чтобы применить YAML, нажмите «Сохранить».'
                                    : 'Черновик автоматически сохраняется в этом браузере.'}
                            </p>
                        </div>
                    )}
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
            {(notice || saveError) && (
                <div
                    className={`builder-notice${saveError ? ' builder-notice--error' : ''}`}
                    role={saveError ? 'alert' : 'status'}
                >
                    {saveError || notice}
                    <button
                        aria-label="Закрыть уведомление"
                        onClick={() => {
                            setNotice('');
                            setSaveError('');
                        }}
                    >
                        ×
                    </button>
                </div>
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
