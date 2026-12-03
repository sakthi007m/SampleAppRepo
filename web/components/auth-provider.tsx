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
  /** Permission codes granted to the session's role. Every call returns true when auth is disabled,
   * matching the existing "nothing is hidden" dev-mode behaviour. */
  permissions: string[];
  /** Does the current session carry this permission code (e.g. "payroll.manage")? */
  can: (code: string) => boolean;
  /** Signed-in employee, or the "acting as" employee when authentication is disabled. */
  employeeId: string | null;
  setActingEmployee: (employeeId: string | null) => void;
  login: (tenantSlug: string, email: string, password: string) => Promise<void>;
  logout: () => void;
}

const AuthContext = createContext<AuthState | null>(null);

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

  const login = useCallback(async (tenantSlug: string, email: string, password: string) => {
    const result = await api.login(tenantSlug, email, password);
    // The token alone only carries the role name; roleId and permissions come from /api/me so
    // permission-based access control has the real, current grants rather than a stale JWT claim.
    saveSession({
      token: result.accessToken,
      expiresAt: result.expiresAt,
      role: result.role,
      roleId: "",
      email,
      employeeId: readTokenClaim(result.accessToken, "employee_id"),
      tenantId: result.tenantId,
      permissions: [],
    });
    const me = await api.me();
    const next: Session = {
      token: result.accessToken,
      expiresAt: result.expiresAt,
      role: me.role,
      roleId: me.roleId,
      email,
      employeeId: me.employeeId,
      tenantId: me.tenantId,
      permissions: me.permissions,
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
      permissions: authEnabled ? (session?.permissions ?? []) : [],
      can: (code: string) => !authEnabled || (session?.permissions.includes(code) ?? false),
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
