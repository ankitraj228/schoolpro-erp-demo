import type { AssessmentResult } from "./api";

function readCsv(text: string) {
  const source = text.replace(/^\uFEFF/, "");
  const field = /(?:"((?:[^"]|"")*)"|([^",\r\n]*))(,|\r\n|\r|\n|$)/y;
  const rows: string[][] = [];
  let row: string[] = [];

  while (true) {
    const match = field.exec(source);
    if (!match) throw new Error(`Row ${rows.length + 1} has invalid CSV quoting.`);
    const [, quoted, plain, separator] = match;
    row.push(quoted === undefined ? plain : quoted.replaceAll('""', '"'));
    if (separator === ",") continue;
    rows.push(row);
    row = [];
    if (!separator) return rows;
  }
}

export function marksTemplate(rows: AssessmentResult[]) {
  const rollCell = (roll: string) => {
    const spreadsheetText = /^[=+\-@\t\r\n]/.test(roll) ? `'${roll}` : roll;
    return `"${spreadsheetText.replaceAll('"', '""')}"`;
  };
  return ["Roll number,Score,Remark", ...rows.map((row) => `${rollCell(row.rollNumber)},,`)].join("\r\n");
}

export function readMarks(text: string, roster: AssessmentResult[], maximumScore: number) {
  const [header, ...rows] = readCsv(text);
  const columns = header.map((cell) => cell.trim().toLowerCase());
  const hasRemark = columns.length === 3 && columns[2] === "remark";
  if (!(columns[0] === "roll number" && columns[1] === "score" && (columns.length === 2 || hasRemark)))
    throw new Error("Use the CSV template with Roll number, Score, and optional Remark columns.");

  const byRoll = new Map(roster.map((row) => [row.rollNumber.toUpperCase(), row.studentId]));
  const marks = new Map<number, { score: string; remark?: string }>();
  rows.forEach((row, index) => {
    if (row.every((cell) => !cell.trim())) return;
    const rowNumber = index + 2;
    const [rawRoll, rawScore, rawRemark = ""] = row;
    if (row.length !== columns.length) throw new Error(`Row ${rowNumber} has the wrong number of columns.`);
    const roll = rawRoll.trim().toUpperCase();
    const score = rawScore.trim();
    const remark = rawRemark.trim();
    const studentId = byRoll.get(roll) ?? (/^'[=+\-@]/.test(roll) ? byRoll.get(roll.slice(1)) : undefined);
    if (studentId === undefined) throw new Error(`Row ${rowNumber} lists a roll number outside this class.`);
    if (!score && !remark) return;
    if (marks.has(studentId)) throw new Error(`Row ${rowNumber} repeats a roll number with marks.`);
    if (!/^\d+(?:\.\d{1,2})?$/.test(score) || Number(score) > maximumScore)
      throw new Error(`Row ${rowNumber} requires a score from 0 to ${maximumScore} with at most two decimal places.`);
    if (remark.length > 500) throw new Error(`Row ${rowNumber} has a remark longer than 500 characters.`);
    marks.set(studentId, { score, remark: hasRemark ? remark : undefined });
  });

  if (!marks.size) throw new Error("The CSV has no marks to import.");
  return marks;
}
