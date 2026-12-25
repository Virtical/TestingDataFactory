import { SpecificationOverviewCard } from '../components/SpecificationOverviewCard';
import { Link, useLocation, useSearchParams } from 'react-router-dom';
import { DatasetGenerator } from '../components/DatasetGenerator';
import { useAuth } from '../context/AuthContext';
import type { SavedProject } from '../api/projects';
import { serializeSpecification } from '../lib/builderModel';
import { downloadFile } from '../lib/downloadFile';
import {
    createSpecificationFile, isRecord, isSpecificationFile, readSpecification, specificationTables,
} from '../lib/specificationDocument';
import './ProjectOverviewPage.css';

export function ProjectOverviewPage({ project }: { project: SavedProject }) {
    const { user } = useAuth();
    const [params] = useSearchParams();
    const { state } = useLocation();
    const fromChat = params.has('chat');
    const doc = project.builderDocument;
    const selectedFile = fromChat && isSpecificationFile(state) ? state : null;
    const file = selectedFile ?? createSpecificationFile(project.name, project.yamlSource ?? serializeSpecification(doc));
    const { data, error, format } = readSpecification(file);
    const generation = isRecord(data?.generation) ? data.generation : null;
    const output = isRecord(generation?.output) ? generation.output : null;
    const isSql = output ? Object.hasOwn(output, 'sql') : !data && doc.output !== 'csv' && doc.output !== 'json';
    const sourceVersion = data?.spec_version ?? data?.version;
    const version = typeof sourceVersion === 'string' || typeof sourceVersion === 'number' ? String(sourceVersion) : doc.version;
    const tables = selectedFile || project.yamlSource !== null ? specificationTables(data) : doc.tables;
    const seed = data ? generation?.seed ?? data.seed : doc.seed;
    const locale = data ? data.locale : doc.locale;

    return (
        <div className="layout__main layout--dataset">
            <header className="topbar">
                <h1 className="topbar__title saved-project__title">{project.name}</h1>
                <div className="topbar__right">
                    <div className="topbar__avatar">{user?.firstName[0] ?? ''}</div>
                </div>
            </header>

            <main className="layout__content overview-content overview-content--specification">
                <div className="overview-container">
                    <SpecificationOverviewCard version={version} seed={seed} locale={locale} tables={tables}>
                        <Link className="btn btn--outline" to={`/project/${project.id}/edit${fromChat ? '?chat' : ''}`}
                            state={fromChat ? state : null}>
                            Изменить спецификацию
                        </Link>
                        <button type="button" className="btn btn--outline" onClick={() => downloadFile(new Blob([file.content], {
                            type: format === 'JSON' ? 'application/json' : 'application/yaml',
                        }), file.fileName)}>
                            Скачать {format}
                        </button>
                    </SpecificationOverviewCard>

                    <DatasetGenerator
                        key={`${project.id}:${project.revision}`}
                        projectId={project.id}
                        specification={file.content}
                        initialFormat={isSql ? 'csv' : null}
                        sourceError={error}
                    />
                </div>
            </main>
        </div>
    );
}
