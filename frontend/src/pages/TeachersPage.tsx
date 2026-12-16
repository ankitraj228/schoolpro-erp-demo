import { useEffect, useState, type FormEvent } from "react";
import { Button, Card, Field, Notice, inputClass } from "../components/ui";
import { api, errorMessage, type ClassItem, type Page, type UserItem } from "../lib/api";

export function TeachersPage() {
  const [search, setSearch] = useState("");
  const [filter, setFilter] = useState("");
  const [page, setPage] = useState(1);
  const [directory, setDirectory] = useState<Page<UserItem> | null>(null);
  const [classes, setClasses] = useState<ClassItem[] | null>(null);
  const [selected, setSelected] = useState<UserItem | null>(null);
  const [error, setError] = useState("");
  const [refresh, setRefresh] = useState(0);

  useEffect(() => {
    const refreshDirectory = () => setRefresh((version) => version + 1);
    window.addEventListener("focus", refreshDirectory);
    return () => window.removeEventListener("focus", refreshDirectory);
  }, []);

  useEffect(() => {
    const controller = new AbortController();
    const query = new URLSearchParams({ role: "Teacher", q: filter, page: String(page) });
    void api<Page<UserItem>>(`/api/users?${query}`, { signal: controller.signal }).then(setDirectory).catch((caught) => {
      if (!controller.signal.aborted) setError(errorMessage(caught, "Could not load teachers."));
    });
    return () => controller.abort();
  }, [filter, page, refresh]);

  useEffect(() => {
    const controller = new AbortController();
    void api<ClassItem[]>("/api/classes", { signal: controller.signal }).then(setClasses).catch((caught) => {
      if (!controller.signal.aborted) setError(errorMessage(caught, "Could not load class assignments."));
    });
    return () => controller.abort();
  }, []);

  return <div className="page-stack">
    <header className="page-heading"><h1>Teachers</h1><p>Edit teacher profiles and class adviser assignments. Subject teaching periods are managed in Academics.</p></header>
    {error && <Notice>{error}</Notice>}
    <form className="page-toolbar" onSubmit={(event) => {
      event.preventDefault();
      setError("");
      setPage(1);
      setFilter(search.trim());
    }}>
      <input className={inputClass} type="search" aria-label="Search teachers" placeholder="Search by name or email" value={search} onChange={(event) => setSearch(event.target.value)} />
      <Button type="submit" kind="ghost">Search</Button>
    </form>
    <Card title="Teacher directory">
      <div className="overflow-x-auto">
        <table className="roster-table w-full text-left">
          <thead><tr><th>Teacher</th><th>Email</th><th>Subjects</th><th>Adviser for</th><th /></tr></thead>
          <tbody>
            {directory?.items.map((teacher) => <tr key={teacher.id}>
              <td>{teacher.fullName}</td><td>{teacher.email}</td>
              <td>{teacher.subjects?.join(", ") || "No scheduled subjects"}</td>
              <td>{classes?.filter((item) => item.teacherId === teacher.id).map((item) => `${item.name}-${item.section}`).join(", ") || (classes ? "Unassigned" : "Loading…")}</td>
              <td className="text-right"><Button type="button" kind="ghost" onClick={() => setSelected(teacher)}>Manage teacher</Button></td>
            </tr>)}
            {!directory?.items.length && <tr><td colSpan={5}>{directory ? "No teachers match this search." : "Loading teachers…"}</td></tr>}
          </tbody>
        </table>
      </div>
      {directory && directory.total > directory.pageSize && <div className="mt-3 flex items-center gap-3">
        <Button type="button" kind="ghost" disabled={page <= 1} onClick={() => setPage(page - 1)}>Previous</Button>
        <span>Page {directory.page}</span>
        <Button type="button" kind="ghost" disabled={page * directory.pageSize >= directory.total} onClick={() => setPage(page + 1)}>Next</Button>
      </div>}
    </Card>
    {selected && <TeacherEditor key={selected.id} teacher={selected} classes={classes ?? []} onSaved={(updated) => {
      setSelected(updated);
      setDirectory((current) => current && { ...current, items: current.items.map((item) => item.id === updated.id ? { ...updated, subjects: item.subjects } : item) });
      setClasses((current) => current?.map((item) => item.teacherId === updated.id ? { ...item, teacherName: updated.fullName } : item) ?? null);
    }} onAssigned={(updated) => setClasses((current) => current?.map((item) => item.id === updated.id ? updated : item) ?? null)} />}
  </div>;
}

