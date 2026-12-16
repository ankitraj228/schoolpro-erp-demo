import { useEffect, useState, type CSSProperties, type FormEvent } from "react";
import { Link, Navigate, useLocation, useNavigate, useParams } from "react-router-dom";
import { Button, Notice, inputClass } from "../components/ui";
import { api, ApiError, errorMessage, type SchoolBranding } from "../lib/api";
import { defaultSchoolPalette, productBrand } from "../lib/brand";
import { isLoopbackHost, rememberedSchool, rememberSchool, schoolWelcomePath, tenantSlugFromHostname, usesSchoolQuery } from "../lib/tenant-url";
import { useAuth } from "../lib/useAuth";
import { SchoolProLanding } from "./SchoolProLanding";
import "./school-portal.css";

const portals = [
  { path: "admin", role: "Admin", title: "School Admin", detail: "Manage your school workspace", icon: "admin" },
  { path: "teacher", role: "Teacher", title: "Teacher", detail: "Access classes, attendance, and assessments", icon: "teacher" },
  { path: "student-parent", role: "Parent", title: "Student / Parent", detail: "View school records with your family account", icon: "family" },
] as const;

const icons = {
  admin: "M12 22s7-3 7-10V5l-7-3-7 3v7c0 7 7 10 7 10Z M9 12l2 2 4-4",
  teacher: "M4 4h16v12H4z M12 16v5 M8 21h8 M8 8h8 M8 12h5",
  family: "m2 9 10-5 10 5-10 5-10-5Z M6 11v5c4 3 8 3 12 0v-5 M22 9v7",
};

export function LoginPage() {
  const { session, ready, login } = useAuth();
  const { pathname, search } = useLocation();
  const { role } = useParams();
  const hostname = window.location.hostname.toLowerCase();
  const slug = tenantSlugFromHostname(hostname, search);
  const [result, setResult] = useState<{ tenant: string; school?: SchoolBranding; error?: string; missing?: boolean }>();
  const tenant = slug ?? hostname;
  const isLocalLanding = pathname === "/" && isLoopbackHost(hostname) && !slug;
  const fallbackSchool = pathname !== "/" && usesSchoolQuery(hostname) && !slug
    ? session?.school?.slug ?? rememberedSchool()
    : undefined;

  useEffect(() => {
    if (fallbackSchool || isLocalLanding) return;
    const controller = new AbortController();
    const query = new URLSearchParams({ hostname });
    if (slug) query.set("slug", slug);
    void api<SchoolBranding>(`/api/auth/school?${query}`, { signal: controller.signal })
      .then((school) => {
        if (controller.signal.aborted) return;
        rememberSchool(school.slug);
        setResult({ tenant, school });
      })
      .catch((caught) => {
        if (controller.signal.aborted) return;
        setResult({
          tenant,
          missing: caught instanceof ApiError && caught.status === 404,
          error: errorMessage(caught, "Could not load the school workspace."),
        });
      });
    return () => controller.abort();
  }, [fallbackSchool, hostname, isLocalLanding, slug, tenant]);

  const current = result?.tenant === tenant ? result : undefined;
  const school = current?.school;
  const portal = portals.find((item) => item.path === role);
  const name = school?.name ?? productBrand.name;
  const style = {
    "--school-primary": school?.primaryColor ?? defaultSchoolPalette.primary,
    "--school-accent": school?.accentColor ?? defaultSchoolPalette.accent,
  } as CSSProperties;
  const welcomePath = schoolWelcomePath(school?.slug);
  const canContinue = session && ready && school && session.schoolId === school.id;

  if (isLocalLanding) return <SchoolProLanding />;
  if (fallbackSchool) {
    const query = new URL(schoolWelcomePath(fallbackSchool), window.location.origin).search;
    return <Navigate to={`${pathname}${query}`} replace />;
  }

  if (current?.missing) return <SchoolProLanding />;

  return (
    <main className="school-portal school-theme" style={style}>
      <section className="portal-visual" aria-label={name}>
        {school?.photoUrl && <img className="portal-photo" src={school.photoUrl} alt={`${school.name} campus`} />}
        <span className="portal-visual-name">{name}</span>
      </section>
      <section className="portal-panel">
        <div className="portal-content">
          <header className="portal-brand">
            <span className="portal-logo">{school?.logoUrl ? <img src={school.logoUrl} alt={`${school.name} logo`} /> : name.slice(0, 1)}</span>
            <span>{name}</span>
          </header>
          {!current ? (
            <p role="status">Loading school workspace…</p>
          ) : school && portal ? (
            <>
              <Link className="portal-back" to={welcomePath}>← Choose a different role</Link>
              <PortalForm key={`${school.id}:${portal.path}`} title={`${portal.title} sign-in`} onLogin={(email, password) => login(email, password, school.id, portal.role)} passwordPath={`/password${welcomePath.includes("?") ? welcomePath.slice(1) + "&" : "?"}role=${portal.role}`} />
            </>
          ) : school ? (
            <>
              <h1>Welcome to {school.name}</h1>
              <p>Choose your role to sign in.</p>
              <nav className="portal-choices" aria-label="Sign-in roles">
                {portals.map((item) => (
                  <Link key={item.path} className="portal-choice" to={`/login/${item.path}${new URL(welcomePath, window.location.origin).search}`}>
                    <span className="portal-choice-icon" aria-hidden="true"><svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.6" strokeLinecap="round" strokeLinejoin="round"><path d={icons[item.icon]} /></svg></span>
                    <span><strong>{item.title}</strong><small>{item.detail}</small></span>
                    <span className="portal-arrow" aria-hidden="true">→</span>
                  </Link>
                ))}
              </nav>
            </>
          ) : (
            <Notice>{current.error ?? "Open the portal using the link provided by your school."}</Notice>
          )}
          {canContinue && <Link className="portal-back" to="/overview">Continue to your workspace →</Link>}
        </div>
      </section>
    </main>
  );
}

function PortalForm({ title, onLogin, passwordPath }: { title: string; onLogin: (email: string, password: string) => Promise<unknown>; passwordPath: string }) {
  const navigate = useNavigate();
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(false);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const values = new FormData(event.currentTarget);
    setError("");
    setBusy(true);
    try {
      await onLogin(String(values.get("email")), String(values.get("password")));
      navigate("/overview", { replace: true });
    } catch (caught) {
      if (caught instanceof ApiError && caught.status === 409) {
        navigate(passwordPath, { state: { email: String(values.get("email")) } });
        return;
      }
      setError(errorMessage(caught, "Could not sign in. Please try again."));
    } finally {
      setBusy(false);
    }
  }

  return (
    <>
      <h1>{title}</h1>
      <form className="portal-form" onSubmit={submit}>
        <label>Email address<input className={inputClass} name="email" type="email" autoComplete="username" required /></label>
        <label>Password<input className={inputClass} name="password" type="password" autoComplete="current-password" required /></label>
        {error && <Notice>{error}</Notice>}
        <Button type="submit" disabled={busy}>{busy ? "Signing in…" : "Sign in"}</Button>
      </form>
      <Link className="portal-back" to={passwordPath}>Forgot password?</Link>
    </>
  );
}
