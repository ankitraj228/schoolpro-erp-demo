import { useEffect, useRef, useState, type FormEvent } from "react";
import { Link } from "react-router-dom";
import { Badge, Button, Card, Field, Notice, inputClass } from "../components/ui";
import { api, day, errorMessage, money, today, type Dashboard, type Fee, type Grade, type Page, type Student } from "../lib/api";
import { ReportCardPage } from "./AssessmentsPage";
import { useAuth } from "../lib/useAuth";

type EditorMode<T> = { record: T | null } | null;

export function RecordsPage() {
  const { session } = useAuth();
  const isAdmin = session?.role === "Admin";
  const isTeacher = session?.role === "Teacher";
  const usesDirectory = isAdmin || isTeacher;
  const activeStudentId = useRef<number | null>(null);
  const [fees, setFees] = useState<Fee[]>([]);
  const [grades, setGrades] = useState<Grade[]>([]);
  const [students, setStudents] = useState<Student[]>([]);
  const [directory, setDirectory] = useState<Page<Student>>({ items: [], total: 0, page: 1, pageSize: 20 });
  const [query, setQuery] = useState("");
  const [selectedStudent, setSelectedStudent] = useState<Student | null>(null);
  const [feeEditor, setFeeEditor] = useState<EditorMode<Fee>>(null);
  const [gradeEditor, setGradeEditor] = useState<EditorMode<Grade>>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState("");

  async function loadDirectory(page = 1, search = query) {
    const params = new URLSearchParams({ page: String(page), pageSize: "20" });
    if (search.trim()) params.set("q", search.trim());
    setDirectory(await api<Page<Student>>(`/api/students?${params}`));
  }

  async function loadRecords(studentId?: number, signal?: AbortSignal) {
    const queryString = studentId ? `?studentId=${studentId}` : "";
    const [nextFees, nextGrades] = await Promise.all([
      api<Fee[]>(`/api/fees${queryString}`, { signal }),
      api<Grade[]>(`/api/grades${queryString}`, { signal }),
    ]);
    if (signal?.aborted || (studentId !== undefined && activeStudentId.current !== studentId)) return;
    setFees(nextFees);
    setGrades(nextGrades);
  }

  useEffect(() => {
    const controller = new AbortController();
    const { signal } = controller;
    const request = usesDirectory
      ? api<Page<Student>>("/api/students?page=1&pageSize=20", { signal }).then(setDirectory)
      : Promise.all([
        loadRecords(undefined, signal),
        api<Dashboard>("/api/dashboard", { signal }).then((result) => setStudents(result.children)),
      ]);
    void request.catch((caught) => {
      if (!signal.aborted) setError(errorMessage(caught, "Could not load fees and grades. Please try again."));
    });
    return () => controller.abort();
  }, [usesDirectory]);

  const selectedId = selectedStudent?.id;
  useEffect(() => {
    if (selectedId === undefined) return;
    const controller = new AbortController();
    const { signal } = controller;
    void loadRecords(selectedId, signal)
      .catch((caught) => {
        if (!signal.aborted) setError(errorMessage(caught, "Could not load this student’s fees and grades."));
      })
      .finally(() => {
        if (!signal.aborted) setLoading(false);
      });
    return () => controller.abort();
  }, [selectedId]);

  function selectStudent(student: Student | null) {
    activeStudentId.current = student?.id ?? null;
    setSelectedStudent(student);
    setFees([]);
    setGrades([]);
    setFeeEditor(null);
    setGradeEditor(null);
    setLoading(!!student);
    setError("");
  }

  async function refreshSelectedRecords() {
    if (selectedStudent) await loadRecords(selectedStudent.id);
  }

  const lastStudentPage = Math.max(1, Math.ceil(directory.total / directory.pageSize));

  return (
    <div className="page-stack">
      <header className="page-heading">
        <span className="page-eyebrow">LEARNING & FINANCE</span>
        <h1>Fees and grades</h1>
        <p>{usesDirectory ? "Select a student to view their fees and grades." : "Review fees and learning progress for your students."}</p>
      </header>
      {error ? <Notice>{error}</Notice> : null}

      {usesDirectory && !selectedStudent ? (
        <>
          <form
            className="page-toolbar student-search"
            onSubmit={(event) => {
              event.preventDefault();
              setError("");
              loadDirectory(1, query).catch((caught) => setError(errorMessage(caught, "Student search failed.")));
            }}
          >
            <input
              className={inputClass}
              aria-label="Search students"
              placeholder="Search by student name or roll number"
              value={query}
              onChange={(event) => setQuery(event.target.value)}
            />
            <Button type="submit" kind="ghost">Search</Button>
          </form>
          <Card title={`${isTeacher ? "Assigned students" : "Students"} · ${directory.total}`}>
            <div className="overflow-x-auto">
              <table className="roster-table w-full text-left text-sm">
                <thead><tr><th>Roll number</th><th>Student</th><th>Class</th><th /></tr></thead>
                <tbody>
                  {directory.items.map((student) => (
                    <tr key={student.id}>
                      <td>{student.rollNumber}</td>
                      <td>{student.fullName}</td>
                      <td>{student.className}</td>
                      <td className="text-right">
                        <Button kind="ghost" onClick={() => selectStudent(student)}>View records</Button>
                      </td>
                    </tr>
                  ))}
                  {directory.items.length === 0 ? <tr><td colSpan={4}>No students match this search.</td></tr> : null}
                </tbody>
              </table>
            </div>
            <div className="mt-3 flex items-center justify-between text-sm">
              <span>Page {directory.page} of {lastStudentPage}</span>
              <div className="flex gap-2">
                <Button kind="ghost" disabled={directory.page <= 1} onClick={() => loadDirectory(directory.page - 1).catch((caught) => setError(errorMessage(caught, "Could not load students.")))}>Previous</Button>
                <Button kind="ghost" disabled={directory.page >= lastStudentPage} onClick={() => loadDirectory(directory.page + 1).catch((caught) => setError(errorMessage(caught, "Could not load students.")))}>Next</Button>
              </div>
            </div>
          </Card>
        </>
      ) : null}

      {usesDirectory && selectedStudent ? (
        <div className="page-stack">
          <div className="selected-student-heading">
            <Button kind="ghost" onClick={() => selectStudent(null)}>← Student list</Button>
            <div><span className="page-eyebrow">{selectedStudent.rollNumber} · {selectedStudent.className}</span><h2>{selectedStudent.fullName}</h2></div>
          </div>
          <ReportCardPage key={selectedStudent.id} studentId={selectedStudent.id} embedded />
          {loading ? <p className="records-loading">Loading this student’s records…</p> : (
            <div className="record-grid records-grid">
              <Card title="Fees" action={isAdmin && <Button kind="ghost" onClick={() => setFeeEditor({ record: null })}>Add fee</Button>} className="records-card">
                <FeeList
                  fees={fees}
                  onEdit={isAdmin ? (fee) => setFeeEditor({ record: fee }) : undefined}
                  onPaid={isAdmin ? async (fee) => {
                    setError("");
                    try {
                      await api(`/api/fees/${fee.id}/pay`, { method: "POST" });
                      await refreshSelectedRecords();
                    } catch (caught) {
                      setError(errorMessage(caught, "Could not mark this fee as paid."));
                    }
                  } : undefined}
                />
                {feeEditor ? (
                  <FeeForm
                    key={feeEditor.record?.id ?? "new-fee"}
                    student={selectedStudent}
                    fee={feeEditor.record ?? undefined}
                    onCancel={() => setFeeEditor(null)}
                    onSaved={async () => { await refreshSelectedRecords(); setFeeEditor(null); }}
                  />
                ) : null}
              </Card>
              <Card title="Earlier grade records" action={<Button kind="ghost" onClick={() => setGradeEditor({ record: null })}>Add grade</Button>} className="records-card">
                <GradeList grades={grades} onEdit={(grade) => setGradeEditor({ record: grade })} />
                {gradeEditor ? (
                  <GradeForm
                    key={gradeEditor.record?.id ?? "new-grade"}
                    students={[selectedStudent]}
                    grade={gradeEditor.record ?? undefined}
                    onCancel={() => setGradeEditor(null)}
                    onSaved={async () => { await refreshSelectedRecords(); setGradeEditor(null); }}
                  />
                ) : null}
              </Card>
            </div>
          )}
        </div>
      ) : null}

      {!usesDirectory ? (
        <div className="record-grid records-grid">
          <Card title="Fees" className="records-card"><FeeList fees={fees} showStudent /></Card>
          <Card title="Grades" className="records-card">
            <div className="grid gap-2">
              {students.map((student) => (
                <Link key={student.id} className="record-row flex items-center justify-between gap-2" to={`/report-cards/${student.id}`}>
                  <span>{student.fullName} · {student.className}</span><strong>View grades →</strong>
                </Link>
              ))}
              {!students.length && <p className="empty-state">No linked students.</p>}
            </div>
            {grades.length > 0 && <details className="mt-3"><summary>Earlier grade records</summary><GradeList grades={grades} showStudent /></details>}
          </Card>
        </div>
      ) : null}
    </div>
  );
}

