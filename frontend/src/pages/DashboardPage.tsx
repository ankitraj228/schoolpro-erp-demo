import { useEffect, useState } from "react";
import { Link } from "react-router-dom";
import { Card, Notice } from "../components/ui";
import { api, errorMessage, type Dashboard } from "../lib/api";
import { useAuth } from "../lib/useAuth";

const empty: Dashboard = { students: 0, classes: 0, pendingFees: 0, absentToday: 0, children: [] };

type Metric = { label: string; value: number; detail: string; mark: string; tone: "green" | "blue" | "amber" | "rose" };

function MetricCard({ metric }: { metric: Metric }) {
  return (
    <article className={`dashboard-metric dashboard-metric-${metric.tone}`}>
      <div className="dashboard-metric-top"><span>{metric.label}</span><i aria-hidden="true">{metric.mark}</i></div>
      <strong>{metric.value.toLocaleString()}</strong>
      <small>{metric.detail}</small>
    </article>
  );
}

function QuickLink({ to, icon, title, detail }: { to: string; icon: string; title: string; detail: string }) {
  return (
    <Link className="dashboard-shortcut" to={to}>
      <span className="dashboard-shortcut-icon" aria-hidden="true">{icon}</span>
      <span className="dashboard-shortcut-copy"><strong>{title}</strong><small>{detail}</small></span>
      <span className="dashboard-shortcut-arrow" aria-hidden="true">→</span>
    </Link>
  );
}

