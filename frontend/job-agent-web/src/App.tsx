import { Navigate, Route, Routes } from 'react-router-dom';
import { Layout } from './components/Layout';
import { AnalyticsPage } from './pages/AnalyticsPage';
import { AnswersPage } from './pages/AnswersPage';
import { ApplicationsPage } from './pages/ApplicationsPage';
import { ApplicationDetailPage } from './pages/ApplicationDetailPage';
import { ApplicationQueuePage } from './pages/ApplicationQueuePage';
import { CvsPage } from './pages/CvsPage';
import { DashboardPage } from './pages/DashboardPage';
import { MatchingOptimizationPage } from './pages/MatchingOptimizationPage';
import { JobDetailPage } from './pages/JobDetailPage';
import { JobsPage } from './pages/JobsPage';
import { ProfilePage } from './pages/ProfilePage';
import { ReviewQueuePage } from './pages/ReviewQueuePage';
import { SettingsPage } from './pages/SettingsPage';
import { SkillsPage } from './pages/SkillsPage';
import { TodayPage } from './pages/TodayPage';
import { SearchProfilesPage } from './pages/SearchProfilesPage';
import { TargetCompaniesPage } from './pages/TargetCompaniesPage';
import { ResponseInboxPage } from './pages/ResponseInboxPage';
import { LoginPage } from './pages/LoginPage';
import { MailboxPage } from './pages/MailboxPage';
import { OperationsPage } from './pages/OperationsPage';
import { UsersPage } from './pages/UsersPage';
import { useAuth } from './AuthContext';
import './App.css';

export default function App() {
  const { auth } = useAuth();
  return (
    <Routes>
      <Route path="login" element={<LoginPage />} />
      {!auth ? <Route path="*" element={<Navigate to="/login" replace />} /> : <>
      <Route element={<Layout />}>
        <Route index element={<TodayPage />} />
        <Route path="dashboard" element={<DashboardPage />} />
        <Route path="today" element={<TodayPage />} />
        <Route path="search-profiles" element={<SearchProfilesPage />} />
        <Route path="target-companies" element={<TargetCompaniesPage />} />
        <Route path="responses" element={<ResponseInboxPage />} />
        <Route path="matching" element={<MatchingOptimizationPage />} />
        <Route path="jobs" element={<JobsPage />} />
        <Route path="jobs/:id" element={<JobDetailPage />} />
        <Route path="applications" element={<ApplicationsPage />} />
        <Route path="applications/:id" element={<ApplicationDetailPage />} />
        <Route path="queue" element={<ApplicationQueuePage />} />
        <Route path="analytics" element={<AnalyticsPage />} />
        <Route path="review" element={<ReviewQueuePage />} />
        <Route path="profile" element={<ProfilePage />} />
        <Route path="skills" element={<SkillsPage />} />
        <Route path="cvs" element={<CvsPage />} />
        <Route path="answers" element={<AnswersPage />} />
        <Route path="settings" element={<SettingsPage />} />
        <Route path="mailbox" element={<MailboxPage />} />
        <Route path="operations" element={<OperationsPage />} />
        <Route path="users" element={<UsersPage />} />
        <Route path="*" element={<Navigate to="/" replace />} />
      </Route>
      </>}
    </Routes>
  );
}
