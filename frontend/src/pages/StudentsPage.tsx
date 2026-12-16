import { useEffect, useState, type FormEvent } from "react";
import { Link } from "react-router-dom";
import { Button, Card, Field, Notice, inputClass } from "../components/ui";
import { api, errorMessage, type AcademicYear, type Campus, type ClassItem, type Page, type Student, type UserItem } from "../lib/api";
import { useAuth } from "../lib/useAuth";

export function StudentsPage() {
  type AddAction = "staff" | "class" | "student";
  const { session } = useAuth();
  const [query, setQuery] = useState("");
  const [page, setPage] = useState(1);
  const [data, setData] = useState<Page<Student>>({ items: [], total: 0, page: 1, pageSize: 20 });
  const [classes, setClasses] = useState<ClassItem[]>([]);
  const [teachers, setTeachers] = useState<UserItem[]>([]);
  const [campuses, setCampuses] = useState<Campus[]>([]);
  const [years, setYears] = useState<AcademicYear[]>([]);
  const [activeAddAction, setActiveAddAction] = useState<AddAction | null>(null);
  const [error, setError] = useState("");

  async function load(nextPage = page, q = query) {
    const params = new URLSearchParams({ page: String(nextPage), pageSize: "20", q });
    setData(await api<Page<Student>>(`/api/students?${params}`));
  }

  useEffect(() => {
    load(page, query).catch((caught) => setError(errorMessage(caught, "Could not load students. Please try again.")));
    if (session?.role === "Admin") {
      api<ClassItem[]>("/api/classes").then(setClasses).catch((caught) => setError(errorMessage(caught, "Could not load classes for student setup.")));
      api<Page<UserItem>>("/api/users?role=Teacher&pageSize=25").then((result) => setTeachers(result.items)).catch((caught) => setError(errorMessage(caught, "Could not load teacher accounts.")));
      api<Campus[]>("/api/academics/campuses").then(setCampuses).catch((caught) => setError(errorMessage(caught, "Could not load campuses.")));
      api<AcademicYear[]>("/api/academics/years").then(setYears).catch((caught) => setError(errorMessage(caught, "Could not load academic years.")));
    }
    // Search runs from the form. Page changes are the only automatic reload.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [page, session?.role]);

  const lastPage = Math.max(1, Math.ceil(data.total / data.pageSize));

  return (
    <div className="page-stack">
      <div className="page-heading page-heading-row">
        <div><span className="page-eyebrow">SCHOOL DIRECTORY</span><h1>Students</h1>
        <p>{data.total} students in your view, organized by class and family.</p></div>
        <span className="heading-count"><strong>{data.total}</strong><small>students</small></span>
      </div>
      {error ? <Notice>{error}</Notice> : null}
      <form
        className="page-toolbar student-search"
        onSubmit={(event) => {
          event.preventDefault();
          setPage(1);
          load(1, query).catch((caught) => setError(errorMessage(caught, "Search failed. Please try again.")));
        }}
      >
        <input
          className={inputClass}
          placeholder="Search name or roll number"
          value={query}
          onChange={(event) => setQuery(event.target.value)}
        />
        <Button type="submit" kind="ghost">
          Search
        </Button>
      </form>
      <Card>
        <div className="overflow-x-auto">
          <table className="roster-table w-full text-left text-sm">
            <thead>
              <tr>
                <th className="py-2">Roll</th>
                <th>Name</th>
                <th>Class</th>
                <th>Parent</th>
                {session?.role === "Admin" ? <th /> : null}
              </tr>
            </thead>
            <tbody>
              {data.items.map((student) => (
                <tr key={student.id}>
                  <td className="py-2">{student.rollNumber}</td>
                  <td>
                    <Link className="text-emerald-800" to={`/students/${student.id}`}>
                      {student.fullName}
                    </Link>
                  </td>
                  <td>{student.className}</td>
                  <td>{student.parentName}</td>
                  {session?.role === "Admin" ? (
                    <td className="text-right">
                      <Button
                        kind="ghost"
                        onClick={async () => {
                          if (!confirm(`Remove ${student.fullName}?`)) return;
                          setError("");
                          try {
                            await api(`/api/students/${student.id}`, { method: "DELETE" });
                            await load();
                          } catch (caught) {
                            setError(errorMessage(caught, `Could not remove ${student.fullName}. Please try again.`));
                          }
                        }}
                      >
                        Remove
                      </Button>
                    </td>
                  ) : null}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        <div className="mt-3 flex items-center justify-between text-sm">
          <span>
            Page {data.page} of {lastPage}
          </span>
          <div className="flex gap-2">
            <Button kind="ghost" disabled={page <= 1} onClick={() => setPage((value) => value - 1)}>
              Previous
            </Button>
            <Button kind="ghost" disabled={page >= lastPage} onClick={() => setPage((value) => value + 1)}>
              Next
            </Button>
          </div>
        </div>
      </Card>
      {session?.role === "Admin" ? (
        <section className="admin-create-section">
          <div className="admin-create-toolbar">
            <div><span className="page-eyebrow">SCHOOL SETUP</span><h2>Add to your school</h2></div>
            <div className="admin-create-actions">
              <Button kind="ghost" onClick={() => setActiveAddAction("staff")}>＋ Add staff</Button>
              <Button kind="ghost" onClick={() => setActiveAddAction("class")}>＋ Add class</Button>
              <Button kind="ghost" onClick={() => setActiveAddAction("student")}>＋ Add student</Button>
            </div>
          </div>
          {activeAddAction === "staff" ? (
            <AccountForm
              onCancel={() => setActiveAddAction(null)}
              onCreated={async () => setTeachers((await api<Page<UserItem>>("/api/users?role=Teacher&pageSize=25")).items)}
            />
          ) : null}
          {activeAddAction === "class" ? (
            <ClassForm
              teachers={teachers.filter((teacher) => !classes.some((item) => item.teacherId === teacher.id))}
              campuses={campuses}
              years={years}
              onCancel={() => setActiveAddAction(null)}
              onCreated={async () => setClasses(await api<ClassItem[]>("/api/classes"))}
            />
          ) : null}
          {activeAddAction === "student" ? (
            <StudentForm
              classes={classes}
              onCancel={() => setActiveAddAction(null)}
              onCreated={async () => { setPage(1); await load(1, query); }}
            />
          ) : null}
        </section>
      ) : null}
    </div>
  );
}

function AccountForm({ onCreated, onCancel }: { onCreated: () => Promise<void>; onCancel: () => void }) {
  const [fullName, setFullName] = useState("");
  const [email, setEmail] = useState("");
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(false);
  const [created, setCreated] = useState<{ id: number; invitationSent: boolean }>();

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    if (busy || created) return;
    setBusy(true);
    setError("");
    try {
      const account = await api<{ id: number; invitationSent: boolean }>("/api/users", {
        method: "POST", body: JSON.stringify({ fullName, email, role: "Teacher" }),
      });
      setCreated(account);
      await onCreated();
    } catch (caught) {
      setError(errorMessage(caught, "Could not create the account. Please try again."));
    } finally {
      setBusy(false);
    }
  }

  async function resend() {
    if (!created || busy) return;
    setBusy(true);
    setError("");
    try {
      await api(`/api/users/${created.id}/invite`, { method: "POST" });
      setCreated({ ...created, invitationSent: true });
    } catch (caught) {
      setError(errorMessage(caught, "Could not resend the invitation."));
    } finally {
      setBusy(false);
    }
  }

  return (
    <Card title="Add teacher account" action={<Button type="button" kind="ghost" onClick={onCancel}>Close</Button>}>
      {created ? <div className="grid gap-3">
        <p role="status">{created.invitationSent ? `Invitation sent to ${email}.` : "Account created. Email delivery failed."}</p>
        {error && <Notice>{error}</Notice>}
        {!created.invitationSent && <Button type="button" disabled={busy} onClick={() => void resend()}>Resend invitation</Button>}
      </div> : <form className="grid gap-3" onSubmit={onSubmit}>
        <Field label="Name">
          <input className={inputClass} value={fullName} onChange={(event) => setFullName(event.target.value)} required />
        </Field>
        <Field label="Email">
          <input className={inputClass} type="email" value={email} onChange={(event) => setEmail(event.target.value)} required />
        </Field>
        {error ? <Notice>{error}</Notice> : null}
        <Button type="submit" disabled={busy}>{busy ? "Sending…" : "Send invitation"}</Button>
      </form>}
    </Card>
  );
}

function ClassForm({ teachers, campuses, years, onCreated, onCancel }: { teachers: UserItem[]; campuses: Campus[]; years: AcademicYear[]; onCreated: () => Promise<void>; onCancel: () => void }) {
  const [name, setName] = useState("Grade 6");
  const [section, setSection] = useState("A");
  const [teacherId, setTeacherId] = useState("");
  const [campusId, setCampusId] = useState("");
  const [academicYearId, setAcademicYearId] = useState("");
  const [error, setError] = useState("");

  const selectedTeacherId = teacherId || String(teachers[0]?.id ?? "");

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    setError("");
    try {
      await api("/api/classes", {
        method: "POST",
        body: JSON.stringify({
          name, section, teacherId: Number(selectedTeacherId),
          campusId: campusId ? Number(campusId) : null,
          academicYearId: academicYearId ? Number(academicYearId) : null,
        }),
      });
      await onCreated();
      onCancel();
    } catch (caught) {
      setError(errorMessage(caught, "Could not create the class. Please try again."));
    }
  }

  return (
    <Card title="Add class" action={<Button type="button" kind="ghost" onClick={onCancel}>Close</Button>}>
      <form className="grid gap-3" onSubmit={onSubmit}>
        <Field label="Name">
          <input className={inputClass} value={name} onChange={(event) => setName(event.target.value)} required />
        </Field>
        <Field label="Section">
          <input className={inputClass} value={section} onChange={(event) => setSection(event.target.value)} required />
        </Field>
        <Field label="Teacher">
          <select className={inputClass} value={selectedTeacherId} onChange={(event) => setTeacherId(event.target.value)}>
            {teachers.map((teacher) => (
              <option key={teacher.id} value={teacher.id}>
                {teacher.fullName}
              </option>
            ))}
          </select>
        </Field>
        <Field label="Campus"><select className={inputClass} value={campusId} onChange={(event) => setCampusId(event.target.value)}>
          <option value="">Main campus (default)</option>{campuses.map((campus) => <option key={campus.id} value={campus.id}>{campus.name}</option>)}
        </select></Field>
        <Field label="Academic year"><select className={inputClass} value={academicYearId} onChange={(event) => setAcademicYearId(event.target.value)}>
          <option value="">Current year (default)</option>{years.map((year) => <option key={year.id} value={year.id}>{year.name}</option>)}
        </select></Field>
        {error ? <Notice>{error}</Notice> : null}
        <Button type="submit">Create class</Button>
      </form>
    </Card>
  );
}

type CreatedStudent = Student & { parentCreated: boolean; invitationSent: boolean };

function StudentForm({ classes, onCreated, onCancel }: {
  classes: ClassItem[];
  onCreated: () => Promise<void>;
  onCancel: () => void;
}) {
  const [fullName, setFullName] = useState("");
  const [rollNumber, setRollNumber] = useState("");
  const [classId, setClassId] = useState("");
  const [parentName, setParentName] = useState("");
  const [parentEmail, setParentEmail] = useState("");
  const [dateOfBirth, setDateOfBirth] = useState("");
  const [medicalNotes, setMedicalNotes] = useState("");
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(false);
  const [created, setCreated] = useState<CreatedStudent>();

  const selectedClassId = classId || String(classes[0]?.id ?? "");

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    if (busy || created) return;
    setError("");
    setBusy(true);
    try {
      const student = await api<CreatedStudent>("/api/students", {
        method: "POST",
        body: JSON.stringify({
          fullName, rollNumber, classId: Number(selectedClassId), parentName, parentEmail,
          dateOfBirth: dateOfBirth || null, medicalNotes: medicalNotes || null,
        }),
      });
      setCreated(student);
      await onCreated();
    } catch (caught) {
      setError(errorMessage(caught, "Could not add the student. Please try again."));
    } finally {
      setBusy(false);
    }
  }

  async function resend() {
    if (!created || busy) return;
    setBusy(true);
    setError("");
    try {
      await api(`/api/users/${created.parentId}/invite`, { method: "POST" });
      setCreated({ ...created, invitationSent: true });
    } catch (caught) {
      setError(errorMessage(caught, "Could not resend the parent invitation."));
    } finally {
      setBusy(false);
    }
  }

  return (
    <Card title="Add student" action={<Button type="button" kind="ghost" onClick={onCancel}>Close</Button>}>
      {created ? <div className="grid gap-3">
        <p role="status">{created.fullName} was added and linked to {created.parentName}.</p>
        <p>{created.parentCreated
          ? created.invitationSent ? "Parent invitation sent." : "The parent account was created. The invitation still needs to be sent."
          : "This student will appear under the parent’s existing login."}</p>
        {created.parentCreated && !created.invitationSent &&
          <div><Button type="button" disabled={busy} onClick={() => void resend()}>Resend parent invitation</Button></div>}
        {error && <Notice>{error}</Notice>}
      </div> : <form className="grid gap-3" onSubmit={onSubmit}>
        <Field label="Student name">
          <input className={inputClass} required maxLength={120} disabled={busy} value={fullName} onChange={(event) => setFullName(event.target.value)} />
        </Field>
        <Field label="Roll number">
          <input className={inputClass} required maxLength={20} disabled={busy} value={rollNumber} onChange={(event) => setRollNumber(event.target.value)} />
        </Field>
        <Field label="Class">
          <select className={inputClass} required disabled={busy} value={selectedClassId} onChange={(event) => setClassId(event.target.value)}>
            {!classes.length && <option value="">No classes available</option>}
            {classes.map((item) => <option key={item.id} value={item.id}>{item.name}-{item.section}</option>)}
          </select>
        </Field>
        <Field label="Parent full name">
          <input className={inputClass} required maxLength={120} disabled={busy} value={parentName} onChange={(event) => setParentName(event.target.value)} />
        </Field>
        <Field label="Parent email">
          <input className={inputClass} type="email" required maxLength={160} disabled={busy} value={parentEmail} onChange={(event) => setParentEmail(event.target.value)} />
        </Field>
        <p className="text-sm">For siblings, use the same parent name and email already registered with the school.</p>
        <Field label="Date of birth (optional)"><input className={inputClass} type="date" disabled={busy} value={dateOfBirth} onChange={(event) => setDateOfBirth(event.target.value)} /></Field>
        <Field label="Medical notes (optional)"><textarea className={inputClass} rows={3} disabled={busy} value={medicalNotes} onChange={(event) => setMedicalNotes(event.target.value)} maxLength={2000} /></Field>
        {error && <Notice>{error}</Notice>}
        <Button type="submit" disabled={busy || !selectedClassId}>{busy ? "Adding student…" : "Add student"}</Button>
      </form>}
    </Card>
  );
}