export function DashboardPage() {
  const { session } = useAuth();
  const [data, setData] = useState<Dashboard>(empty);
  const [error, setError] = useState("");
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    let active = true;
    api<Dashboard>("/api/dashboard")
      .then((result) => { if (active) setData(result); })
      .catch((caught) => { if (active) setError(errorMessage(caught, "Could not load the dashboard. Please refresh to try again.")); })
      .finally(() => { if (active) setLoading(false); });
    return () => { active = false; };
  }, []);

  const name = session?.fullName.split(" ")[0] ?? "there";
  const parent = session?.role === "Parent";
  const teacher = session?.role === "Teacher";
  const today = new Intl.DateTimeFormat(undefined, { weekday: "long", day: "numeric", month: "long" }).format(new Date());

  const metrics: Metric[] = parent
    ? [
        { label: "My children", value: data.children.length, detail: "Linked to your account", mark: "◉", tone: "green" },
        { label: "Learning groups", value: data.classes, detail: "Across your children", mark: "▦", tone: "blue" },
        { label: "Pending fee records", value: data.pendingFees, detail: "Needs your review", mark: "₹", tone: "amber" },
        { label: "Absences today", value: data.absentToday, detail: "For your children", mark: "✓", tone: "rose" },
      ]
    : teacher
      ? [
          { label: "My students", value: data.students, detail: "In your teaching groups", mark: "◉", tone: "green" },
          { label: "My classes", value: data.classes, detail: "Assigned learning groups", mark: "▦", tone: "blue" },
          { label: "Absences today", value: data.absentToday, detail: "Across your students", mark: "✓", tone: "rose" },
        ]
      : [
          { label: "Students", value: data.students, detail: "Across your school", mark: "◉", tone: "green" },
          { label: "Classes", value: data.classes, detail: "Learning groups", mark: "▦", tone: "blue" },
          { label: "Pending fee records", value: data.pendingFees, detail: "Awaiting follow-up", mark: "₹", tone: "amber" },
          { label: "Absences today", value: data.absentToday, detail: "Recorded for today", mark: "✓", tone: "rose" },
        ];

  return (
    <div className={`page-stack dashboard-page dashboard-page-${parent ? "parent" : teacher ? "teacher" : "admin"}`}>
      <header className="dashboard-welcome">
        <div>
          <span className="page-eyebrow">{today.toUpperCase()}</span>
          <h1>{parent ? `Welcome, ${name}` : teacher ? `Good morning, ${name}` : `Good morning, ${name}`}</h1>
          <p>{parent ? "A clear view of your children’s school day." : teacher ? "Your classroom workspace is ready for today." : "Here’s the operational pulse for your school."}</p>
        </div>
        {!parent && !teacher ? (
          <div className="dashboard-hero-actions"><Link className="dashboard-button dashboard-button-quiet" to="/students">Browse students</Link><Link className="dashboard-button dashboard-button-primary" to="/attendance">View attendance</Link></div>
        ) : null}
      </header>

      {error ? <Notice>{error}</Notice> : null}

      <section className={`dashboard-metrics dashboard-metrics-count-${metrics.length}`} aria-label="School summary">
        {metrics.map((metric) => <MetricCard key={metric.label} metric={metric} />)}
      </section>

      {parent ? (
        <div className="dashboard-content-grid dashboard-parent-grid">
          <Card title="Your children" action={<span className="dashboard-card-meta">{data.children.length} linked</span>}>
            {loading ? <p className="dashboard-muted">Loading your family workspace…</p> : data.children.length ? (
              <div className="dashboard-children">
                {data.children.map((child) => (
                  <article className="dashboard-child" key={child.id}>
                    <span className="dashboard-child-avatar" aria-hidden="true">{child.fullName.split(" ").map((part) => part[0]).slice(0, 2).join("")}</span>
                    <div className="dashboard-child-copy"><strong>{child.fullName}</strong><small>{child.className} · Roll {child.rollNumber}</small></div>
                    <Link className="dashboard-text-link" to={`/students/${child.id}`}>View profile <span aria-hidden="true">→</span></Link>
                    <Link className="dashboard-report-link" to={`/report-cards/${child.id}`}>Grades</Link>
                  </article>
                ))}
              </div>
            ) : <p className="dashboard-muted">No children are linked to this account yet. Contact your school office if this seems incorrect.</p>}
          </Card>
          <Card title="Family shortcuts">
            <div className="dashboard-shortcuts">
              <QuickLink to="/records" icon="₹" title="Fees & grades" detail="Review account and progress" />
              <QuickLink to="/students" icon="◉" title="Student profiles" detail="View school records" />
            </div>
          </Card>
        </div>
      ) : teacher ? (
        <div className="dashboard-content-grid dashboard-teacher-grid">
          <Card title="Your classroom" action={<span className="dashboard-card-meta">Today</span>}>
            <p className="dashboard-card-intro">Keep the daily essentials moving with one-click access to your class tools.</p>
            <div className="dashboard-shortcuts">
              <QuickLink to="/attendance" icon="✓" title="Take attendance" detail="Open the class roster and mark today" />
              <QuickLink to="/assessments" icon="▤" title="Grade work" detail="Enter marks or publish results" />
              <QuickLink to="/timetable" icon="▦" title="View timetable" detail="Check classes and periods" />
            </div>
          </Card>
          <Card title="At a glance">
            <div className="dashboard-focus-stat"><strong>{loading ? "—" : data.classes}</strong><span>classes assigned to you</span></div>
            <div className="dashboard-focus-stat"><strong>{loading ? "—" : data.absentToday}</strong><span>absences recorded today</span></div>
            <p className="dashboard-muted">Student totals reflect the classes available in your school workspace.</p>
          </Card>
        </div>
      ) : (
        <div className="dashboard-content-grid dashboard-admin-grid">
          <Card title="Needs your attention" action={<span className="dashboard-card-meta">Operational signals</span>}>
            <div className="dashboard-priorities">
              {data.absentToday > 0 ? (
                <Link to="/attendance" className="dashboard-priority">
                  <span className="dashboard-priority-mark dashboard-priority-rose" aria-hidden="true">✓</span>
                  <span><strong>{data.absentToday} absences recorded today</strong><small>Open attendance to review class records</small></span><b aria-hidden="true">→</b>
                </Link>
              ) : <div className="dashboard-priority dashboard-priority-clear"><span className="dashboard-priority-mark dashboard-priority-green" aria-hidden="true">✓</span><span><strong>No absences recorded today</strong><small>Attendance is clear in the current school view</small></span></div>}
              {data.pendingFees > 0 ? (
                <Link to="/records" className="dashboard-priority">
                  <span className="dashboard-priority-mark dashboard-priority-amber" aria-hidden="true">₹</span>
                  <span><strong>{data.pendingFees} pending fee records</strong><small>Review balances and payment status</small></span><b aria-hidden="true">→</b>
                </Link>
              ) : <div className="dashboard-priority dashboard-priority-clear"><span className="dashboard-priority-mark dashboard-priority-green" aria-hidden="true">₹</span><span><strong>No pending fee records</strong><small>There are no outstanding records in this view</small></span></div>}
            </div>
          </Card>
          <Card title="Workspace shortcuts">
            <div className="dashboard-shortcuts">
              <QuickLink to="/students" icon="◉" title="Student directory" detail="Find a student or update a record" />
              <QuickLink to="/academics" icon="▦" title="Academics & timetable" detail="Manage classes and the school day" />
              <QuickLink to="/assessments" icon="▤" title="Exams & grades" detail="Enter marks and publish results" />
              <QuickLink to="/records" icon="₹" title="Fees & grades" detail="Review finance and learning records" />
            </div>
          </Card>
        </div>
      )}

      <div className="dashboard-footnote"><span className="dashboard-live-dot" aria-hidden="true" /> Dashboard data is scoped to your role and school access.</div>
    </div>
  );
}
