import { useEffect, useState, type CSSProperties, type FormEvent } from "react";
import { Link, useLocation } from "react-router-dom";
import { Button, Notice, inputClass } from "../components/ui";
import { api, errorMessage, type SchoolBranding } from "../lib/api";
import { schoolWelcomePath, tenantSlugFromHostname } from "../lib/tenant-url";
import "./school-portal.css";

const roles = { Admin: "School Admin", Teacher: "Teacher", Parent: "Student / Parent" };

export function PasswordPage() {
  const { search, state } = useLocation();
  const hostname = window.location.hostname.toLowerCase();
  const slug = tenantSlugFromHostname(hostname, search);
  const params = new URLSearchParams(search);
  const invite = params.get("invite");
  const requestedRole = params.get("role");
  const [role, setRole] = useState(() => requestedRole && Object.hasOwn(roles, requestedRole) ? requestedRole : "Parent");
  const [school, setSchool] = useState<SchoolBranding>();
  const [email, setEmail] = useState(typeof state?.email === "string" ? state.email : "");
  const [requestId, setRequestId] = useState("");
  const [code, setCode] = useState("");
  const [grant, setGrant] = useState("");
  const [password, setPassword] = useState("");
  const [confirmation, setConfirmation] = useState("");
  const [canResend, setCanResend] = useState(true);
  const [busy, setBusy] = useState(false);
  const [complete, setComplete] = useState(false);
  const [error, setError] = useState("");

  useEffect(() => {
    const controller = new AbortController();
    const query = new URLSearchParams({ hostname });
    if (slug) query.set("slug", slug);
    void api<SchoolBranding>(`/api/auth/school?${query}`, { signal: controller.signal })
      .then(setSchool)
      .catch((caught) => {
        if (!controller.signal.aborted) setError(errorMessage(caught, "Could not load your school portal."));
      });
    return () => controller.abort();
  }, [hostname, slug]);

  useEffect(() => {
    if (canResend) return;
    const timer = window.setTimeout(() => setCanResend(true), 60_000);
    return () => window.clearTimeout(timer);
  }, [canResend]);

  async function handleRequest(operation: () => Promise<void>) {
    if (busy) return;
    setBusy(true);
    setError("");
    try {
      await operation();
    } catch (caught) {
      setError(errorMessage(caught, "Could not complete this request. Try again."));
    } finally {
      setBusy(false);
    }
  }

  async function sendCode() {
    if (!school || !canResend) return;
    await handleRequest(async () => {
      const result = await api<{ requestId: string }>("/api/auth/password/send", {
        method: "POST", body: JSON.stringify({ schoolId: school.id, invite, email: invite ? null : email, role }),
      });
      setRequestId(result.requestId);
      setCanResend(false);
      setCode("");
    });
  }

  async function next(event: FormEvent) {
    event.preventDefault();
    if (!school) return;
    if (!requestId) return sendCode();
    await handleRequest(async () => {
      if (!grant) {
        const result = await api<{ grant: string }>("/api/auth/password/verify", {
          method: "POST", body: JSON.stringify({ schoolId: school.id, requestId, code }),
        });
        setGrant(result.grant);
        setCode("");
      } else {
        if (password !== confirmation) {
          setError("The passwords do not match.");
          return;
        }
        await api("/api/auth/password/reset", {
          method: "POST", body: JSON.stringify({ schoolId: school.id, requestId, grant, password }),
        });
        setComplete(true);
        setPassword("");
        setConfirmation("");
        setGrant("");
      }
    });
  }

  const theme = {
    "--school-primary": school?.primaryColor ?? "#1d4ed8",
    "--school-accent": school?.accentColor ?? "#ffffff",
  } as CSSProperties;
  const welcome = schoolWelcomePath(school?.slug ?? slug ?? undefined);

  return <main className="school-portal school-theme" style={theme}>
    <section className="portal-visual" aria-label={school?.name ?? "SchoolPro"}>
      {school?.photoUrl && <img className="portal-photo" src={school.photoUrl} alt={`${school.name} campus`} />}
      <span className="portal-visual-name">{school?.name ?? "SchoolPro"}</span>
    </section>
    <section className="portal-panel">
      <div className="portal-content">
        <header className="portal-brand">
          <span className="portal-logo">{school?.logoUrl ? <img src={school.logoUrl} alt="" /> : "S"}</span>
          <span>{school?.name ?? "SchoolPro"}</span>
        </header>
        <h1>{complete ? "Password saved" : grant ? "Set your password" : "Verify your email"}</h1>
        {complete ? <p>Your password is ready. Return to your school portal to sign in.</p> :
          school ? <form className="portal-form" onSubmit={(event) => void next(event)}>
            {!requestId && !invite && <>
              <label>Role<select className={inputClass} value={role} onChange={(event) => setRole(event.target.value)} disabled={busy}>
                {Object.entries(roles).map(([value, name]) => <option key={value} value={value}>{name}</option>)}
              </select></label>
              <label>School account email<input className={inputClass} value={email} type="email" autoComplete="email" required maxLength={160} disabled={busy} onChange={(event) => setEmail(event.target.value)} /></label>
            </>}
            {!requestId && invite && <p>Send a verification code to the email address that received this invitation.</p>}
            {requestId && !grant && <>
              <p>If this request is valid, we sent a six-digit code to your registered email.</p>
              <label>Verification code<input className={inputClass} inputMode="numeric" autoComplete="one-time-code" pattern="[0-9]{6}" maxLength={6} value={code} required disabled={busy} onChange={(event) => setCode(event.target.value)} /></label>
              <Button type="button" kind="ghost" disabled={busy || !canResend} onClick={() => void sendCode()}>{canResend ? "Resend code" : "Resend available in one minute"}</Button>
            </>}
            {grant && <>
              <label>New password<input className={inputClass} type="password" autoComplete="new-password" value={password} minLength={12} maxLength={128} required disabled={busy} onChange={(event) => setPassword(event.target.value)} /></label>
              <label>Confirm password<input className={inputClass} type="password" autoComplete="new-password" value={confirmation} minLength={12} maxLength={128} required disabled={busy} onChange={(event) => setConfirmation(event.target.value)} /></label>
              <Button type="button" kind="ghost" disabled={busy || !canResend} onClick={() => { setGrant(""); setRequestId(""); setError(""); }}>Request a new code</Button>
            </>}
            <Button type="submit" disabled={busy}>{busy ? "Please wait…" : grant ? "Save password" : requestId ? "Verify code" : "Send code"}</Button>
          </form> : !error && <p role="status">Loading your school…</p>}
        {error && <Notice>{error}</Notice>}
        <Link className="portal-back" to={welcome} replace={complete}>Return to school sign-in</Link>
      </div>
    </section>
  </main>;
}
