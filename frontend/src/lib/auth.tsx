import { useEffect, useMemo, useState, type ReactNode } from "react";
import { api, ApiError, loadSession, saveSession, type AuthIdentity, type Session } from "./api";
import { AuthContext, type AuthValue } from "./auth-context";

export type { AuthValue } from "./auth-context";

export function AuthProvider({ children }: { children: ReactNode }) {
  const [session, setSession] = useState<Session | null>(loadSession);
  const [ready, setReady] = useState(() => !loadSession());

  const sessionToken = session?.token;

  useEffect(() => {
    if (!sessionToken) return;

    let active = true;
    api<AuthIdentity>("/api/auth/me")
      .then((user) => {
        const currentSession = loadSession();
        if (!active || !currentSession || currentSession.token !== sessionToken) return;
        const verified = { ...currentSession, ...user };
        saveSession(verified);
        setSession(verified);
      })
      .catch((error: unknown) => {
        if (!active) return;
        if (error instanceof ApiError && error.status === 401) {
          saveSession(null);
          setSession(null);
        }
      })
      .finally(() => {
        if (active) setReady(true);
      });

    return () => {
      active = false;
    };
  }, [sessionToken]);

  const value = useMemo<AuthValue>(
    () => ({
      session,
      ready,
      login: async (email, password, schoolId, role) => {
        const next = await api<Session>("/api/auth/login", {
          method: "POST",
          body: JSON.stringify({ email, password, schoolId, role }),
        });
        saveSession(next);
        setSession(next);
        setReady(false);
        return next;
      },
      updateSchool: (school) => {
        if (!session) return;
        const next = { ...session, school, schoolId: school.id };
        saveSession(next);
        setSession(next);
      },
      logout: () => {
        saveSession(null);
        setSession(null);
        setReady(true);
      },
    }),
    [session, ready],
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}
