import { BrowserRouter, Routes, Route, Outlet } from 'react-router-dom';
import { AuthProvider } from './context/AuthContext';
import { ProtectedRoute, GuestRoute, RootRoute } from './components/ProtectedRoute';
import { LandingPage } from './pages/LandingPage';
import { HomePage } from './pages/HomePage';
import { ProjectChatPage } from './pages/ProjectChatPage';
import { RegisterPage } from './pages/RegisterPage';
import { LoginPage } from './pages/LoginPage';
import { NotFoundPage } from './pages/NotFoundPage';
import { BuilderPage } from './pages/BuilderPage';
import { SavedProjectPage } from './pages/SavedProjectPage';
import { Sidebar } from './components/Sidebar';

function ProjectsLayout() {
    return (
        <div className="layout layout--projects">
            <Sidebar />
            <Outlet />
        </div>
    );
}

function App() {
    return (
        <AuthProvider>
            <BrowserRouter useTransitions={false}>
                <Routes>
                    <Route element={<RootRoute />}>
                        <Route path="/" element={<LandingPage />} />
                    </Route>
                    <Route element={<ProtectedRoute />}>
                        <Route element={<ProjectsLayout />}>
                            <Route path="/dashboard" element={<HomePage />} />
                            <Route path="/project/:id" element={<SavedProjectPage />} />
                            <Route path="/project/:id/chat" element={<ProjectChatPage />} />
                        </Route>
                        <Route path="/builder" element={<BuilderPage />} />
                        <Route path="/builder/:id" element={<SavedProjectPage edit />} />
                        <Route path="/project/:id/edit" element={<SavedProjectPage edit />} />
                    </Route>
                    <Route element={<GuestRoute />}>
                        <Route path="/login" element={<LoginPage />} />
                        <Route path="/register" element={<RegisterPage />} />
                    </Route>
                    <Route path="*" element={<NotFoundPage />} />
                </Routes>
            </BrowserRouter>
        </AuthProvider>
    );
}

export default App