function FeeList({ fees, showStudent, onEdit, onPaid }: { fees: Fee[]; showStudent?: boolean; onEdit?: (fee: Fee) => void; onPaid?: (fee: Fee) => void }) {
  if (fees.length === 0) return <p className="empty-state">No fee records for this student yet.</p>;
  return (
    <div className="grid gap-2">
      {fees.map((fee) => (
        <div key={fee.id} className="record-row flex items-center justify-between gap-2 text-sm">
          <div>
            <p className="font-medium">{showStudent ? fee.studentName : fee.description}</p>
            <p className="text-stone-500">{showStudent ? `${fee.description} · ` : ""}{money(fee.amount)} · due {day(fee.dueDate)}</p>
          </div>
          <div className="flex items-center gap-2">
            <Badge value={fee.status} />
            {onEdit ? <Button kind="ghost" onClick={() => onEdit(fee)}>Edit</Button> : null}
            {onPaid && fee.status === "Pending" ? <Button kind="ghost" onClick={() => void onPaid(fee)}>Mark paid</Button> : null}
          </div>
        </div>
      ))}
    </div>
  );
}

function GradeList({ grades, showStudent, onEdit }: { grades: Grade[]; showStudent?: boolean; onEdit?: (grade: Grade) => void }) {
  if (grades.length === 0) return <p className="empty-state">No grades recorded for this student yet.</p>;
  return (
    <div className="grid gap-2">
      {grades.map((grade) => (
        <div key={grade.id} className="record-row grade-row flex items-center justify-between gap-2 text-sm">
          <div>
            <p className="font-medium">{showStudent ? grade.studentName : grade.subject}</p>
            <p className="text-stone-500">{showStudent ? `${grade.subject} · ` : ""}{grade.term}</p>
          </div>
          <div className="flex items-center gap-2"><span className="font-semibold">{grade.score}</span>{onEdit ? <Button kind="ghost" onClick={() => onEdit(grade)}>Edit</Button> : null}</div>
        </div>
      ))}
    </div>
  );
}

