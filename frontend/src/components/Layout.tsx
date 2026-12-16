import { rememberedSchool, rememberSchool, schoolWelcomePath, tenantSlugFromHostname } from "../lib/tenant-url";
import { useEffect, useMemo, useRef, useState } from "react";
import { Link, NavLink, Navigate, Outlet, useLocation, useNavigate } from "react-router-dom";
import type { CSSProperties, KeyboardEvent as ReactKeyboardEvent } from "react";
import type { Role } from "../lib/api";
import { useAuth } from "../lib/useAuth";
import { defaultSchoolPalette, productBrand } from "../lib/brand";

type AppLink = { to: string; label: string; mark: string; roles: Role[]; group: string };

const links: AppLink[] = [
  { to: "/overview", label: "Overview", mark: "◫", roles: ["Admin", "Teacher", "Parent"], group: "Workspace" },
  { to: "/students", label: "Students", mark: "◉", roles: ["Admin", "Teacher", "Parent"], group: "People" },
  { to: "/teachers", label: "Teachers", mark: "◇", roles: ["Admin"], group: "People" },
  { to: "/attendance", label: "Attendance", mark: "✓", roles: ["Admin", "Teacher"], group: "People" },
  { to: "/timetable", label: "Timetable", mark: "▤", roles: ["Admin", "Teacher", "Parent"], group: "Learning" },
  { to: "/academics", label: "Academics", mark: "▦", roles: ["Admin"], group: "Learning" },
  { to: "/assessments", label: "Assessments", mark: "▤", roles: ["Admin", "Teacher"], group: "Learning" },
  { to: "/records", label: "Fees & grades", mark: "₹", roles: ["Admin", "Teacher", "Parent"], group: "Learning & finance" },
];

const quickActions = [
  { label: "Take attendance", detail: "Open today’s class roster", to: "/attendance", roles: ["Teacher"] as Role[] },
  { label: "View attendance", detail: "Review class attendance", to: "/attendance", roles: ["Admin"] as Role[] },
  { label: "Find a student", detail: "Search student records", to: "/students", roles: ["Admin", "Teacher", "Parent"] as Role[] },
  { label: "Review assessments", detail: "Enter marks or publish results", to: "/assessments", roles: ["Admin", "Teacher"] as Role[] },
  { label: "Review fees & grades", detail: "Open student records", to: "/records", roles: ["Admin", "Teacher", "Parent"] as Role[] },
  { label: "Manage timetable", detail: "Open academic setup", to: "/academics", roles: ["Admin"] as Role[] },
  { label: "View timetable", detail: "Open your weekly schedule", to: "/timetable", roles: ["Teacher"] as Role[] },
];

function routeLabel(pathname: string) {
  if (pathname.startsWith("/students/")) return "Student profile";
  if (pathname.startsWith("/report-cards/")) return "Report card";
  return links.find((link) => pathname.startsWith(link.to))?.label
    ?? links.find((link) => link.to === pathname)?.label
    ?? "Overview";
}

export function RequireAuth() {
  const { session, ready } = useAuth();
  const location = useLocation();
  if (!ready) return <div className="auth-loading"><span className="auth-spinner" />Checking your session…</div>;
  if (!session || session.isPlatformAdmin) return <Navigate to={schoolWelcomePath(tenantSlugFromHostname(window.location.hostname, location.search) ?? rememberedSchool())} replace />;
  if (location.pathname === "/teachers" && session.role !== "Admin") return <Navigate to="/overview" replace />;
  if (location.pathname === "/academics" && session.role !== "Admin") return <Navigate to={session.role === "Teacher" ? "/timetable" : "/overview"} replace />;
  if (location.pathname === "/assessments" && !["Admin", "Teacher"].includes(session.role)) return <Navigate to="/overview" replace />;
  return <Outlet />;
}

