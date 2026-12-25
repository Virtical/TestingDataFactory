import { useEffect, useState } from 'react';
import { useNavigate, Link, NavLink, useParams } from 'react-router-dom';
import { Box, ArrowBarRight, PlusLg } from 'react-bootstrap-icons';
import { listProjects, type ProjectSummary } from '../api/projects';
import type { ApiError } from '../api/request';
import { useAuth } from '../context/AuthContext';
import './Sidebar.css';

const updatedDate = new Intl.DateTimeFormat('ru-RU', { dateStyle: 'medium' });

function groupByUpdateDate(projects: ProjectSummary[]) {
    const today = new Date();
    today.setHours(0, 0, 0, 0);
    const weekStart = new Date(today);
    weekStart.setDate(today.getDate() - ((today.getDay() + 6) % 7));

    const groups: { label: string; projects: ProjectSummary[] }[] = [
        { label: 'Сегодня', projects: [] },
        { label: 'На этой неделе', projects: [] },
        { label: 'Ранее', projects: [] },
    ];
    for (const project of projects) {
        const updated = new Date(project.updatedAt);
        const group = updated >= today ? 0 : updated >= weekStart ? 1 : 2;
        groups[group].projects.push(project);
    }
    return groups.filter(group => group.projects.length > 0);
}

export function Sidebar() {
    const { user, logout } = useAuth();
    const navigate = useNavigate();
    const { id } = useParams();
    const [query, setQuery] = useState('');
    const [attempt, setAttempt] = useState(0);
    const [result, setResult] = useState<
        { attempt: number; projects: ProjectSummary[] } | { attempt: number; error: string } | null
    >(null);
    const current = result?.attempt === attempt ? result : null;
    const projects = current && 'projects' in current ? current.projects : [];
    const visibleProjects = projects.filter(project =>
        project.name.toLocaleLowerCase().includes(query.trim().toLocaleLowerCase()),
    );

    useEffect(() => {
        const controller = new AbortController();
        void listProjects(controller.signal).then(projects => {
            if (!controller.signal.aborted) setResult({ attempt, projects });
        }).catch((error: ApiError) => {
            if (!controller.signal.aborted) setResult({ attempt, error: error.message });
        });
        return () => controller.abort();
    }, [attempt, id]);

    const displayName = user ? `${user.firstName} ${user.lastName}` : 'Пользователь';
    const displayEmail = user ? user.email : '';
    const initial = user ? user.firstName[0] : '';

    const handleLogout = () => {
        navigate('/', { replace: true });
        void logout();
    };

    return (
        <aside className="sidebar">
            <div className="sidebar__logo">
                <Box size={28} aria-hidden="true" />
                <span className="sidebar__logo-text">DataForge</span>
            </div>

            <div className="sidebar__nav">
                <Link to="/dashboard" className="btn btn--primary sidebar__new-btn">
                    <PlusLg size={14} aria-hidden="true" /> Новый проект
                </Link>
                <div className="sidebar__search">
                    <input
                        type="search"
                        aria-label="Поиск проектов"
                        placeholder="Поиск"
                        value={query}
                        onChange={event => setQuery(event.target.value)}
                    />
                </div>
            </div>

            <nav className="sidebar__scroll-area" aria-label="Проекты">
                {!current ? (
                    <p className="sidebar__empty-text" role="status">Загружаем проекты…</p>
                ) : 'error' in current ? (
                    <div className="sidebar__empty-text">
                        <p role="alert">{current.error}</p>
                        <button className="btn btn--outline" onClick={() => setAttempt(value => value + 1)}>
                            Повторить
                        </button>
                    </div>
                ) : visibleProjects.length === 0 ? (
                    <p className="sidebar__empty-text" role="status">
                        {projects.length === 0 ? 'У вас пока нет проектов' : 'Проекты не найдены'}
                    </p>
                ) : (
                    groupByUpdateDate(visibleProjects).map(group => (
                        <section className="sidebar__project-group" key={group.label}>
                            <h2 className="sidebar__section-title">{group.label}</h2>
                            <ul className="sidebar__projects">
                                {group.projects.map(project => (
                                    <li key={project.id}>
                                        <NavLink className="sidebar__project" to={`/project/${project.id}${project.hasChat ? '/chat' : ''}`}>
                                            <span className="sidebar__project-name">{project.name}</span>
                                            <span className="sidebar__project-meta">
                                                Спецификация · <time dateTime={project.updatedAt}>
                                                    {updatedDate.format(new Date(project.updatedAt))}
                                                </time>
                                            </span>
                                        </NavLink>
                                    </li>
                                ))}
                            </ul>
                        </section>
                    ))
                )}
            </nav>

            <div className="sidebar__footer">
                <div className="sidebar__user">
                    <div className="sidebar__user-avatar">{initial}</div>
                    <div className="sidebar__user-info">
                        <span className="sidebar__user-name">{displayName}</span>
                        <span className="sidebar__user-email">{displayEmail}</span>
                    </div>
                    <button
                        type="button"
                        className="sidebar__logout"
                        onClick={handleLogout}
                        aria-label="Выйти"
                        title="Выйти"
                    >
                        <ArrowBarRight size={16} />
                    </button>
                </div>
            </div>
        </aside>
    );
}
