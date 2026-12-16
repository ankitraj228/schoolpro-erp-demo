import { createContext } from "react";
import type { Role, Session } from "./api";

export type AuthValue = {
  session: Session | null;
  ready: boolean;
  login: (email: string, password: string, schoolId: number | null, role: Role) => Promise<Session>;
  updateSchool: (school: NonNullable<Session["school"]>) => void;
  logout: () => void;
};

export const AuthContext = createContext<AuthValue | null>(null);
