import { useEffect, useState, type FormEvent } from "react";
import { Link } from "react-router-dom";
import { Badge, Button, Card, Field, Notice, inputClass } from "../components/ui";
import { api, day, errorMessage, money, type ClassItem, type Page, type StudentDetail, type UserItem } from "../lib/api";
import { useAuth } from "../lib/useAuth";

export function StudentPage({ id }: { id: number }) {
  const { session } = useAuth();
  const [detail, setDetail] = useState<StudentDetail | null>(null);
  const [error, setError] = useState("");

  useEffect(() => {
    const controller = new AbortController();
    api<StudentDetail>(`/api/students/${id}`, { signal: controller.signal })
      .then(setDetail)
      .catch((caught) => {
        if (!controller.signal.aborted) setError(errorMessage(caught, "Could not load this student. Please try again."));
      });
    return () => controller.abort();
  }, [id]);

  if (error) return <Notice>{error}</Notice>;
  if (!detail) return <p className="text-sm text-stone-500">Loading…</p>;

  return (
    <div className="page-stack">
      <div className="page-heading">
        <Link className="back-link" to="/students">
          Back to students
        </Link>
        <span className="page-eyebrow">STUDENT PROFILE</span>
        <h1>{detail.student.fullName}</h1>
        <p className="profile-meta">
          {detail.student.className} · Roll {detail.student.rollNumber} · Parent {detail.student.parentName}
        </p>
        <Link className="back-link" to={`/report-cards/${detail.student.id}`}>View grades →</Link>
      </div>
      {session?.role === "Admin" ? <EditStudent detail={detail} onSaved={setDetail} /> : null}
      <Card title="Student information">
        <div className="grid gap-3 sm:grid-cols-2">
          <p className="text-sm"><strong>Date of birth</strong><br />{detail.dateOfBirth || "Not recorded"}</p>
          <p className="text-sm"><strong>Medical notes</strong><br />{detail.medicalNotes || "No notes recorded"}</p>
        </div>
        {detail.siblings?.length ? <div className="mt-4"><strong className="text-sm">Siblings</strong><div className="mt-2 grid gap-2">
          {detail.siblings.map((sibling) => <Link className="record-row text-sm text-emerald-800" key={sibling.id} to={`/students/${sibling.id}`}>{sibling.fullName} · {sibling.rollNumber} · {sibling.className}</Link>)}
        </div></div> : null}
      </Card>
      <div className="record-grid">
        <RecordList title="Attendance" rows={detail.attendance.map((row) => ({ key: `${row.date}-${row.periodNumber}`, label: `${day(row.date)}${row.periodNumber ? ` · Period ${row.periodNumber}` : " · Full day"}`, value: row.status }))} />
        <RecordList
          title="Fees"
          rows={detail.fees.map((fee) => ({ key: String(fee.id), label: `${fee.description} · ${money(fee.amount)}`, value: fee.status }))}
        />
        <RecordList
          title="Grades"
          rows={detail.grades.map((grade) => ({ key: String(grade.id), label: `${grade.subject} · ${grade.term}`, value: String(grade.score) }))}
        />
      </div>
    </div>
  );
}

function RecordList({ title, rows }: { title: string; rows: { key: string; label: string; value: string }[] }) {
  return (
    <Card title={title}>
      <div className="grid gap-2">
        {rows.length === 0 ? <p className="text-sm text-stone-500">Nothing recorded yet.</p> : null}
        {rows.map((row) => (
          <div key={row.key} className="record-row flex items-center justify-between gap-2 text-sm">
            <span>{row.label}</span>
            {title === "Grades" ? <span className="font-medium">{row.value}</span> : <Badge value={row.value} />}
          </div>
        ))}
      </div>
    </Card>
  );
}

