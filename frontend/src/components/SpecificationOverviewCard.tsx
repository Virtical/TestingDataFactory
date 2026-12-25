import { useId, type ReactNode } from 'react';

const plurals = new Intl.PluralRules('ru-RU');

function metric(count: number, labels: Record<'one' | 'few' | 'many', string>) {
    const category = plurals.select(count);
    const noun = category === 'one' || category === 'few' ? labels[category] : labels.many;
    return count + ' ' + noun;
}

export function SpecificationOverviewCard({
    version, seed, locale, tables, children,
}: {
    version: string;
    seed: unknown;
    locale: unknown;
    tables: { id?: string; name: string; rows: number | null; fields: readonly unknown[] }[];
    children: ReactNode;
}) {
    const titleId = useId();
    const displayVersion = version === '1.0' ? '1' : version;
    const fieldCount = tables.reduce((count, table) => count + table.fields.length, 0);
    const details = [
        metric(tables.length, { one: 'таблица', few: 'таблицы', many: 'таблиц' }),
        metric(fieldCount, { one: 'поле', few: 'поля', many: 'полей' }),
        ...(typeof seed === 'number' ? ['seed ' + seed] : []),
        ...(typeof locale === 'string' && locale ? ['локаль ' + locale] : []),
    ];

    return (
        <section className="spec-info-card" aria-labelledby={titleId}>
            <div className="spec-info-card__header">
                <div>
                    <p className="spec-info-card__label">Спецификация</p>
                    <h2 className="spec-info-card__title" id={titleId}>{displayVersion ? 'Версия ' + displayVersion : 'Спецификация'}</h2>
                    <p className="spec-info-card__details">{details.join(' · ')}</p>
                </div>
                <div className="spec-info-card__actions">{children}</div>
            </div>
            {tables.length > 0 && (
                <ul className="spec-info-card__tags" aria-label="Таблицы спецификации">
                    {tables.map(table => (
                        <li className="tag" key={table.id ?? table.name}>
                            {table.name || 'Без имени'}
                            {table.rows !== null && ' · ' + metric(table.rows, { one: 'строка', few: 'строки', many: 'строк' })}
                        </li>
                    ))}
                </ul>
            )}
        </section>
    );
}