function FeeForm({ student, fee, onCancel, onSaved }: { student: Student; fee?: Fee; onCancel: () => void; onSaved: () => Promise<void> }) {
  const [description, setDescription] = useState(fee?.description ?? "Term tuition");
  const [amount, setAmount] = useState(String(fee?.amount ?? 2500));
  const [dueDate, setDueDate] = useState(fee?.dueDate ?? today());
  const [error, setError] = useState("");

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    setError("");
    try {
      if (fee) {
        await api(`/api/fees/${fee.id}`, { method: "PUT", body: JSON.stringify({ description, amount: Number(amount), dueDate }) });
      } else {
        await api("/api/fees", { method: "POST", body: JSON.stringify({ studentId: student.id, description, amount: Number(amount), dueDate }) });
      }
      await onSaved();
    } catch (caught) {
      setError(errorMessage(caught, "Could not save this fee. Please try again."));
    }
  }

  return (
    <form className="record-editor" onSubmit={onSubmit}>
      <div className="record-editor-heading"><strong>{fee ? "Edit fee" : "Add a fee"}</strong><Button type="button" kind="ghost" onClick={onCancel}>Cancel</Button></div>
      <Field label="Description"><input className={inputClass} value={description} onChange={(event) => setDescription(event.target.value)} required /></Field>
      <div className="grid grid-cols-2 gap-3">
        <Field label="Amount"><input className={inputClass} type="number" min="1" step="0.01" value={amount} onChange={(event) => setAmount(event.target.value)} required /></Field>
        <Field label="Due date"><input className={inputClass} type="date" value={dueDate} onChange={(event) => setDueDate(event.target.value)} required /></Field>
      </div>
      {error ? <Notice>{error}</Notice> : null}
      <Button type="submit">{fee ? "Save fee changes" : "Add fee"}</Button>
    </form>
  );
}

function GradeForm({ students, grade, onCancel, onSaved }: { students: Student[]; grade?: Grade; onCancel?: () => void; onSaved: () => Promise<void> }) {
  const [studentId, setStudentId] = useState(String(grade?.studentId ?? students[0]?.id ?? ""));
  const [subject, setSubject] = useState(grade?.subject ?? "Math");
  const [term, setTerm] = useState(grade?.term ?? "Term 1");
  const [score, setScore] = useState(String(grade?.score ?? 80));
  const [error, setError] = useState("");
  const selectedStudentId = studentId || String(students[0]?.id ?? "");

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    setError("");
    try {
      await api("/api/grades", {
        method: "POST",
        body: JSON.stringify({ studentId: Number(selectedStudentId), subject, term, score: Number(score) }),
      });
      await onSaved();
    } catch (caught) {
      setError(errorMessage(caught, "Could not save this grade. Please try again."));
    }
  }

  return (
    <form className="record-editor" onSubmit={onSubmit}>
      <div className="record-editor-heading"><strong>{grade ? "Edit grade" : "Add a grade"}</strong>{onCancel ? <Button type="button" kind="ghost" onClick={onCancel}>Cancel</Button> : null}</div>
      <Field label="Student"><select className={inputClass} value={selectedStudentId} onChange={(event) => setStudentId(event.target.value)} disabled={students.length === 1}>
        {students.map((student) => <option key={student.id} value={student.id}>{student.fullName}</option>)}
      </select></Field>
      <div className="grid grid-cols-3 gap-2">
        <Field label="Subject"><input className={inputClass} value={subject} onChange={(event) => setSubject(event.target.value)} required /></Field>
        <Field label="Term"><input className={inputClass} value={term} onChange={(event) => setTerm(event.target.value)} required /></Field>
        <Field label="Score"><input className={inputClass} type="number" min="0" max="100" value={score} onChange={(event) => setScore(event.target.value)} required /></Field>
      </div>
      {error ? <Notice>{error}</Notice> : null}
      <Button type="submit">{grade ? "Save grade changes" : "Save grade"}</Button>
    </form>
  );
}
