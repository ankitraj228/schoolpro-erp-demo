import { useEffect, useState } from "react";
import { Button, Card, Field, Notice, inputClass } from "../components/ui";
import { useAuth } from "../lib/useAuth";
import { api, errorMessage, today, type AttendanceStatus, type ClassItem, type RosterRow } from "../lib/api";

const statuses: AttendanceStatus[] = ["Present", "Absent", "Late"];

export function AttendancePage() {
  const canMark = useAuth().session?.role === "Teacher";
  const [classes, setClasses] = useState<ClassItem[]>([]);
  const [classId, setClassId] = useState("");
  const [date, setDate] = useState(today());
  const [periodNumber, setPeriodNumber] = useState(0);
  const [rows, setRows] = useState<RosterRow[]>([]);
  const [marks, setMarks] = useState<Record<number, AttendanceStatus>>({});
  const [error, setError] = useState("");
  const [saved, setSaved] = useState("");
  const [busy, setBusy] = useState(false);
  const [loadedKey, setLoadedKey] = useState("");
  const rosterKey = `${classId}:${date}:${periodNumber}`;
  const visibleRows = loadedKey === rosterKey ? rows : [];

  useEffect(() => {
    api<ClassItem[]>("/api/classes")
      .then((items) => {
        setClasses(items);
        if (items[0]) setClassId(String(items[0].id));
      })
      .catch((caught) => setError(errorMessage(caught, "Could not load classes. Please try again.")));
  }, []);

  useEffect(() => {
    if (!classId) return;
    const controller = new AbortController();
    api<RosterRow[]>(`/api/attendance?classId=${classId}&date=${date}&periodNumber=${periodNumber}`, { signal: controller.signal })
      .then((items) => {
        if (controller.signal.aborted) return;
        setLoadedKey(rosterKey);
        setError("");
        setRows(items);
        const next: Record<number, AttendanceStatus> = {};
        for (const row of items) {
          if (row.status === "Present" || row.status === "Absent" || row.status === "Late") next[row.studentId] = row.status;
        }
        setMarks(next);
        setSaved("");
      })
      .catch((caught) => {
        if (!controller.signal.aborted) setError(errorMessage(caught, "Could not load attendance. Please try again."));
      });
    return () => controller.abort();
  }, [classId, date, periodNumber, rosterKey]);

  const ready = visibleRows.length > 0 && visibleRows.every((row) => marks[row.studentId]);

  async function save() {
    if (!canMark || !ready || busy) return;
    setBusy(true);
    setError("");
    setSaved("");
    try {
      await api("/api/attendance", {
        method: "POST",
        body: JSON.stringify({
          date,
          classId: Number(classId),
          periodNumber,
          records: visibleRows.map((row) => ({ studentId: row.studentId, status: marks[row.studentId] })),
        }),
      });
      setSaved("Attendance saved.");
    } catch (caught) {
      setError(errorMessage(caught, "Could not save attendance. Please try again."));
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="page-stack">
      <div className="page-heading page-heading-row">
        <div><span className="page-eyebrow">DAILY CLASSROOM ROUTINE</span><h1>Attendance</h1>
        <p>{canMark ? "Mark attendance for your assigned class." : "Review attendance recorded by each class teacher."}</p></div>
        <span className="heading-count"><strong>{visibleRows.length}</strong><small>students</small></span>
      </div>
      <Card className="filter-card">
        <div className="grid gap-3 sm:grid-cols-3">
          <Field label="Class">
            <select className={inputClass} disabled={busy} value={classId} onChange={(event) => setClassId(event.target.value)}>
              {classes.map((item) => (
                <option key={item.id} value={item.id}>
                  {item.name}-{item.section}
                </option>
              ))}
            </select>
          </Field>
          <Field label="Date">
            <input className={inputClass} type="date" disabled={busy} value={date} onChange={(event) => { if (event.target.value) setDate(event.target.value); }} />
          </Field>
          <Field label="Attendance type">
            <select className={inputClass} disabled={busy} value={periodNumber} onChange={(event) => setPeriodNumber(Number(event.target.value))}>
              <option value={0}>Full day</option>
              {Array.from({ length: 16 }, (_, index) => index + 1).map((period) => (
                <option key={period} value={period}>Period {period}</option>
              ))}
            </select>
          </Field>
        </div>
      </Card>
      {error ? <Notice>{error}</Notice> : null}
      {saved ? <p className="success-notice"><span>✓</span>{saved}</p> : null}
      <Card
        title={periodNumber === 0 ? "Full-day roster" : `Period ${periodNumber} roster`}
        action={canMark && (
          <Button disabled={!ready || busy} onClick={save}>
            Submit
          </Button>
        )}
      >
        <div className="grid gap-3">
          {!classId ? <p className="text-sm text-stone-500">No class is assigned.</p>
            : loadedKey !== rosterKey && !error ? <p role="status">Loading roster…</p>
            : visibleRows.length === 0 && !error ? <p className="text-sm text-stone-500">No students in this class.</p> : null}
          {visibleRows.map((row) => (
            <div key={row.studentId} className="attendance-row flex flex-wrap items-center justify-between gap-2 border-b border-stone-100 pb-3">
              <div className="attendance-student">
                <span className="student-monogram" aria-hidden="true">{row.fullName.split(" ").map((part) => part[0]).slice(0, 2).join("")}</span>
                <div>
                <p className="font-medium">{row.fullName}</p>
                <p className="text-xs text-stone-500">{row.rollNumber}</p>
                </div>
              </div>
              {canMark ? <div className="attendance-choices flex gap-1" role="group" aria-label={`Attendance for ${row.fullName}`}>
                {statuses.map((status) => (
                  <button
                    key={status}
                    className={`attendance-choice rounded px-2 py-1 text-xs ${marks[row.studentId] === status ? `attendance-choice-${status.toLowerCase()}` : ""}`}
                    aria-pressed={marks[row.studentId] === status}
                    disabled={busy}
                    onClick={() => setMarks((current) => ({ ...current, [row.studentId]: status }))}
                  >
                    {status}
                  </button>
                ))}
              </div> : <span>{row.status ?? "Not recorded"}</span>}
            </div>
          ))}
        </div>
      </Card>
    </div>
  );
}
