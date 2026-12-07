import { useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { useAuth } from '../context/AuthContext';
import { useProject } from '../hooks/useProject';
import { SavedProjectEditor } from './BuilderPage';
import { ProjectOverviewPage } from './ProjectOverviewPage';
import './ProjectOverviewPage.css';

export function SavedProjectPage({ edit = false }: { edit?: boolean }) {
    const { id = '' } = useParams();
    return <SavedProjectLoader key={id} id={id} edit={edit} />;
}

function SavedProjectLoader({ id, edit }: { id: string; edit: boolean }) {
    const { user } = useAuth();
    const [attempt, setAttempt] = useState(0);
    const current = useProject(id, attempt);
    if (current?.project) {
        return edit ? <SavedProjectEditor project={current.project} /> : <ProjectOverviewPage project={current.project} />;
    }

    const status = (
        <div className="project-load">
            {current ? (
                <>
                    <p role="alert">{current.error || 'Не удалось открыть проект.'}</p>
                    <button className="btn btn--outline" onClick={() => setAttempt(value => value + 1)}>
                        Повторить
                    </button>
                    {edit && <Link className="btn btn--primary" to="/dashboard">К проектам</Link>}
                </>
            ) : <p role="status">Открываем проект…</p>}
        </div>
    );

    if (edit) return <main className="page__content">{status}</main>;

    return (
        <div className="layout__main">
            <header className="topbar">
                <h1 className="topbar__title saved-project__title">Проект</h1>
                <div className="topbar__avatar">{user?.firstName[0]}</div>
            </header>
            <main className="layout__content overview-content">
                {status}
            </main>
        </div>
    );
}
