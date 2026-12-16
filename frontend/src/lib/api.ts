import { rememberedSchool, schoolWelcomePath, tenantSlugFromHostname, usesSchoolQuery } from "./tenant-url";

const TOKEN_KEY = "schoolpro.session";

export type Role = "Admin" | "Teacher" | "Parent" | "PlatformAdmin";
export type AttendanceStatus = "Present" | "Absent" | "Late";

export type Session = {
  token: string;
  id: number;
  fullName: string;
  email: string;
  role: Role;
  isPlatformAdmin: boolean;
  schoolId: number | null;
  school: SchoolBranding | null;
};

export type SchoolBranding = {
  id: number;
  name: string;
  slug: string;
  logoUrl: string | null;
  photoUrl: string | null;
  hostname: string | null;
  primaryColor: string;
  accentColor: string;
  academicYear: string;
  locale: string;
};

export type Page<T> = {
  items: T[];
  total: number;
  page: number;
  pageSize: number;
};

export type Student = {
  id: number;
  fullName: string;
  rollNumber: string;
  classId: number;
  className: string;
  parentId: number;
  parentName: string;
};

export type ClassItem = {
  id: number;
  name: string;
  section: string;
  teacherId: number;
  teacherName: string;
  studentCount: number;
  campusId: number | null;
  academicYearId: number | null;
};

export type Campus = { id: number; name: string; code: string; isActive: boolean };
export type AcademicYear = { id: number; name: string; startsOn: string; endsOn: string; isCurrent: boolean };
export type TimetableSlot = {
  id: number;
  classId: number;
  className: string;
  section: string;
  teacherId: number;
  teacherName: string;
  dayOfWeek: "Sunday" | "Monday" | "Tuesday" | "Wednesday" | "Thursday" | "Friday" | "Saturday";
  periodNumber: number;
  subject: string;
  room: string | null;
  startsAt: string;
  endsAt: string;
};
export type Assessment = {
  id: number;
  classId: number;
  className: string;
  section: string;
  name: string;
  subject: string;
  term: string;
  date: string;
  maximumScore: number;
  status: "Draft" | "Published";
  resultCount: number;
};
export type AssessmentResult = {
  studentId: number;
  studentName: string;
  rollNumber: string;
  isRecorded: boolean;
  score: number;
  remarks: string | null;
};
export type StudentReportCard = {
  student: Student;
  term: string;
  results: { assessmentId: number; assessmentName: string; subject: string; term: string; date: string; score: number; maximumScore: number; percentage: number; remarks: string | null }[];
  averagePercentage: number;
};

export type UserItem = {
  id: number;
  fullName: string;
  email: string;
  role: Role;
  subjects?: string[] | null;
};

export type AuthIdentity = Omit<Session, "token">;

export type RosterRow = {
  studentId: number;
  fullName: string;
  rollNumber: string;
  status: string | null;
  periodNumber: number;
};

export type Fee = {
  id: number;
  studentId: number;
  studentName: string;
  description: string;
  amount: number;
  dueDate: string;
  status: string;
};

export type Grade = {
  id: number;
  studentId: number;
  studentName: string;
  subject: string;
  term: string;
  score: number;
};

export type AttendanceRow = {
  studentId: number;
  fullName: string;
  date: string;
  status: string;
  periodNumber: number;
};

export type StudentDetail = {
  student: Student;
  attendance: AttendanceRow[];
  fees: Fee[];
  grades: Grade[];
  dateOfBirth: string | null;
  medicalNotes: string | null;
  siblings: Student[];
};

export type Dashboard = {
  students: number;
  classes: number;
  pendingFees: number;
  absentToday: number;
  children: Student[];
};

export class ApiError extends Error {
  readonly status?: number;

  constructor(message: string, status?: number) {
    super(message);
    this.name = "ApiError";
    this.status = status;
  }
}

export function errorMessage(error: unknown, fallback: string): string {
  if (error instanceof ApiError) return error.message || fallback;
  if (error instanceof TypeError) return "Could not connect to the server. Check your connection and try again.";
  return fallback;
}

