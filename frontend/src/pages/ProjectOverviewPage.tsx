import { useMemo } from 'react';
import { Link } from 'react-router-dom';
import { Check2 } from 'react-bootstrap-icons';
import { DatasetGenerator } from '../components/DatasetGenerator';
import { useAuth } from '../context/AuthContext';
import type { SavedProject } from '../api/projects';
import { serializeSpecification } from '../lib/builderModel';
import { downloadFile } from '../lib/downloadFile';
import {
    createSpecificationFile, isRecord, readSpecification, specificationTables, specificationTitle,
    type SpecificationFile,
} from '../lib/specificationDocument';
import './ProjectOverviewPage.css';

export function ProjectOverviewPage({ project }: { project: SavedProject }) {
    const file = createSpecificationFile(project.name, project.yamlSource ?? serializeSpecification(project.builderDocument));
    return <DatasetOverview key={`${project.id}:${project.revision}`} projectId={project.id} file={file} />;
}

function DatasetOverview({ projectId, file }: { projectId: string; file: SpecificationFile }) {
    const { user } = useAuth();
    const parsed = useMemo(() => readSpecification(file), [file]);
    const data = parsed.data;
    const tables = specificationTables(data);
    const generation = isRecord(data?.generation) ? data.generation : {};
    const seed = generation.seed ?? data?.seed;
    const declaredVersion = data?.spec_version ?? data?.version;
    const version = typeof declaredVersion === 'number' || typeof declaredVersion === 'string' ? String(declaredVersion) : '1';
    const details = [
        'Таблиц: ' + tables.length,
        'полей: ' + tables.reduce((count, table) => count + table.fields.length, 0),
        ...(typeof seed === 'number' ? ['seed ' + seed] : []),
        ...(typeof data?.locale === 'string' ? ['локаль ' + data.locale] : []),
    ].join(' · ');

    return (
        <div className="layout__main layout--dataset">
            <header className="topbar">
                <h1 className="topbar__title saved-project__title">{specificationTitle(file, data)}</h1>
                <div className="stepper">
                    <div className="stepper__step stepper__step--done">
                        <span className="stepper__circle"><Check2 size={14} strokeWidth={1} /></span>
                        <span className="stepper__label">Спецификация</span>
                    </div>
                    <div className="stepper__line" />
                    <div className="stepper__step stepper__step--active">
                        <span className="stepper__circle">2</span>
                        <span className="stepper__label">Данные, SQL, валидация</span>
                    </div>
                </div>
                <div className="topbar__right">
                    <div className="topbar__avatar">{user?.firstName[0] ?? 'A'}</div>
                </div>
            </header>

            <main className="layout__content overview-content">
                <div className="overview-container">
                    <section className="spec-info-card" aria-label="Спецификация">
                        <div className="spec-info-card__header">
                            <div>
                                <h2 className="spec-info-card__title">Версия {version}</h2>
                                <p className="spec-info-card__details">{details}</p>
                            </div>
                            <div className="spec-info-card__actions">
                                <Link className="btn btn--outline" to={`/project/${projectId}/edit`}>
                                    Изменить спецификацию
                                </Link>
                                <button type="button" className="btn btn--outline" onClick={() => downloadFile(new Blob([file.content], {
                                    type: parsed.format === 'JSON' ? 'application/json' : 'application/yaml',
                                }), file.fileName)}>
                                    Скачать {parsed.format}
                                </button>
                            </div>
                        </div>
                        <div className="spec-info-card__tags">
                            {tables.map(table => (
                                <span className="tag" key={table.name}>
                                    {table.name}{table.rows !== null ? ' · ' + table.rows + ' строк' : ''}
                                </span>
                            ))}
                        </div>
                    </section>

                    <DatasetGenerator
                        projectId={projectId}
                        specification={file.content}
                        initialFormat={null}
                        version={version}
                        sourceError={parsed.error}
                        historyScope={user ? JSON.stringify([user.email, projectId]) : undefined}
                    />
                </div>
            </main>
        </div>
    );
}
