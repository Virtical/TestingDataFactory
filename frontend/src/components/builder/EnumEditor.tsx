import { useEffect, useRef, useState } from 'react';
import { flushSync } from 'react-dom';
import { ArrowRepeat, BoxArrowUpRight, Globe2, Stars } from 'react-bootstrap-icons';
import { suggestEnum, type EnumSuggestion } from '../../api/enumSuggestions';
import { enumValues, type BuilderType, type EnumRequest, type EnumSource } from '../../lib/builderModel';
import { Control, NumberInput } from './BuilderControls';
import { BuilderDialog } from './BuilderDialog';
import './EnumEditor.css';

type Props = { type: BuilderType; onChange: (type: BuilderType) => void };

function SourceLink({ sourceUrl }: { sourceUrl: string }) {
    if (!/^https?:\/\//i.test(sourceUrl) || !URL.canParse(sourceUrl)) return null;
    const host = new URL(sourceUrl).hostname;
    return (
        <a href={sourceUrl} target="_blank" rel="noopener noreferrer" title={sourceUrl}>
            <span>{host}</span> <BoxArrowUpRight size={11} />
        </a>
    );
}

export function EnumEditor({ type, onChange }: Props) {
    const [open, setOpen] = useState(false);
    const values = new Set(enumValues(type.values));
    const last = type.suggestion;
    const sources = last?.sources.filter(source => values.has(source.value)) ?? [];
    return (
        <div className="enum-editor">
            <Control label={`Значения (${values.size}) · по одному в строке`} stacked>
                <textarea
                    rows={6}
                    value={type.values.join('\n')}
                    placeholder={'new\nprocessing\ncompleted'}
                    onChange={event => onChange({ ...type, values: event.target.value.split('\n') })}
                />
            </Control>
            <button type="button" className="builder-button enum-editor__open" onClick={() => setOpen(true)}>
                <Stars size={16} /> Подобрать значения с ИИ
            </button>
            {last && (
                <div className="enum-editor__history">
                    {last.mode === 'web' ? 'Поиск в интернете' : 'Генерация с ИИ'}
                    {' · '}{new Date(last.updatedAt).toLocaleDateString('ru-RU')}
                    <p>{last.prompt}</p>
                    {sources.length > 0 && (
                        <details>
                            <summary>Значения с источниками ({sources.length})</summary>
                            {sources.map(source => (
                                <div key={source.value}>
                                    {source.value} <SourceLink sourceUrl={source.sourceUrl} />
                                </div>
                            ))}
                        </details>
                    )}
                </div>
            )}
            {open && (
                <SuggestionDialog type={type} onChange={onChange} onClose={() => setOpen(false)} />
            )}
        </div>
    );
}

type Row = EnumSuggestion & { checked: boolean; original: string };

function SuggestionDialog({ type, onChange, onClose }: Props & { onClose: () => void }) {
    const last = type.suggestion;
    const [mode, setMode] = useState<EnumRequest['mode']>(last?.mode ?? 'web');
    const [prompt, setPrompt] = useState(last?.prompt ?? '');
    const [limit, setLimit] = useState<number | undefined>(last?.limit ?? 50);
    const [rows, setRows] = useState<Row[] | null>(null);
    const [replace, setReplace] = useState(false);
    const [filter, setFilter] = useState('');
    const [editing, setEditing] = useState<number | null>(null);
    const [error, setError] = useState('');
    const [pending, setPending] = useState(false);
    const controller = useRef<AbortController | null>(null);
    const firstValue = useRef<HTMLInputElement | null>(null);
    useEffect(() => () => controller.current?.abort(), []);

    const current = new Set(enumValues(type.values));
    const selected = rows?.filter(row => row.checked && row.value.trim()) ?? [];
    const next = new Set(replace ? [] : current);
    for (const row of selected) next.add(row.value.trim());
    const removed = [...current].filter(value => !next.has(value));
    const added = next.size - current.size + removed.length;
    const visible = (row: Row, index: number) =>
        index === editing || row.value.toLowerCase().includes(filter.trim().toLowerCase());
    const filtered = rows?.filter(visible) ?? [];
    const allChecked = filtered.length > 0 && filtered.every(row => row.checked);
    const canSubmit = prompt.trim() && limit && Number.isInteger(limit) && limit >= 1 && limit <= 100;

    async function run() {
        if (!canSubmit || pending) return;
        const request = new AbortController();
        controller.current = request;
        setPending(true);
        setError('');
        try {
            const result = await suggestEnum({ mode, prompt: prompt.trim(), limit }, request.signal);
            if (!result.length) {
                setError('Подходящих значений нет. Уточните запрос и попробуйте ещё раз.');
                return;
            }
            setFilter('');
            setRows(result.map(item => ({ ...item, original: item.value, checked: true })));
        } catch (reason) {
            if (!request.signal.aborted) {
                setError((reason as Error).message || 'Не удалось подобрать значения. Попробуйте ещё раз.');
            }
        } finally {
            if (!request.signal.aborted) setPending(false);
        }
    }

    function apply() {
        if (!limit || !selected.length) return;
        const sources = new Map<string, EnumSource>();
        if (!replace) {
            for (const source of last?.sources ?? []) {
                if (current.has(source.value)) sources.set(source.value, source);
            }
        }
        for (const row of selected) {
            if (row.sourceUrl && row.value.trim() === row.original) {
                sources.set(row.original, { value: row.original, sourceUrl: row.sourceUrl });
            }
        }
        onChange({
            ...type,
            values: [...next],
            suggestion: {
                prompt: prompt.trim(), limit, mode, updatedAt: new Date().toISOString(),
                sources: [...sources.values()],
            },
        });
        onClose();
    }

    function update(row: Row, patch: Partial<Row>) {
        setRows(rows!.map(item => item === row ? { ...item, ...patch } : item));
    }

    return (
        <BuilderDialog title={`Подбор значений · ${type.name}`} onClose={onClose}>
            <div className="builder-dialog__body enum-picker">
                {!rows ? (
                    <form onSubmit={event => { event.preventDefault(); void run(); }}>
                        <div className="enum-picker__switch" role="group" aria-label="Источник значений">
                            <button type="button" aria-pressed={mode === 'web'} disabled={pending}
                                onClick={() => { setMode('web'); setError(''); }}>
                                <Globe2 /> Поиск в интернете
                            </button>
                            <button type="button" aria-pressed={mode === 'generate'} disabled={pending}
                                onClick={() => { setMode('generate'); setError(''); }}>
                                <Stars /> Генерация с ИИ
                            </button>
                        </div>
                        <Control label="Какие значения нужны?" stacked>
                            <textarea autoFocus rows={4} maxLength={400} value={prompt} disabled={pending}
                                placeholder={mode === 'web' ? 'Названия станций метро Екатеринбурга' : 'Статусы заказа в интернет-магазине на английском'}
                                onChange={event => setPrompt(event.target.value)} />
                        </Control>
                        <fieldset disabled={pending}>
                            <Control label="Максимум значений (1–100)">
                                <NumberInput value={limit} min={1} max={100} step={1} onChange={setLimit} />
                            </Control>
                        </fieldset>
                        <p className="builder-hint">
                            {mode === 'web'
                                ? 'Запрос получат Tavily и DeepSeek. В список попадут значения из найденных фрагментов.'
                                : 'DeepSeek предложит значения без поиска в интернете.'}
                        </p>
                        {error && <p className="builder-form-error" role="alert">{error}</p>}
                        <div className="builder-dialog__actions">
                            <button type="button" className="builder-button" onClick={onClose}>Отмена</button>
                            <button className="builder-button builder-button--primary" disabled={!canSubmit || pending}>
                                {pending ? 'Подбираем…' : mode === 'web' ? 'Найти' : 'Сгенерировать'}
                            </button>
                        </div>
                    </form>
                ) : (
                    <>
                        <div className="enum-picker__toolbar">
                            <button className="builder-button" disabled={pending}
                                onClick={() => { setRows(null); setError(''); }}>Изменить запрос</button>
                            <button className="builder-button" disabled={pending} onClick={run}>
                                <ArrowRepeat /> {pending ? 'Подбираем…' : 'Повторить'}
                            </button>
                        </div>
                        <p className="enum-picker__prompt">{prompt}</p>
                        <fieldset disabled={pending}>
                            <input type="search" placeholder="Поиск по значениям" aria-label="Поиск по значениям"
                                value={filter} onChange={event => setFilter(event.target.value)} />
                            <label className="enum-picker__check">
                                <input type="checkbox" checked={allChecked} disabled={!filtered.length}
                                    onChange={() => setRows(rows.map((row, i) => visible(row, i) ? { ...row, checked: !allChecked } : row))} />
                                {filter ? 'Выбрать найденные' : 'Выбрать все'} ({filtered.length})
                            </label>
                            <div className="enum-picker__list">
                                {rows.map((row, index) => visible(row, index) && (
                                    <div key={index} className="enum-picker__row">
                                        <input type="checkbox" aria-label={`Выбрать ${row.value}`} checked={row.checked}
                                            onChange={() => update(row, { checked: !row.checked })} />
                                        <input ref={index === 0 ? firstValue : undefined}
                                            aria-label={`Значение ${index + 1}`} value={row.value}
                                            onFocus={() => setEditing(index)} onBlur={() => setEditing(null)}
                                            onChange={event => update(row, { value: event.target.value })} />
                                        {row.sourceUrl && row.value.trim() === row.original &&
                                            <SourceLink sourceUrl={row.sourceUrl} />}
                                    </div>
                                ))}
                                {!filtered.length && <p className="builder-hint">Нет совпадений</p>}
                            </div>
                            <button className="builder-button" onClick={() => {
                                flushSync(() => {
                                    setFilter('');
                                    setRows([{ value: '', original: '', checked: true, sourceUrl: null }, ...rows]);
                                });
                                firstValue.current?.focus();
                            }}>+ Добавить значение</button>
                            {current.size > 0 && (
                                <div className="enum-picker__switch" role="group" aria-label="Как применить значения">
                                    <button aria-pressed={!replace} onClick={() => setReplace(false)}>Дополнить</button>
                                    <button aria-pressed={replace} onClick={() => setReplace(true)}>Заменить</button>
                                </div>
                            )}
                            <p role="status">Итого {next.size} · Добавится {added}</p>
                            {removed.length > 0 && (
                                <details className="enum-picker__removed">
                                    <summary>Будут удалены ({removed.length})</summary>
                                    {removed.map(value => <div key={value}>{value}</div>)}
                                </details>
                            )}
                        </fieldset>
                        {error && <p className="builder-form-error" role="alert">{error}</p>}
                        <div className="builder-dialog__actions">
                            <button className="builder-button" onClick={onClose}>Отмена</button>
                            <button className="builder-button builder-button--primary" onClick={apply}
                                disabled={pending || !selected.length}>Применить ({selected.length})</button>
                        </div>
                    </>
                )}
            </div>
        </BuilderDialog>
    );
}