function messageFromResponse(data: unknown, status: number): string {
  if (data && typeof data === "object") {
    const body = data as { message?: unknown; detail?: unknown; title?: unknown; errors?: unknown };
    for (const candidate of [body.message, body.detail]) {
      if (typeof candidate === "string" && candidate.trim()) return candidate;
    }
    if (body.errors && typeof body.errors === "object") {
      const entries = Object.entries(body.errors as Record<string, unknown>)
        .flatMap(([field, messages]) => {
          const list = Array.isArray(messages) ? messages : [messages];
          return list.filter((item): item is string => typeof item === "string").map((message) => `${field}: ${message}`);
        })
        .slice(0, 3);
      if (entries.length) return entries.join(" ");
    }
    if (typeof body.title === "string" && body.title.trim() && status < 500) return body.title;
  }

  if (typeof data === "string" && data.trim() && !data.trimStart().startsWith("<")) {
    return data.trim().slice(0, 240);
  }

  if (status === 400) return "Please check the information and try again.";
  if (status === 401) return "Your sign-in details are incorrect or your session has expired.";
  if (status === 403) return "You do not have permission to do that.";
  if (status === 404) return "The requested record could not be found.";
  if (status === 409) return "This record conflicts with existing information.";
  if (status >= 500) return "The server could not complete the request. Please try again.";
  return `Request failed (${status}). Please try again.`;
}

export function loadSession(): Session | null {
  const storage = usesSchoolQuery() ? sessionStorage : localStorage;
  const raw = storage.getItem(TOKEN_KEY);
  if (!raw) return null;
  try {
    const session = JSON.parse(raw) as Partial<Session>;
    if (
      typeof session.token === "string" &&
      typeof session.id === "number" &&
      typeof session.fullName === "string" &&
      typeof session.email === "string" &&
      (session.role === "Admin" || session.role === "Teacher" || session.role === "Parent" || session.role === "PlatformAdmin")
    ) {
      return session as Session;
    }
  } catch {
    // Remove malformed local session data below.
  }
  storage.removeItem(TOKEN_KEY);
  return null;
}

export function saveSession(session: Session | null) {
  const storage = usesSchoolQuery() ? sessionStorage : localStorage;
  if (session) storage.setItem(TOKEN_KEY, JSON.stringify(session));
  else storage.removeItem(TOKEN_KEY);
}

export async function api<T>(path: string, init: RequestInit = {}): Promise<T> {
  const session = loadSession();
  const headers = new Headers(init.headers);
  if (init.body && !headers.has("Content-Type")) headers.set("Content-Type", "application/json");
  if (session?.token) headers.set("Authorization", `Bearer ${session.token}`);

  let response: Response;
  try {
    const apiBaseUrl = import.meta.env.VITE_API_BASE_URL?.replace(/\/$/, "") ?? "";
    response = await fetch(`${apiBaseUrl}${path}`, { ...init, headers });
  } catch (error) {
    if (error instanceof DOMException && error.name === "AbortError") throw error;
    throw new ApiError("Could not connect to the server. Check your connection and try again.");
  }
  if (response.status === 204) return undefined as T;

  const text = await response.text();
  let data: unknown = null;
  if (text) {
    try {
      data = JSON.parse(text);
    } catch {
      data = text;
    }
  }
  if (!response.ok) {
    if (response.status === 401 && !path.endsWith("/login")) {
      saveSession(null);
      window.location.assign(schoolWelcomePath(tenantSlugFromHostname(window.location.hostname, window.location.search) ?? session?.school?.slug ?? rememberedSchool()));
    }
    throw new ApiError(messageFromResponse(data, response.status), response.status);
  }

  return data as T;
}

export function money(value: number) {
  return new Intl.NumberFormat("en-IN", {
    style: "currency",
    currency: "INR",
    maximumFractionDigits: 0,
  }).format(value);
}

export function day(value: string) {
  return new Intl.DateTimeFormat("en-IN", {
    day: "2-digit",
    month: "short",
    year: "numeric",
  }).format(new Date(`${value}T00:00:00`));
}

export function today() {
  const now = new Date();
  const local = new Date(now.getTime() - now.getTimezoneOffset() * 60_000);
  return local.toISOString().slice(0, 10);
}