function TeacherEditor({ teacher, classes, onSaved, onAssigned }: {
  teacher: UserItem;
  classes: ClassItem[];
  onSaved: (updated: UserItem) => void;
  onAssigned: (updated: ClassItem) => void;
}) {
  const [name, setName] = useState(teacher.fullName);
  const [email, setEmail] = useState(teacher.email);
  const [classId, setClassId] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [saved, setSaved] = useState("");
  const assigned = classes.find((item) => item.teacherId === teacher.id);
  const assignment = assigned ? undefined : classes.find((item) => String(item.id) === classId);

  async function saveProfile(event: FormEvent) {
    event.preventDefault();
    setBusy(true);
    setError("");
    setSaved("");
    try {
      const updated = await api<UserItem>(`/api/users/teachers/${teacher.id}`, {
        method: "PUT", body: JSON.stringify({ fullName: name, email }),
      });
      onSaved(updated);
      setName(updated.fullName);
      setEmail(updated.email);
      setSaved("Teacher profile saved.");
    } catch (caught) {
      setError(errorMessage(caught, "Could not update this teacher."));
    } finally {
      setBusy(false);
    }
  }

  async function assignClass(event: FormEvent) {
    event.preventDefault();
    if (!assignment) return;
    setBusy(true);
    setError("");
    setSaved("");
    try {
      const updated = await api<ClassItem>(`/api/classes/${assignment.id}/teacher`, {
        method: "PUT", body: JSON.stringify({ teacherId: teacher.id }),
      });
      onAssigned(updated);
      setClassId("");
      setSaved(`${updated.name}-${updated.section} assigned to ${updated.teacherName}.`);
    } catch (caught) {
      setError(errorMessage(caught, "Could not assign this class."));
    } finally {
      setBusy(false);
    }
  }

  return <>
    <Card title={`Manage ${teacher.fullName}`}>
      {error && <Notice>{error}</Notice>}
      {saved && <p className="success-notice" role="status">{saved}</p>}
      <form className="grid gap-3 sm:grid-cols-2" onSubmit={saveProfile}>
        <Field label="Full name"><input className={inputClass} required maxLength={120} disabled={busy} value={name} onChange={(event) => setName(event.target.value)} /></Field>
        <Field label="Sign-in email"><input className={inputClass} required type="email" maxLength={160} disabled={busy} value={email} onChange={(event) => setEmail(event.target.value)} /></Field>
        <div><Button type="submit" disabled={busy}>Save teacher profile</Button></div>
      </form>
    </Card>
    <Card title={`Assign a class to ${teacher.fullName}`}>
      <form className="grid gap-3" onSubmit={assignClass}>
        {assigned && <p className="text-sm">Already the class teacher for {assigned.name}-{assigned.section}. Assign another teacher to that class before moving this teacher.</p>}
        <Field label="Class and section">
          <select className={inputClass} required value={classId} disabled={busy || !!assigned} onChange={(event) => setClassId(event.target.value)}>
            <option value="">Choose a class and section</option>
            {classes.filter((item) => item.teacherId !== teacher.id).map((item) => (
              <option key={item.id} value={item.id}>{item.name} · Section {item.section} · {item.teacherName}</option>
            ))}
          </select>
        </Field>
        {assignment && <p className="text-sm">This will replace {assignment.teacherName} as the class teacher.</p>}
        <div><Button type="submit" disabled={busy || !assignment}>Save class assignment</Button></div>
      </form>
    </Card>
  </>;
}
