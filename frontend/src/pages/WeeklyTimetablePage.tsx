import { useEffect, useId, useState } from "react";
import { Link } from "react-router-dom";
import { Card, Field, Notice, inputClass } from "../components/ui";
import { api, errorMessage, type ClassItem, type Dashboard, type TimetableSlot } from "../lib/api";
import { useAuth } from "../lib/useAuth";
import "./weekly-timetable.css";

const weekdays = ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"] as const;

export function WeeklyTimetablePage() {
  const role = useAuth().session?.role;
  return (
    <div className="page-stack">
      <header className="page-heading">
        <h1>Weekly timetable</h1>
        <p>{role === "Admin" ? "Expand a class to view its Monday–Saturday timetable." :
          role === "Teacher" ? "Your teaching periods from Monday to Saturday." :
          "View your student’s Monday–Saturday class timetable."}</p>
      </header>
      {role === "Admin" ? <ClassTimetables /> :
        role === "Teacher" ? <Card title="My teaching schedule"><Schedule showClass /></Card> :
        <FamilyTimetable />}
    </div>
  );
}

function ClassTimetables() {
  const [classes, setClasses] = useState<ClassItem[] | null>(null);
  const [expanded, setExpanded] = useState<number | null>(null);
  const [error, setError] = useState("");
  const id = useId();

  useEffect(() => {
    const controller = new AbortController();
    const order = new Intl.Collator(undefined, { numeric: true });
    void api<ClassItem[]>("/api/classes", { signal: controller.signal })
      .then((items) => setClasses(items.sort((a, b) => order.compare(a.name, b.name) || order.compare(a.section, b.section))))
      .catch((caught) => {
        if (!controller.signal.aborted) setError(errorMessage(caught, "Could not load classes."));
      });
    return () => controller.abort();
  }, []);

  if (error) return <Notice>{error}</Notice>;
  if (!classes) return <p role="status">Loading classes…</p>;
  if (!classes.length) return <Card><p className="empty-state">No classes have been created yet.</p></Card>;

  return <div className="weekly-class-list">
    {classes.map((item) => {
      const open = expanded === item.id;
      const panelId = `${id}-class-${item.id}`;
      return <Card key={item.id} className="weekly-class-card">
        <h2>
          <button className="weekly-class-toggle" type="button" aria-expanded={open} aria-controls={panelId} onClick={() => setExpanded(open ? null : item.id)}>
            <strong>{item.name} · Section {item.section}</strong>
            <span aria-hidden="true">{open ? "−" : "+"}</span>
          </button>
        </h2>
        <div id={panelId} hidden={!open} className="weekly-class-panel">
          {open && <>
            <Link className="back-link" to={`/academics?classId=${item.id}`}>Manage periods →</Link>
            <Schedule classId={item.id} />
          </>}
        </div>
      </Card>;
    })}
  </div>;
}

function FamilyTimetable() {
  const [children, setChildren] = useState<Dashboard["children"] | null>(null);
  const [studentId, setStudentId] = useState("");
  const [error, setError] = useState("");

  useEffect(() => {
    const controller = new AbortController();
    void api<Dashboard>("/api/dashboard", { signal: controller.signal })
      .then((data) => setChildren(data.children))
      .catch((caught) => {
        if (!controller.signal.aborted) setError(errorMessage(caught, "Could not load linked students."));
      });
    return () => controller.abort();
  }, []);

  if (error) return <Notice>{error}</Notice>;
  if (!children) return <p role="status">Loading students…</p>;
  const student = children.find((item) => String(item.id) === studentId) ?? children[0];
  if (!student) return <Card><p className="empty-state">No linked students.</p></Card>;

  return <Card title={`${student.fullName} · ${student.className}`}>
    {children.length > 1 && <div className="weekly-student-filter">
      <Field label="Student"><select className={inputClass} value={student.id} onChange={(event) => setStudentId(event.target.value)}>
        {children.map((item) => <option key={item.id} value={item.id}>{item.fullName} · {item.className}</option>)}
      </select></Field>
    </div>}
    <Schedule key={student.classId} classId={student.classId} />
  </Card>;
}

function Schedule({ classId, showClass = false }: { classId?: number; showClass?: boolean }) {
  const [slots, setSlots] = useState<TimetableSlot[] | null>(null);
  const [error, setError] = useState("");

  useEffect(() => {
    const controller = new AbortController();
    const query = classId ? `?classId=${classId}` : "";
    void api<TimetableSlot[]>(`/api/timetable${query}`, { signal: controller.signal })
      .then(setSlots)
      .catch((caught) => {
        if (!controller.signal.aborted) setError(errorMessage(caught, "Could not load the weekly timetable."));
      });
    return () => controller.abort();
  }, [classId]);

  if (error) return <Notice>{error}</Notice>;
  if (!slots) return <p role="status">Loading timetable…</p>;

  const cells = new Map(slots.map((slot) => [`${slot.dayOfWeek}:${slot.periodNumber}`, slot]));
  const lastPeriod = Math.max(1, ...slots.filter((slot) => weekdays.some((day) => day === slot.dayOfWeek)).map((slot) => slot.periodNumber));

  return <div className="weekly-timetable-scroll" tabIndex={0} aria-label="Scrollable weekly timetable">
    <table className="weekly-timetable-grid">
      <caption className="sr-only">Monday to Saturday timetable</caption>
      <thead><tr><th scope="col">Period</th>{weekdays.map((day) => <th key={day} scope="col">{day}</th>)}</tr></thead>
      <tbody>
        {Array.from({ length: lastPeriod }, (_, index) => index + 1).map((period) => (
          <tr key={period}>
            <th scope="row">{period}</th>
            {weekdays.map((day) => {
              const slot = cells.get(`${day}:${period}`);
              return <td key={day}>
                {slot ? <div className="weekly-period">
                  <time>{slot.startsAt.slice(0, 5)}–{slot.endsAt.slice(0, 5)}</time>
                  <strong>{slot.subject}</strong>
                  <span>{showClass ? `${slot.className}-${slot.section}` : slot.teacherName}</span>
                  {slot.room && <span>{slot.room}</span>}
                </div> : <span className="weekly-empty">—<span className="sr-only"> No period scheduled</span></span>}
              </td>;
            })}
          </tr>
        ))}
      </tbody>
    </table>
  </div>;
}