function EditStudent({ detail, onSaved }: { detail: StudentDetail; onSaved: (value: StudentDetail) => void }) {
  const [name, setName] = useState(detail.student.fullName);
  const [roll, setRoll] = useState(detail.student.rollNumber);
  const [dateOfBirth, setDateOfBirth] = useState(detail.dateOfBirth ?? "");
  const [medicalNotes, setMedicalNotes] = useState(detail.medicalNotes ?? "");
  const [classId, setClassId] = useState(detail.student.classId);
  const [classes, setClasses] = useState<ClassItem[] | null>(null);
  const [parent, setParent] = useState({ id: detail.student.parentId, fullName: detail.student.parentName });
  const [parentSearch, setParentSearch] = useState("");
  const [parentMatches, setParentMatches] = useState<UserItem[]>([]);
  const [parentStatus, setParentStatus] = useState("");
  const [busy, setBusy] = useState(false);
  const [saved, setSaved] = useState("");
  const [error, setError] = useState("");

  useEffect(() => {
    const controller = new AbortController();
    void api<ClassItem[]>("/api/classes", { signal: controller.signal })
      .then(setClasses)
      .catch((caught) => {
        if (!controller.signal.aborted) setError(errorMessage(caught, "Could not load classes and sections."));
      });
    return () => controller.abort();
  }, []);

  useEffect(() => {
    if (!parentSearch.trim()) return;
    const controller = new AbortController();
    const params = new URLSearchParams({ role: "Parent", q: parentSearch.trim(), pageSize: "25" });
    void api<Page<UserItem>>(`/api/users?${params}`, { signal: controller.signal })
      .then(({ items, total }) => {
        setParentMatches(items);
        setParentStatus(total > items.length ? "Refine your search to see more matches." : items.length ? "" : "No parent accounts match.");
      })
      .catch((caught) => {
        if (!controller.signal.aborted) setParentStatus(errorMessage(caught, "Could not search parent accounts."));
      });
    return () => controller.abort();
  }, [parentSearch]);

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    if (busy) return;
    setBusy(true);
    setSaved("");
    setError("");
    try {
      await api(`/api/students/${detail.student.id}`, {
        method: "PUT",
        body: JSON.stringify({
          fullName: name,
          rollNumber: roll,
          classId,
          parentId: parent.id,
          dateOfBirth: dateOfBirth || null,
          medicalNotes,
        }),
      });
      const next = await api<StudentDetail>(`/api/students/${detail.student.id}`);
      onSaved(next);
      setSaved("Student information saved.");
    } catch (caught) {
      setError(errorMessage(caught, "Could not save the student changes. Please try again."));
    } finally {
      setBusy(false);
    }
  }

  return (
    <Card title="Edit student">
      <form className="grid gap-3 sm:grid-cols-2" onSubmit={onSubmit}>
        <Field label="Name">
          <input className={inputClass} required maxLength={120} disabled={busy} value={name} onChange={(event) => setName(event.target.value)} />
        </Field>
        <Field label="Roll number">
          <input className={inputClass} required maxLength={20} disabled={busy} value={roll} onChange={(event) => setRoll(event.target.value)} />
        </Field>
        <Field label="Class and section">
          <select className={inputClass} value={classId} disabled={busy || !classes} onChange={(event) => setClassId(Number(event.target.value))}>
            {!classes && <option value={classId}>{detail.student.className}</option>}
            {classes?.map((item) => <option key={item.id} value={item.id}>{item.name} · Section {item.section}</option>)}
          </select>
        </Field>
        <Field label="Date of birth"><input className={inputClass} type="date" disabled={busy} value={dateOfBirth} onChange={(event) => setDateOfBirth(event.target.value)} /></Field>
        <div className="grid gap-2">
          <p className="text-sm">Linked parent: <strong>{parent.fullName}</strong></p>
          <Field label="Find a different parent">
            <input className={inputClass} type="search" disabled={busy} value={parentSearch} placeholder="Name or email" onChange={(event) => {
              setParentSearch(event.target.value);
              setParentMatches([]);
              setParentStatus("");
            }} />
          </Field>
          {parentStatus && <p role="status" className="text-sm">{parentStatus}</p>}
          {parentMatches.map((item) => <Button key={item.id} type="button" kind="ghost" disabled={busy} onClick={() => {
            setParent(item);
            setParentSearch("");
            setParentMatches([]);
            setParentStatus("");
          }}>{item.fullName} · {item.email}</Button>)}
        </div>
        <Field label="Medical notes"><textarea className={inputClass} rows={3} maxLength={2000} disabled={busy} value={medicalNotes} onChange={(event) => setMedicalNotes(event.target.value)} /></Field>
        <div className="sm:col-span-2"><Button type="submit" disabled={busy}>{busy ? "Saving…" : "Save student information"}</Button></div>
        {saved && <p role="status" className="success-notice">{saved}</p>}
        {error && <Notice>{error}</Notice>}
      </form>
    </Card>
  );
}
