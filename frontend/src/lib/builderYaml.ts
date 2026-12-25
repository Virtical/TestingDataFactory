import {
    effectiveFieldType,
    newField,
    newId,
    newReference,
    normalizeFieldGenerator,
    type BuilderDocument,
    type BuilderField,
    type BuilderRule,
    type BuilderTable,
    type BuilderType,
} from './builderModel';
import { isRecord, readSpecification } from './specificationDocument';

type Properties = Record<string, unknown>;

function object(value: unknown, path: string): Properties {
    if (!isRecord(value)) throw new Error(`${path}: ожидается объект.`);
    return value;
}

function text(value: unknown, fallback = ''): string {
    if (value === undefined) return fallback;
    if (typeof value !== 'string') throw new Error('Текстовые параметры должны быть строками.');
    return value;
}

function number(value: unknown, fallback?: number): number | undefined {
    if (value === undefined) return fallback;
    if (typeof value !== 'number' || !Number.isFinite(value)) {
        throw new Error('Числовые параметры должны содержать конечные числа.');
    }
    return value;
}

function boolean(value: unknown, fallback = false): boolean {
    if (value === undefined) return fallback;
    if (typeof value !== 'boolean')
        throw new Error('Логические параметры принимают true или false.');
    return value;
}

function choice<T extends string>(value: unknown, options: readonly T[], fallback: T): T {
    if (value === undefined) return fallback;
    if (typeof value !== 'string' || !options.includes(value as T)) {
        throw new Error(`Допустимые значения: ${options.join(', ')}.`);
    }
    return value as T;
}

function knownProperties(value: Properties, keys: string[], path: string) {
    const unknown = Object.keys(value).find(key => !keys.includes(key));
    if (unknown) {
        throw new Error(`${path}.${unknown}: этот параметр не поддерживается конструктором.`);
    }
}

function readField(name: string, value: unknown, previous?: BuilderField): BuilderField {
    const data = typeof value === 'string' ? { type: value } : object(value, `Поле ${name}`);
    knownProperties(
        data,
        [
            'type',
            'description',
            'primary',
            'unique',
            'pii',
            'null_rate',
            'min',
            'max',
            'precision',
            'scale',
            'generator',
            'locale',
            'derived',
            'distribution',
            'ref',
            'per_parent',
            'relationship',
            'integrity',
            'reference_description',
        ],
        `Поле ${name}`,
    );
    const distributionPath = `Распределение ${name}`;
    const distribution: Properties = typeof data.distribution === 'string'
        ? { type: data.distribution }
        : object(data.distribution ?? {}, distributionPath);
    knownProperties(distribution, ['type', 'mean', 'std', 'normal'], distributionPath);
    const normal = distribution.normal === undefined ? distribution : object(distribution.normal, distributionPath);
    knownProperties(normal, ['type', 'mean', 'std'], distributionPath);
    const sourceType = text(data.type, 'string');
    const temporal = ['date', 'datetime', 'time'].includes(sourceType);

    return normalizeFieldGenerator({
        ...newField(name),
        id: previous?.id ?? newId(),
        type: sourceType === 'integer' ? 'int' : sourceType,
        description: text(data.description, previous?.description),
        primary: boolean(data.primary),
        unique: boolean(data.unique),
        pii: boolean(data.pii),
        nullRate: (number(data.null_rate, 0) ?? 0) * 100,
        min: temporal ? undefined : number(data.min),
        max: temporal ? undefined : number(data.max),
        temporalMin: temporal && data.min !== undefined ? text(data.min) : undefined,
        temporalMax: temporal && data.max !== undefined ? text(data.max) : undefined,
        precision: number(data.precision, previous?.precision ?? 12) ?? 12,
        scale: number(data.scale, 2) ?? 2,
        generator: data.ref === undefined ? text(data.generator) : '',
        locale: text(data.locale),
        derived: data.derived !== undefined,
        expression: text(data.derived),
        distribution: distribution.normal === undefined
            ? choice(distribution.type, ['', 'uniform', 'normal', 'lognormal'], '')
            : 'normal',
        mean: number(normal.mean, 0) ?? 0,
        std: number(normal.std, 1) ?? 1,
    });
}

