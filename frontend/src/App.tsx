import { useAuth } from "./lib/useAuth";
import { rememberedSchool, schoolWelcomePath, tenantSlugFromHostname } from "./lib/tenant-url";
import { Navigate, Route, BrowserRouter, Routes, useLocation, useParams } from "react-router-dom";
import { Layout, RequireAuth } from "./components/Layout";
import { AuthProvider } from "./lib/auth";
import { AttendancePage } from "./pages/AttendancePage";
import { DashboardPage } from "./pages/DashboardPage";
import { PasswordPage } from "./pages/PasswordPage";
import { LoginPage } from "./pages/LoginPage";
import { RecordsPage } from "./pages/RecordsPage";
import { StudentPage } from "./pages/StudentPage";
import { TeachersPage } from "./pages/TeachersPage";
import { StudentsPage } from "./pages/StudentsPage";
import { WeeklyTimetablePage } from "./pages/WeeklyTimetablePage";
import { AcademicsPage } from "./pages/AcademicsPage";
import { AssessmentsPage, ReportCardPage } from "./pages/AssessmentsPage";

function StudentRoute() {
  const { id } = useParams();
  const parsed = Number(id);
  if (!Number.isInteger(parsed)) return <Navigate to="/students" replace />;
  return <StudentPage key={parsed} id={parsed} />;
}

function ReportCardRoute() {
  const { studentId } = useParams();
  const parsed = Number(studentId);
  if (!Number.isInteger(parsed)) return <Navigate to="/students" replace />;
  return <ReportCardPage key={parsed} studentId={parsed} />;
}

function WorkspaceFallback() {
  const { session, ready } = useAuth();
  const { search } = useLocation();
  if (!ready) return <div role="status">Checking your session…</div>;
  if (session?.school) return <Navigate to="/overview" replace />;
  const slug = tenantSlugFromHostname(window.location.hostname, search) ?? rememberedSchool();
  return <Navigate to={schoolWelcomePath(slug)} replace />;
}

export default function App() {
  return (
    <AuthProvider>
      <BrowserRouter>
        <Routes>
          <Route path="/" element={<LoginPage />} />
          <Route path="/login/:role" element={<LoginPage />} />
          <Route path="/login" element={<LoginPage />} />
          <Route path="/password" element={<PasswordPage />} />
          <Route element={<RequireAuth />}>
            <Route element={<Layout />}>
              <Route path="overview" element={<DashboardPage />} />
              <Route path="students" element={<StudentsPage />} />
              <Route path="teachers" element={<TeachersPage />} />
              <Route path="students/:id" element={<StudentRoute />} />
              <Route path="attendance" element={<AttendancePage />} />
              <Route path="academics" element={<AcademicsPage />} />
              <Route path="timetable" element={<WeeklyTimetablePage />} />
              <Route path="assessments" element={<AssessmentsPage />} />
              <Route path="report-cards/:studentId" element={<ReportCardRoute />} />
              <Route path="records" element={<RecordsPage />} />
            </Route>
          </Route>
          <Route path="*" element={<WorkspaceFallback />} />
        </Routes>
      </BrowserRouter>
    </AuthProvider>
  );
}
