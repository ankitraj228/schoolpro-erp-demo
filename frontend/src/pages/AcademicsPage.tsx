import { useEffect, useState, type FormEvent } from "react";
import { Link, useSearchParams } from "react-router-dom";
import { Button, Card, Field, Notice, inputClass } from "../components/ui";
import { api, errorMessage, type AcademicYear, type Campus, type ClassItem, type Page, type TimetableSlot, type UserItem } from "../lib/api";
import { useAuth } from "../lib/useAuth";

const days = [
  { value: 1, label: "Monday" }, { value: 2, label: "Tuesday" }, { value: 3, label: "Wednesday" },
  { value: 4, label: "Thursday" }, { value: 5, label: "Friday" }, { value: 6, label: "Saturday" }, { value: 0, label: "Sunday" },
];

export function AcademicsPage() {
  const { session } = useAuth();
  const isAdmin = session?.role === "Admin";
  const [campuses, setCampuses] = useState<Campus[]>([]);
  const [years, setYears] = useState<AcademicYear[]>([]);
  const [classes, setClasses] = useState<ClassItem[]>([]);
  const [teachers, setTeachers] = useState<UserItem[]>([]);
  const [slots, setSlots] = useState<TimetableSlot[]>([]);
  const [params] = useSearchParams();
  const [classId, setClassId] = useState(params.get("classId") ?? "");
  const [day, setDay] = useState(() => days.some((item) => item.value === Number(params.get("day"))) ? Number(params.get("day")) : 1);
  const [campusName, setCampusName] = useState("");
  const [campusCode, setCampusCode] = useState("");
  const startYear = new Date().getFullYear();
  const [yearName, setYearName] = useState(`${startYear}–${startYear + 1}`);
  const [startsOn, setStartsOn] = useState(`${startYear}-06-01`);
  const [endsOn, setEndsOn] = useState(`${startYear + 1}-05-31`);
  const [teacherId, setTeacherId] = useState("");
  const [subject, setSubject] = useState("");
  const [room, setRoom] = useState("");
  const [periodNumber, setPeriodNumber] = useState("1");
  const [slotStartsAt, setSlotStartsAt] = useState("09:00");
  const [slotEndsAt, setSlotEndsAt] = useState("09:45");
  const [error, setError] = useState("");
  const [saved, setSaved] = useState("");

  async function loadSetup() {
    const requests: [Promise<ClassItem[]>, Promise<Campus[]>, Promise<AcademicYear[]>] = [
      api<ClassItem[]>("/api/classes"),
      api<Campus[]>("/api/academics/campuses"),
      api<AcademicYear[]>("/api/academics/years"),
    ];
    const [nextClasses, nextCampuses, nextYears] = await Promise.all(requests);
    setClasses(nextClasses);
    setCampuses(nextCampuses);
    setYears(nextYears);
    setClassId((current) => nextClasses.some((item) => String(item.id) === current) ? current : String(nextClasses[0]?.id ?? ""));
    if (isAdmin) {
      const result = await api<Page<UserItem>>("/api/users?role=Teacher&pageSize=25");
      setTeachers(result.items);
      setTeacherId((current) => current || String(result.items[0]?.id ?? ""));
    }
  }

  useEffect(() => {
    loadSetup().catch((caught) => setError(errorMessage(caught, "Could not load the academic workspace.")));
  }, [isAdmin]);

  useEffect(() => {
    if (!classId) return;
    api<TimetableSlot[]>(`/api/timetable?classId=${classId}&day=${day}`)
      .then(setSlots)
      .catch((caught) => setError(errorMessage(caught, "Could not load the timetable.")));
  }, [classId, day]);

  async function createCampus(event: FormEvent) {
    event.preventDefault();
    setError(""); setSaved("");
    try {
      await api("/api/academics/campuses", { method: "POST", body: JSON.stringify({ name: campusName, code: campusCode }) });
      setCampusName(""); setCampusCode("");
      await loadSetup(); setSaved("Campus created.");
    } catch (caught) { setError(errorMessage(caught, "Could not create the campus.")); }
  }

  async function createYear(event: FormEvent) {
    event.preventDefault();
    setError(""); setSaved("");
    try {
      await api("/api/academics/years", { method: "POST", body: JSON.stringify({ name: yearName, startsOn, endsOn, isCurrent: true }) });
      await loadSetup(); setSaved("Academic year created and made current.");
    } catch (caught) { setError(errorMessage(caught, "Could not create the academic year.")); }
  }

  async function createSlot(event: FormEvent) {
    event.preventDefault();
    if (!classId || !teacherId) { setError("Create a class and assign a teacher before adding timetable periods."); return; }
    setError(""); setSaved("");
    try {
      await api("/api/timetable", { method: "POST", body: JSON.stringify({
        classId: Number(classId), teacherId: Number(teacherId), dayOfWeek: day,
        periodNumber: Number(periodNumber), subject, room: room || null,
        startsAt: slotStartsAt, endsAt: slotEndsAt,
      }) });
      setSubject(""); setRoom("");
      setSlots(await api<TimetableSlot[]>(`/api/timetable?classId=${classId}&day=${day}`));
      setSaved("Timetable period saved.");
    } catch (caught) { setError(errorMessage(caught, "Could not save this timetable period.")); }
  }

  async function deleteSlot(id: number) {
    setError(""); setSaved("");
    try {
      await api(`/api/timetable/${id}`, { method: "DELETE" });
      setSlots((current) => current.filter((item) => item.id !== id));
      setSaved("Timetable period removed.");
    } catch (caught) { setError(errorMessage(caught, "Could not remove this timetable period.")); }
  }

  return (
    <div className="page-stack">
      <header className="page-heading">
        <span className="page-eyebrow">PHASE 1 · ACADEMIC SETUP</span>
        <h1>Academics</h1>
        <p>Organize campuses and academic years, then build a conflict-checked class timetable.</p>
      </header>
      {error ? <Notice>{error}</Notice> : null}
      {saved ? <p className="success-notice"><span>✓</span>{saved}</p> : null}

      {isAdmin ? (
        <div className="grid gap-4 lg:grid-cols-2">
          <Card title="Academic year" action={<span className="app-badge rounded bg-stone-100 px-2 py-1 text-xs">{years.find((item) => item.isCurrent)?.name ?? "Not set"}</span>}>
            <form className="grid gap-3" onSubmit={createYear}>
              <Field label="Year name"><input className={inputClass} value={yearName} onChange={(event) => setYearName(event.target.value)} required maxLength={24} /></Field>
              <div className="grid gap-3 sm:grid-cols-2">
                <Field label="Starts on"><input className={inputClass} type="date" value={startsOn} onChange={(event) => setStartsOn(event.target.value)} required /></Field>
                <Field label="Ends on"><input className={inputClass} type="date" value={endsOn} onChange={(event) => setEndsOn(event.target.value)} required /></Field>
              </div>
              <Button type="submit">Create and set current</Button>
            </form>
            {years.length ? <div className="mt-4 grid gap-2">{years.map((year) => (
              <div key={year.id} className="record-row flex items-center justify-between gap-3 text-sm">
                <span>{year.name} · {year.startsOn} to {year.endsOn}</span>
                {year.isCurrent ? <strong>Current</strong> : <Button kind="ghost" onClick={async () => {
                  try { await api(`/api/academics/years/${year.id}/current`, { method: "PUT" }); await loadSetup(); }
                  catch (caught) { setError(errorMessage(caught, "Could not change the current academic year.")); }
                }}>Make current</Button>}
              </div>
            ))}</div> : null}
          </Card>

          <Card title="Campuses">
            <form className="grid gap-3 sm:grid-cols-[1fr_150px_auto] sm:items-end" onSubmit={createCampus}>
              <Field label="Campus name"><input className={inputClass} value={campusName} onChange={(event) => setCampusName(event.target.value)} required maxLength={100} placeholder="North Campus" /></Field>
              <Field label="Short code"><input className={inputClass} value={campusCode} onChange={(event) => setCampusCode(event.target.value)} required maxLength={24} placeholder="NORTH" /></Field>
              <Button type="submit">Add campus</Button>
            </form>
            <div className="mt-4 grid gap-2">
              {campuses.map((campus) => <div key={campus.id} className="record-row flex items-center justify-between text-sm"><strong>{campus.name}</strong><span>{campus.code}</span></div>)}
              {campuses.length === 0 ? <p className="text-sm text-stone-500">No campus is set up yet.</p> : null}
            </div>
          </Card>
        </div>
      ) : null}

      <div className="grid gap-3 sm:grid-cols-[1fr_190px]">
        <Field label="Class">
          <select className={inputClass} value={classId} onChange={(event) => setClassId(event.target.value)}>
            {classes.map((item) => <option key={item.id} value={item.id}>{item.name}-{item.section}</option>)}
          </select>
        </Field>
        <Field label="Weekday">
          <select className={inputClass} value={day} onChange={(event) => setDay(Number(event.target.value))}>
            {days.map((item) => <option key={item.value} value={item.value}>{item.label}</option>)}
          </select>
        </Field>
      </div>

      {isAdmin ? (
        <Card title="Add timetable period">
          <form className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4" onSubmit={createSlot}>
            <Field label="Subject"><input className={inputClass} value={subject} onChange={(event) => setSubject(event.target.value)} required maxLength={60} /></Field>
            <Field label="Teacher"><select className={inputClass} value={teacherId} onChange={(event) => setTeacherId(event.target.value)} required>
              {teachers.map((teacher) => <option key={teacher.id} value={teacher.id}>{teacher.fullName}</option>)}
            </select></Field>
            <Field label="Period number"><select className={inputClass} value={periodNumber} onChange={(event) => setPeriodNumber(event.target.value)}>{Array.from({ length: 16 }, (_, index) => index + 1).map((period) => <option key={period} value={period}>{period}</option>)}</select></Field>
            <Field label="Room (optional)"><input className={inputClass} value={room} onChange={(event) => setRoom(event.target.value)} maxLength={40} /></Field>
            <Field label="Starts at"><input className={inputClass} type="time" value={slotStartsAt} onChange={(event) => setSlotStartsAt(event.target.value)} required /></Field>
            <Field label="Ends at"><input className={inputClass} type="time" value={slotEndsAt} onChange={(event) => setSlotEndsAt(event.target.value)} required /></Field>
            <div className="flex items-end"><Button type="submit" disabled={!classId || teachers.length === 0}>Add period</Button></div>
          </form>
          {teachers.length === 0 ? <p className="mt-3 text-sm text-stone-500">Add a teacher account before creating timetable periods.</p> : null}
        </Card>
      ) : null}

      <Card title={`${days.find((item) => item.value === day)?.label ?? "Day"} timetable`} action={<Link className="back-link" to="/timetable">Weekly timetable →</Link>}>
        <div className="overflow-x-auto">
          <table className="roster-table w-full text-left text-sm">
            <thead><tr><th>Period</th><th>Time</th><th>Subject</th><th>Teacher</th><th>Room</th>{isAdmin ? <th /> : null}</tr></thead>
            <tbody>
              {slots.map((slot) => <tr key={slot.id}>
                <td>{slot.periodNumber}</td><td>{slot.startsAt}–{slot.endsAt}</td><td>{slot.subject}</td><td>{slot.teacherName}</td><td>{slot.room ?? "—"}</td>
                {isAdmin ? <td className="text-right"><Button kind="ghost" onClick={() => void deleteSlot(slot.id)}>Remove</Button></td> : null}
              </tr>)}
              {slots.length === 0 ? <tr><td colSpan={isAdmin ? 6 : 5}>No periods are scheduled for this class and day.</td></tr> : null}
            </tbody>
          </table>
        </div>
      </Card>
    </div>
  );
}