export function Layout() {
  const { session, logout } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();
  const [collapsed, setCollapsed] = useState(false);
  const [theme, setTheme] = useState<"light" | "dark">("light");
  const [commandOpen, setCommandOpen] = useState(false);
  const [quickOpen, setQuickOpen] = useState(false);
  const [query, setQuery] = useState("");
  const [highlighted, setHighlighted] = useState(0);
  const commandInput = useRef<HTMLInputElement>(null);
  const drawerClose = useRef<HTMLButtonElement>(null);
  const trigger = useRef<HTMLButtonElement>(null);
  const hadOverlay = useRef(false);

  useEffect(() => {
    function onKeyDown(event: KeyboardEvent) {
      if ((event.metaKey || event.ctrlKey) && event.key.toLowerCase() === "k") {
        event.preventDefault();
        setCommandOpen(true);
        setQuickOpen(false);
      }
      if (event.key === "Escape") {
        setCommandOpen(false);
        setQuickOpen(false);
      }
    }
    window.addEventListener("keydown", onKeyDown);
    return () => window.removeEventListener("keydown", onKeyDown);
  }, []);

  useEffect(() => {
    if (commandOpen) {
      setQuery("");
      setHighlighted(0);
      window.setTimeout(() => commandInput.current?.focus(), 0);
    } else if (quickOpen) {
      window.setTimeout(() => drawerClose.current?.focus(), 0);
    } else if (!quickOpen && hadOverlay.current) {
      trigger.current?.focus({ preventScroll: true });
    }
    hadOverlay.current = commandOpen || quickOpen;
  }, [commandOpen, quickOpen]);

  const visibleLinks = useMemo(() => links.filter((link) => session && link.roles.includes(session.role)), [session]);
  const filteredCommands = useMemo(() => visibleLinks.filter((link) =>
    `${link.label} ${link.group}`.toLowerCase().includes(query.trim().toLowerCase()),
  ), [query, visibleLinks]);
  const schoolSlug = session?.school?.slug;
  useEffect(() => {
    if (schoolSlug) rememberSchool(schoolSlug);
  }, [schoolSlug]);

  const initials = session?.fullName.split(" ").map((part) => part[0]).slice(0, 2).join("") ?? "";

  if (!session || session.isPlatformAdmin) return <Navigate to={schoolWelcomePath(tenantSlugFromHostname(window.location.hostname, location.search) ?? rememberedSchool())} replace />;

  const school = session.school;
  const brandStyle = {
    "--school-primary": school?.primaryColor ?? defaultSchoolPalette.primary,
    "--school-accent": school?.accentColor ?? defaultSchoolPalette.accent,
  } as CSSProperties;
  const roleLinks = quickActions.filter((item) => item.roles.includes(session.role));

  function go(to: string) {
    setCommandOpen(false);
    setQuickOpen(false);
    navigate(to);
  }

  function onCommandKeyDown(event: ReactKeyboardEvent<HTMLInputElement>) {
    if (event.key === "ArrowDown") {
      event.preventDefault();
      setHighlighted((index) => filteredCommands.length === 0 ? 0 : Math.min(index + 1, filteredCommands.length - 1));
    } else if (event.key === "ArrowUp") {
      event.preventDefault();
      setHighlighted((index) => Math.max(index - 1, 0));
    } else if (event.key === "Enter" && filteredCommands[highlighted]) {
      event.preventDefault();
      go(filteredCommands[highlighted].to);
    }
  }

  function keepFocusInDialog(event: ReactKeyboardEvent<HTMLElement>) {
    if (event.key !== "Tab") return;
    const focusable = Array.from(event.currentTarget.querySelectorAll<HTMLElement>(
      'button:not(:disabled), input:not(:disabled), a[href], [tabindex]:not([tabindex="-1"])',
    ));
    if (focusable.length === 0) return;
    const first = focusable[0];
    const last = focusable[focusable.length - 1];
    if (event.shiftKey && document.activeElement === first) {
      event.preventDefault();
      last.focus();
    } else if (!event.shiftKey && document.activeElement === last) {
      event.preventDefault();
      first.focus();
    }
  }

  const groups = [...new Set(visibleLinks.map((link) => link.group))];

  return (
    <div className={`app-shell ${school ? "school-theme" : ""} ${collapsed ? "app-shell-collapsed" : ""}`} style={brandStyle} data-theme={theme}>
      <aside className="app-sidebar" aria-label="School workspace">
        <div className="sidebar-brand-row">
          <Link className="app-brand" to={"/overview"} aria-label={`${school?.name ?? productBrand.name} home`}>
            <span className="app-brand-mark">{school?.logoUrl ? <img src={school.logoUrl} alt="" /> : "S"}</span>
            <span className="app-brand-name">{school?.name ?? productBrand.name}</span>
          </Link>
          <button className="sidebar-collapse" type="button" aria-label={collapsed ? "Expand navigation" : "Collapse navigation"} aria-expanded={!collapsed} onClick={() => setCollapsed((value) => !value)}>
            <span aria-hidden="true">{collapsed ? "›" : "‹"}</span>
          </button>
        </div>
        <div className="sidebar-context">
          <span className="school-seal" style={{ backgroundColor: school?.primaryColor, color: school?.accentColor }}>
            {school?.logoUrl ? <img src={school.logoUrl} alt="" /> : (school?.name?.slice(0, 1) ?? "S")}
          </span>
          <span className="sidebar-context-copy"><strong>{session.isPlatformAdmin ? "Platform workspace" : school?.name ?? "School workspace"}</strong><small>{session.isPlatformAdmin ? "Multi-school operations" : school?.academicYear ?? "School workspace"}</small></span>
        </div>
        <nav className="app-nav" aria-label="Main navigation">
          {groups.map((group) => (
            <div className="nav-group" key={group}>
              <div className="sidebar-caption">{group}</div>
              {visibleLinks.filter((link) => link.group === group).map((link) => (
                <NavLink key={link.to} to={link.to} end={link.to === "/overview"} title={collapsed ? link.label : undefined}
                  className={({ isActive }) => `app-nav-link ${isActive ? "app-nav-link-active" : ""}`}>
                  <span className="nav-mark" aria-hidden="true">{link.mark}</span>
                  <span className="nav-link-label">{link.label}</span>
                </NavLink>
              ))}
            </div>
          ))}
        </nav>
        <div className="sidebar-spacer" />
        <button className="sidebar-help" type="button" onClick={() => setQuickOpen(true)} aria-label="Open quick actions">
          <span className="help-mark" aria-hidden="true">?</span><span className="help-copy"><strong>Need a hand?</strong><small>Open quick actions</small></span><span className="help-arrow" aria-hidden="true">↗</span>
        </button>
        <div className="sidebar-profile">
          <span className="user-avatar">{initials}</span>
          <span className="sidebar-profile-copy"><strong>{session.fullName}</strong><small>{session.isPlatformAdmin ? "Super Admin" : session.role}</small></span>
          <button className="profile-menu" type="button" aria-label="Sign out" onClick={() => { logout(); navigate(schoolWelcomePath(school?.slug)); }}>↪</button>
        </div>
      </aside>

      <div className="app-workspace">
        <header className="app-topbar">
          <div className="topbar-leading">
            {school?.logoUrl && <img className="topbar-school-logo" src={school.logoUrl} alt={`${school.name} logo`} />}
            <div className="topbar-page"><span>{session.isPlatformAdmin ? "Platform" : "School workspace"}</span><b aria-hidden="true">/</b><strong>{routeLabel(location.pathname)}</strong></div>
          </div>
          <div className="topbar-actions">
            <button className="command-trigger" type="button" onClick={() => setCommandOpen(true)} aria-label="Open command search">
              <span className="command-search-icon" aria-hidden="true">⌕</span><span className="command-trigger-copy">Search students, classes, actions…</span><kbd><span>⌘</span><span>K</span></kbd>
            </button>
            <button className="topbar-icon-button" type="button" onClick={() => setTheme((value) => value === "light" ? "dark" : "light")} aria-label={`Switch to ${theme === "light" ? "dark" : "light"} mode`} aria-pressed={theme === "dark"} title="Toggle appearance">{theme === "light" ? "◐" : "☼"}</button>
            <button className="topbar-notifications" type="button" aria-label="Notifications"><span aria-hidden="true">♧</span><i /></button>
            <button ref={trigger} className="quick-action-trigger" type="button" onClick={() => { setQuickOpen((value) => !value); setCommandOpen(false); }} aria-expanded={quickOpen} aria-controls="quick-actions-drawer"><span aria-hidden="true">＋</span><span>Quick actions</span></button>
            <span className="topbar-avatar" aria-label={`${session.fullName}, ${session.role}`}>{initials}</span>
          </div>
        </header>
        <main className="app-main">
          <div key={location.pathname} className="route-enter">
            <Outlet />
          </div>
        </main>
      </div>

      {commandOpen ? (
        <div className="overlay-backdrop command-backdrop" role="presentation" onMouseDown={(event) => { if (event.target === event.currentTarget) setCommandOpen(false); }}>
          <section className="command-dialog" role="dialog" aria-modal="true" aria-labelledby="command-title" onKeyDown={keepFocusInDialog}>
            <h2 id="command-title" className="sr-only">Search school workspace</h2>
            <div className="command-input-row"><span aria-hidden="true">⌕</span><input ref={commandInput} value={query} onChange={(event) => { setQuery(event.target.value); setHighlighted(0); }} onKeyDown={onCommandKeyDown} placeholder="Search a module or action…" aria-label="Search a module or action" /><kbd>ESC</kbd></div>
            <div className="command-section-label">{query ? "MATCHING DESTINATIONS" : "GO TO"}</div>
            <div className="command-results" role="listbox" aria-label="Destinations">
              {filteredCommands.map((item, index) => (
                <button key={item.to} type="button" role="option" aria-selected={highlighted === index} className={`command-result ${highlighted === index ? "command-result-active" : ""}`} onMouseEnter={() => setHighlighted(index)} onClick={() => go(item.to)}>
                  <span className="command-result-icon" aria-hidden="true">{item.mark}</span><span className="command-result-copy"><strong>{item.label}</strong><small>{item.group}</small></span><span className="command-result-enter" aria-hidden="true">↵</span>
                </button>
              ))}
              {filteredCommands.length === 0 ? <p className="command-empty">No workspace destination matches “{query}”.</p> : null}
            </div>
            <div className="command-footer"><span><kbd>↑</kbd><kbd>↓</kbd> Navigate</span><span><kbd>↵</kbd> Open</span><span><kbd>ESC</kbd> Close</span></div>
          </section>
        </div>
      ) : null}

      {quickOpen ? (
        <div className="overlay-backdrop drawer-backdrop" role="presentation" onMouseDown={(event) => { if (event.target === event.currentTarget) setQuickOpen(false); }}>
          <aside id="quick-actions-drawer" className="quick-drawer" role="dialog" aria-modal="true" aria-labelledby="quick-title" onKeyDown={keepFocusInDialog}>
            <div className="drawer-heading"><div><span className="page-eyebrow">WORKSPACE SHORTCUTS</span><h2 id="quick-title">Quick actions</h2><p>Jump straight to a common school task.</p></div><button ref={drawerClose} type="button" className="drawer-close" onClick={() => setQuickOpen(false)} aria-label="Close quick actions">×</button></div>
            <div className="quick-drawer-list">{roleLinks.map((item) => (
              <button key={item.to} className="quick-drawer-item" type="button" onClick={() => go(item.to)}><span className="quick-drawer-icon" aria-hidden="true">{visibleLinks.find((link) => link.to === item.to)?.mark ?? "↗"}</span><span><strong>{item.label}</strong><small>{item.detail}</small></span><span className="quick-drawer-arrow" aria-hidden="true">→</span></button>
            ))}</div>
            <div className="drawer-hint"><kbd>⌘</kbd><kbd>K</kbd><span>Search every workspace module</span></div>
          </aside>
        </div>
      ) : null}
    </div>
  );
}