function readType(name: string, value: unknown, previous?: BuilderType): BuilderType {
    const data = object(value, `Тип ${name}`);
    knownProperties(data, ['type', 'enum', 'values', 'description'], `Тип ${name}`);
    if (data.enum !== undefined && (data.type !== undefined || data.values !== undefined)) {
        throw new Error(`Тип ${name}: укажите одно определение типа.`);
    }
    const values = data.enum === undefined ? data.values : data.enum;
    if (
        values !== undefined &&
        (!Array.isArray(values) || !values.every(item =>
            typeof item === 'string' && !/[\r\n]/.test(item) && (data.enum === undefined || item.trim() === item)))
    ) {
        throw new Error(`Тип ${name}: нужны строки без переносов и пробелов по краям.`);
    }
    const base = text(data.type, 'string');
    return {
        id: previous?.id ?? newId(),
        name,
        base: values !== undefined ? 'enum' : base === 'integer' ? 'int' : base,
        values: Array.isArray(values) ? values : [],
        suggestion: values !== undefined ? previous?.suggestion : undefined,
        description: text(data.description, previous?.description),
    };
}

export function readBuilderYaml(
    content: string,
    previous: BuilderDocument,
): {
    document: BuilderDocument | null;
    error: string | null;
} {
    const parsed = readSpecification({ fileName: 'specification.yaml', content });
    if (!parsed.data) return { document: null, error: parsed.error };

    try {
        const data = parsed.data;
        knownProperties(
            data,
            ['name', 'spec_version', 'version', 'locale', 'seed', 'types', 'tables', 'generation'],
            'Спецификация',
        );
        const generation = object(data.generation ?? {}, 'generation');
        knownProperties(generation, ['seed', 'rows', 'output', 'mode'], 'generation');
        const rows = object(generation.rows ?? {}, 'generation.rows');
        const output = object(generation.output ?? {}, 'generation.output');
        knownProperties(output, ['sql', 'format', 'csv', 'json'], 'generation.output');
        if (Object.keys(output).length > 1) {
            throw new Error('generation.output: выберите один формат.');
        }
        const csv = object(output.csv ?? {}, 'generation.output.csv');
        const json = object(output.json ?? {}, 'generation.output.json');
        const sql = isRecord(output.sql) ? output.sql : {};
        knownProperties(csv, ['delimiter'], 'generation.output.csv');
        knownProperties(json, [], 'generation.output.json');
        knownProperties(sql, ['dialect', 'style'], 'generation.output.sql');
        const dialect = sql.dialect ?? output.sql;
        const outputFormat = output.csv !== undefined ? 'csv' : output.json !== undefined ? 'json'
            : dialect === 'postgresql' ? 'postgres' : dialect ?? output.format;
        const tableEntries = Object.entries(object(data.tables ?? {}, 'tables'));
        const rules: BuilderRule[] = [];

        const tables: BuilderTable[] = tableEntries.map(([name, value], index) => {
            const table = object(value, `Таблица ${name}`);
            knownProperties(
                table,
                ['description', 'locale', 'mode', 'seed', 'rows', 'fields', 'rules'],
                `Таблица ${name}`,
            );
            const existing = previous.tables.find(item => item.name === name);
            const id = existing?.id ?? newId();
            const fields = Object.entries(object(table.fields ?? {}, `Поля ${name}`));
            const tableRules = table.rules ?? [];
            if (!Array.isArray(tableRules)) throw new Error(`${name}.rules: ожидается список.`);
            tableRules.forEach((value, ruleIndex) => {
                const rule = typeof value === 'string' ? { expr: value } : object(value, 'Правило');
                knownProperties(rule, ['expr', 'message'], 'Правило');
                const existingRule = previous.rules.filter(item => item.tableId === id)[ruleIndex];
                rules.push({
                    id: existingRule?.id ?? newId(),
                    tableId: id,
                    expression: text(rule.expr),
                    message: text(rule.message),
                });
            });
            return {
                id,
                name,
                x: existing?.x ?? 60 + (index % 3) * 330,
                y: existing?.y ?? 50 + Math.floor(index / 3) * 300,
                rows: number(rows[name] ?? table.rows, 100) ?? 100,
                description: text(table.description, existing?.description),
                locale: text(table.locale),
                mode: choice(table.mode, ['unique', 'distribution'], existing?.mode ?? 'unique'),
                seed: number(table.seed, existing?.seed),
                fields: fields.map(([fieldName, field]) =>
                    readField(
                        fieldName,
                        field,
                        existing?.fields.find(item => item.name === fieldName),
                    ),
                ),
            };
        });

        tables.forEach((table, tableIndex) => {
            const data = object(tableEntries[tableIndex][1], table.name);
            const fields = object(data.fields ?? {}, `${table.name}.fields`);
            table.fields.forEach(field => {
                const value = fields[field.name];
                if (!isRecord(value) || value.ref === undefined) return;
                const reference = text(value.ref);
                const [tableName, fieldName] = reference.split('.');
                const targetTable = tables.find(item => item.name === tableName);
                const targetField = targetTable?.fields.find(item => item.name === fieldName);
                if (!targetTable || !targetField || reference.split('.').length !== 2) {
                    throw new Error(
                        `${table.name}.${field.name}: ссылка «${reference}» не найдена.`,
                    );
                }
                const range = object(value.per_parent ?? {}, 'per_parent');
                const integrity = object(value.integrity ?? {}, 'integrity');
                knownProperties(range, ['min', 'max'], 'per_parent');
                knownProperties(integrity, ['foreign_key', 'on_delete'], 'integrity');
                if (value.type === undefined) field.type = effectiveFieldType(targetField);
                field.reference = {
                    ...newReference(targetTable.id, targetField.id),
                    cardinality: choice(value.relationship, ['N:1', '1:1'], 'N:1'),
                    min: number(range.min, 1) ?? 1,
                    max: number(range.max, 1) ?? 1,
                    enforce: boolean(integrity.foreign_key, true),
                    restrict:
                        choice(integrity.on_delete, ['restrict', 'no_action'], 'restrict') ===
                        'restrict',
                    description: text(value.reference_description),
                };
            });
        });

        const types = Object.entries(object(data.types ?? {}, 'types')).map(([name, value]) =>
            readType(
                name,
                value,
                previous.types.find(item => item.name === name),
            ),
        );
        const sourceVersion = data.spec_version ?? data.version;
        const version =
            typeof sourceVersion === 'number'
                ? String(sourceVersion)
                : text(sourceVersion, previous.version);

        return {
            document: {
                ...previous,
                name: text(data.name, previous.name),
                version,
                locale: text(data.locale, previous.locale),
                seed: number(generation.seed ?? data.seed),
                generationMode: generation.mode === undefined
                    ? undefined
                    : choice(generation.mode, ['valid', 'edge_cases', 'anomalies'] as const, 'valid'),
                csvDelimiter: csv.delimiter === undefined ? undefined : text(csv.delimiter),
                sqlStyle: sql.style === undefined ? undefined : choice(sql.style, ['script', 'insert'] as const, 'script'),
                output: choice(
                    outputFormat,
                    ['postgres', 'mysql', 'sqlite', 'json', 'csv'],
                    previous.output,
                ),
                tables,
                types,
                rules,
            },
            error: null,
        };
    } catch (error) {
        return {
            document: null,
            error: error instanceof Error ? error.message : 'Проверьте структуру YAML.',
        };
    }
}
