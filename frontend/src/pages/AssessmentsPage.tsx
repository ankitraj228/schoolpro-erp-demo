import { useEffect, useState, type FormEvent } from "react";
import { Link } from "react-router-dom";
import { academicYearKey, earlierYears, splitTerm, standardTerms } from "../lib/academic-terms";
import { marksTemplate, readMarks } from "../lib/marks-csv";
import { useAuth } from "../lib/useAuth";
import { Badge, Button, Card, Field, Notice, inputClass } from "../components/ui";
import { api, errorMessage, today, type AcademicYear, type Assessment, type AssessmentResult, type ClassItem, type StudentReportCard } from "../lib/api";

export function AssessmentsPage() {
  const { session } = useAuth();
  const [setup, setSetup] = useState<{ error?: string }>();
  const [years, setYears] = useState<AcademicYear[]>([]);
  const [year, setYear] = useState("");
  const [busy, setBusy] = useState(false);
  const [classes, setClasses] = useState<ClassItem[]>([]);
  const [classId, setClassId] = useState("");
  const [assessments, setAssessments] = useState<Assessment[]>([]);
  const [selected, setSelected] = useState<Assessment | null>(null);
  const [results, setResults] = useState<AssessmentResult[]>([]);
  const [scores, setScores] = useState<Record<number, string>>({});
  const [remarks, setRemarks] = useState<Record<number, string>>({});
  const [name, setName] = useState("");
  const [subject, setSubject] = useState("");
  const [term, setTerm] = useState("Term 1");
  const [date, setDate] = useState(today());
  const [maximumScore, setMaximumScore] = useState("100");
  const [error, setError] = useState("");
  const [saved, setSaved] = useState("");
  const [uploadMessage, setUploadMessage] = useState("");
  const [uploadError, setUploadError] = useState("");

  useEffect(() => {
    const controller = new AbortController();
    const options = { signal: controller.signal };
    void Promise.all([api<ClassItem[]>("/api/classes", options), api<AcademicYear[]>("/api/academics/years", options)])
      .then(([classItems, yearItems]) => {
        setClasses(classItems);
        setClassId(String(classItems[0]?.id ?? ""));
        setYears(yearItems);
        setSetup({});
        const initialYear = yearItems.find((item) => item.isCurrent) ?? yearItems[0];
        if (initialYear) {
          setYear(academicYearKey(initialYear));
          setDate((current) => current >= initialYear.startsOn && current <= initialYear.endsOn ? current : initialYear.startsOn);
        }
      })
      .catch((caught) => {
        if (!controller.signal.aborted) setSetup({ error: errorMessage(caught, "Could not load classes and academic years.") });
      });
    return () => controller.abort();
  }, []);

  useEffect(() => {
    if (!classId) return;
    const controller = new AbortController();
    void api<Assessment[]>(`/api/assessments?classId=${classId}`, { signal: controller.signal })
      .then(setAssessments)
      .catch((caught) => {
        if (!controller.signal.aborted) setError(errorMessage(caught, "Could not load assessments."));
      });
    return () => controller.abort();
  }, [classId]);

  const yearOptions = [...new Set([...years.map(academicYearKey), ...assessments.map((item) => splitTerm(item.term).year)])];
  const selectedYear = yearOptions.includes(year) ? year : yearOptions[0] ?? "";
  const assessmentsInYear = assessments.filter((item) => splitTerm(item.term).year === selectedYear);
  const termOptions = [...new Set([
    ...(selectedYear === earlierYears ? [] : standardTerms),
    ...assessmentsInYear.map((item) => splitTerm(item.term).term),
  ])];
  const selectedTerm = termOptions.includes(term) ? term : termOptions[0];
  const visibleAssessments = assessmentsInYear.filter((item) => splitTerm(item.term).term === selectedTerm);
  const configuredYear = years.find((item) => academicYearKey(item) === selectedYear);
  const canCreate = !!(classId && configuredYear && selectedTerm);

  function clearSelection() {
    setUploadMessage("");
    setUploadError("");
    setSelected(null);
    setResults([]);
    setError("");
    setSaved("");
  }

  async function loadMarks(item: Assessment) {
    const rows = await api<AssessmentResult[]>(`/api/assessments/${item.id}/results`);
    setSelected(item);
    setResults(rows);
    setScores(Object.fromEntries(rows.map((row) => [row.studentId, row.isRecorded ? String(row.score) : ""])));
    setRemarks(Object.fromEntries(rows.map((row) => [row.studentId, row.remarks ?? ""])));
  }

  async function openAssessment(item: Assessment) {
    clearSelection();
    setBusy(true);
    try {
      await loadMarks(item);
    } catch (caught) {
      setError(errorMessage(caught, "Could not load the class marks grid."));
    } finally {
      setBusy(false);
    }
  }

  async function createAssessment(event: FormEvent) {
    event.preventDefault();
    if (!canCreate || busy) return;
    clearSelection();
    setBusy(true);
    try {
      const existingTerm = visibleAssessments.find((item) => item.term.length <= 24)?.term;
      const created = await api<Assessment>("/api/assessments", { method: "POST", body: JSON.stringify({
        classId: Number(classId), name, subject, term: existingTerm ?? `${selectedYear} ${selectedTerm}`, date, maximumScore: Number(maximumScore),
      }) });
      setName("");
      setAssessments((current) => [created, ...current]);
      setSaved("Assessment created.");
      await loadMarks(created);
    } catch (caught) {
      setError(errorMessage(caught, "Could not finish setting up the assessment."));
    } finally {
      setBusy(false);
    }
  }

  function downloadTemplate() {
    const url = URL.createObjectURL(new Blob(["\uFEFF", marksTemplate(results)], { type: "text/csv;charset=utf-8" }));
    const link = document.createElement("a");
    link.href = url;
    link.download = "class-marks.csv";
    link.click();
    window.setTimeout(() => URL.revokeObjectURL(url), 1000);
  }

  async function uploadMarks(file: File) {
    if (!selected || selected.status !== "Draft" || busy) return;
    setUploadError("");
    setUploadMessage("");
    setSaved("");
    setBusy(true);
    try {
      if (file.size > 1024 * 1024) throw new Error("Use a CSV file smaller than 1 MB.");
      const marks = readMarks(await file.text(), results, selected.maximumScore);
      setScores((current) => ({ ...current, ...Object.fromEntries([...marks].map(([id, item]) => [id, item.score])) }));
      setRemarks((current) => ({
        ...current,
        ...Object.fromEntries([...marks].flatMap(([id, item]) => item.remark === undefined ? [] : [[id, item.remark]])),
      }));
      setUploadMessage(`${marks.size} marks loaded. Review the roster, then select Save marks.`);
    } catch (caught) {
      setUploadError(caught instanceof Error ? caught.message : "Could not read the CSV.");
    } finally {
      setBusy(false);
    }
  }

  const edited = results.filter((row) =>
    (scores[row.studentId] ?? "") !== (row.isRecorded ? String(row.score) : "") ||
    (remarks[row.studentId] ?? "").trim() !== (row.remarks ?? "").trim()
  );

  async function saveResults(event: FormEvent) {
    event.preventDefault();
    if (!selected || busy || !edited.length) return;
    if (edited.some((row) => !scores[row.studentId]?.trim())) {
      setError("Enter a score for each row you changed before saving.");
      return;
    }
    if (edited.length > 100) {
      setError("Save at most 100 changed marks at a time.");
      return;
    }
    setError("");
    setSaved("");
    setBusy(true);
    try {
      const changes = edited.map((row) => ({
        studentId: row.studentId, score: Number(scores[row.studentId]), remarks: remarks[row.studentId]?.trim() || null,
      }));
      await api(`/api/assessments/${selected.id}/results`, { method: "PUT", body: JSON.stringify({ results: changes }) });
      const byStudent = new Map(changes.map((row) => [row.studentId, row]));
      const next = results.map((row) => {
        const change = byStudent.get(row.studentId);
        return change ? { ...row, ...change, isRecorded: true } : row;
      });
      setResults(next);
      setScores(Object.fromEntries(next.map((row) => [row.studentId, row.isRecorded ? String(row.score) : ""])));
      setRemarks(Object.fromEntries(next.map((row) => [row.studentId, row.remarks ?? ""])));
      const addedCount = edited.filter((row) => !row.isRecorded).length;
      setAssessments((current) => current.map((item) => item.id === selected.id ? { ...item, resultCount: item.resultCount + addedCount } : item));
      setUploadMessage("");
      setSaved("Marks saved as a draft.");
    } catch (caught) {
      setError(errorMessage(caught, "Could not save marks."));
    } finally {
      setBusy(false);
    }
  }

  async function publish() {
    if (!selected || busy) return;
    setError("");
    setSaved("");
    setBusy(true);
    try {
      const published = await api<Assessment>(`/api/assessments/${selected.id}/publish`, { method: "PUT" });
      setSelected(published);
      setAssessments((current) => current.map((item) => item.id === published.id ? published : item));
      setSaved("Results published. Families can now see them under Grades.");
    } catch (caught) {
      setError(errorMessage(caught, "Could not publish the results."));
    } finally {
      setBusy(false);
    }
  }

  if (!setup || setup.error) {
    return <div className="page-stack">
      <header className="page-heading"><h1>Term marks</h1></header>
      {setup?.error ? <Notice>{setup.error}</Notice> : <p role="status">Loading classes and academic years…</p>}
    </div>;
  }

  return (
    <div className="page-stack">
      <header className="page-heading">
        <h1>Term marks</h1>
        <p>Choose an academic year, class, and term to enter or upload marks by subject.</p>
      </header>
      {error ? <Notice>{error}</Notice> : null}
      {saved ? <p className="success-notice"><span>✓</span>{saved}</p> : null}

      <Card title="Year and term">
        <div className="grid gap-3 sm:grid-cols-3">
          <Field label="Academic year"><select className={inputClass} value={selectedYear} disabled={busy} onChange={(event) => {
            setYear(event.target.value);
            setTerm("Term 1");
            clearSelection();
            const academicYear = years.find((item) => academicYearKey(item) === event.target.value);
            if (academicYear) setDate(today() >= academicYear.startsOn && today() <= academicYear.endsOn ? today() : academicYear.startsOn);
          }}>
            {!selectedYear && <option value="">No academic years</option>}
            {yearOptions.map((item) => <option key={item} value={item}>{years.find((entry) => academicYearKey(entry) === item)?.name ?? item}</option>)}
          </select></Field>
          <Field label="Class"><select className={inputClass} value={classId} disabled={busy} onChange={(event) => { setClassId(event.target.value); setAssessments([]); clearSelection(); }}>
            {!classId && <option value="">No classes</option>}
            {classes.map((item) => <option key={item.id} value={item.id}>{item.name}-{item.section}</option>)}
          </select></Field>
          <Field label="Term"><select className={inputClass} value={selectedTerm ?? ""} disabled={busy} onChange={(event) => { setTerm(event.target.value); clearSelection(); }}>
            {!selectedTerm && <option value="">No terms</option>}
            {termOptions.map((item) => <option key={item}>{item}</option>)}
          </select></Field>
        </div>
        {!yearOptions.length && <p className="mt-3 text-sm">{session?.role === "Admin"
          ? <>Set up an academic year in <Link className="back-link" to="/academics">Academics</Link> to enter marks.</>
          : "Ask your school admin to set up an academic year."}</p>}
        {!classes.length && session?.role === "Teacher" && <p className="mt-3 text-sm">Only class teachers can enter marks. Ask your school admin if you need a class assignment.</p>}
      </Card>

      {canCreate && <Card title="Add a subject assessment">
        <form className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3" onSubmit={createAssessment}>
          <Field label="Assessment name"><input className={inputClass} value={name} onChange={(event) => setName(event.target.value)} required maxLength={80} placeholder="Unit test 1" /></Field>
          <Field label="Subject"><input className={inputClass} value={subject} onChange={(event) => setSubject(event.target.value)} required maxLength={60} /></Field>
          <Field label="Assessment date"><input className={inputClass} type="date" min={configuredYear?.startsOn} max={configuredYear?.endsOn} value={date} onChange={(event) => setDate(event.target.value)} required /></Field>
          <Field label="Maximum score"><input className={inputClass} type="number" min="1" max="100000" step="0.01" value={maximumScore} onChange={(event) => setMaximumScore(event.target.value)} required /></Field>
          <div className="flex items-end"><Button type="submit" disabled={busy}>Create assessment</Button></div>
        </form>
      </Card>}

      <Card title={selectedTerm ? `${selectedTerm} assessments` : "Assessments"}>
        <div className="grid gap-2">
          {visibleAssessments.map((item) => <button key={item.id} type="button" disabled={busy} onClick={() => void openAssessment(item)} className={`record-row flex flex-wrap items-center justify-between gap-3 text-left ${selected?.id === item.id ? "bg-stone-50" : ""}`}>
            <span><strong>{item.name}</strong><small className="block text-stone-500">{item.subject} · {item.term} · {item.date}</small></span>
            <span className="flex items-center gap-3"><small>{item.resultCount} results</small><Badge value={item.status} /></span>
          </button>)}
          {visibleAssessments.length === 0 ? <p className="text-sm text-stone-500">No assessments for this class and term yet.</p> : null}
        </div>
      </Card>

      {selected ? (
        <Card title={`${selected.name} · ${selected.subject}`} action={<Badge value={selected.status} />}>
          <form className="grid gap-4" onSubmit={saveResults}>
            {selected.status === "Draft" && results.length > 0 && (
              <div className="grid gap-2">
                <p className="text-sm">Enter marks in the roster or load them from a CSV.</p>
                <div className="flex flex-wrap items-end gap-3">
                  <Button type="button" kind="ghost" disabled={busy} onClick={downloadTemplate}>Download CSV template</Button>
                  <Field label="Upload marks CSV"><input className={inputClass} type="file" accept=".csv,text/csv" disabled={busy} onChange={(event) => {
                    const file = event.currentTarget.files?.[0];
                    event.currentTarget.value = "";
                    if (file) void uploadMarks(file);
                  }} /></Field>
                </div>
                {uploadError && <Notice>{uploadError}</Notice>}
                {uploadMessage && <p className="text-sm" role="status">{uploadMessage}</p>}
              </div>
            )}
            <div className="overflow-x-auto">
              <table className="roster-table w-full text-left text-sm">
                <thead><tr><th>Roll</th><th>Student</th><th>Score / {selected.maximumScore}</th><th>Remark (optional)</th></tr></thead>
                <tbody>{results.map((row) => <tr key={row.studentId}>
                  <td>{row.rollNumber}</td><td>{row.studentName}</td>
                  <td><input aria-label={`Score for ${row.studentName}`} className={inputClass} type="number" min="0" max={selected.maximumScore} step="0.01" value={scores[row.studentId] ?? ""} onChange={(event) => setScores((current) => ({ ...current, [row.studentId]: event.target.value }))} disabled={busy || selected.status === "Published"} /></td>
                  <td><input aria-label={`Remark for ${row.studentName}`} className={inputClass} value={remarks[row.studentId] ?? ""} onChange={(event) => setRemarks((current) => ({ ...current, [row.studentId]: event.target.value }))} disabled={busy || selected.status === "Published"} maxLength={500} /></td>
                </tr>)}</tbody>
              </table>
            </div>
            {results.length === 0 ? <p className="text-sm text-stone-500">No students are enrolled in this class.</p> : null}
            {selected.status === "Draft" ? <div className="flex flex-wrap gap-2">
              <Button type="submit" disabled={busy || edited.length === 0}>Save marks</Button>
              {session?.role === "Admin" && <Button type="button" kind="ghost" onClick={() => void publish()} disabled={busy || results.length === 0 || edited.length > 0 || results.some((row) => !row.isRecorded)}>Publish results</Button>}
            </div> : <p className="text-sm text-stone-500">Published results are visible in linked students’ report cards.</p>}
          </form>
        </Card>
      ) : null}
    </div>
  );
}

