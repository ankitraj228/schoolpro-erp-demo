import type { AcademicYear } from "./api";

export const standardTerms = ["Term 1", "Term 2", "Term 3"];
export const earlierYears = "Earlier records";

export function academicYearKey(year: AcademicYear) {
  return `${year.startsOn.slice(0, 4)}–${year.endsOn.slice(0, 4)}`;
}

export function splitTerm(label: string) {
  const year = /^(\d{4})\s*[–-]\s*(\d{4})\s+(.+)$/.exec(label);
  return year ? { year: `${year[1]}–${year[2]}`, term: year[3] } : { year: earlierYears, term: label };
}
