"use client";

import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from "react";
import { api } from "@/lib/api";
import { clearSession, getStoredActorId, loadSession, readTokenClaim, saveSession, storeActorId, type Role, type Session } from "@/lib/auth";

interface AuthState {
  /** False until the initial auth probe and session restore have finished. */
  ready: boolean;
  authEnabled: boolean;
  session: Session | null;
  /** Effective role; Admin when authentication is disabled so nothing is hidden. */
  role: Role;
  /** Signed-in employee, or the "acting as" employee when authentication is disabled. */
  employeeId: string | null;
  setActingEmployee: (employeeId: string | null) => void;
  login: (email: string, password: string) => Promise<void>;
  logout: () => void;
}

const AuthContext = createContext<AuthState | null>(null);

const KNOWN_ROLES: Role[] = ["Admin", "HR", "Manager", "Employee"];

export function AuthProvider({ children }: { children: ReactNode }) {
  const [ready, setReady] = useState(false);
  const [authEnabled, setAuthEnabled] = useState(false);
  const [session, setSession] = useState<Session | null>(null);
  const [actingId, setActingId] = useState<string | null>(null);

  useEffect(() => {
    let cancelled = false;
    api.probeAuthEnabled().then((enabled) => {
      if (cancelled) return;
      setAuthEnabled(enabled);
      setSession(loadSession());
      setActingId(getStoredActorId());
      setReady(true);
    });
    return () => {
      cancelled = true;
    };
  }, []);

  const login = useCallback(async (email: string, password: string) => {
    const result = await api.login(email, password);
    const role = KNOWN_ROLES.find((r) => r === result.role) ?? "Employee";
    const next: Session = {
      token: result.accessToken,
      expiresAt: result.expiresAt,
      role,
      email,
      employeeId: readTokenClaim(result.accessToken, "employee_id"),
    };
    saveSession(next);
    setSession(next);
  }, []);

  const setActingEmployee = useCallback((employeeId: string | null) => {
    storeActorId(employeeId);
    setActingId(employeeId);
  }, []);

  const logout = useCallback(() => {
    clearSession();
    setSession(null);
    window.location.assign("/login");
  }, []);

  const value = useMemo<AuthState>(
    () => ({
      ready,
      authEnabled,
      session,
      role: authEnabled ? (session?.role ?? "Employee") : "Admin",
      employeeId: authEnabled ? (session?.employeeId ?? null) : actingId,
      setActingEmployee,
      login,
      logout,
    }),
    [ready, authEnabled, session, actingId, setActingEmployee, login, logout],
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthState {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error("useAuth must be used inside <AuthProvider>.");
  return ctx;
}