export function ReportCardPage({ studentId, embedded = false }: { studentId: number; embedded?: boolean }) {
  const [selection, setSelection] = useState({ year: "", term: "" });
  const [report, setReport] = useState<StudentReportCard | null>(null);
  const [error, setError] = useState("");

  useEffect(() => {
    const controller = new AbortController();
    void api<StudentReportCard>(`/api/report-cards/${studentId}`, { signal: controller.signal })
      .then(setReport)
      .catch((caught) => {
        if (!controller.signal.aborted) setError(errorMessage(caught, "Could not load this report card."));
      });
    return () => controller.abort();
  }, [studentId]);

  if (error) return <Notice>{error}</Notice>;
  if (!report) return <p role="status">Loading grades…</p>;
  const periods = report.results.map((result) => ({ ...result, period: splitTerm(result.term) }));
  const yearOptions = new Set(periods.map((item) => item.period.year));
  const years = [...yearOptions].filter((item) => item !== earlierYears).sort((a, b) => b.localeCompare(a));
  if (yearOptions.has(earlierYears)) years.push(earlierYears);
  const year = selection.year || years[0] || "";
  const terms = [...new Set(periods.filter((item) => item.period.year === year).map((item) => item.period.term))];
  const displayed = periods.filter((item) => item.period.year === year && item.period.term === selection.term);
  const average = displayed.length ? (displayed.reduce((total, item) => total + item.percentage, 0) / displayed.length).toFixed(2) : null;

  const resultsCard = (
    <Card title="Published results" action={average !== null && <strong>{average}% average</strong>}>
      {years.length ? <>
        <Field label="Academic year"><select className={inputClass} value={year} onChange={(event) => setSelection({ year: event.target.value, term: "" })}>
          {years.map((item) => <option key={item}>{item}</option>)}
        </select></Field>
        <div className="mt-3 flex flex-wrap gap-2" role="group" aria-label="Terms">
          {terms.map((item) => <Button key={item} kind={selection.term === item ? "primary" : "ghost"} aria-pressed={selection.term === item} onClick={() => setSelection({ year, term: item })}>{item}</Button>)}
        </div>
        {selection.term ? <div className="mt-3 overflow-x-auto">
          <table className="roster-table w-full text-left text-sm">
            <caption className="sr-only">{year} {selection.term} results</caption>
            <thead><tr><th>Subject</th><th>Assessment</th><th>Marks</th><th>Percentage</th><th>Remark</th></tr></thead>
            <tbody>{displayed.map((item) => <tr key={item.assessmentId}><td>{item.subject}</td><td>{item.assessmentName}</td><td>{item.score} / {item.maximumScore}</td><td>{item.percentage}%</td><td>{item.remarks || "—"}</td></tr>)}</tbody>
          </table>
        </div> : <p className="mt-3 text-sm">Choose a term to view marks.</p>}
      </> : <p className="empty-state">No published results for this student yet.</p>}
    </Card>
  );

  if (embedded) return resultsCard;

  return <div className="page-stack">
    <header className="page-heading">
      <Link className="back-link" to={`/students/${report.student.id}`}>← Student profile</Link>
      <h1>Grades</h1>
      <p>{report.student.fullName} · {report.student.className} · Roll {report.student.rollNumber}</p>
    </header>
    {resultsCard}
  </div>;
}
