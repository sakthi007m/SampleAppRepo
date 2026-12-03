/** Display-only; roles are now dynamic (tenant admins can create custom ones), so this is no longer
 * a closed set. Access control is driven by `permissions`, not this string. */
export type Role = string;

export interface Session {
  token: string;
  expiresAt: string;
  role: Role;
  roleId: string;
  email: string;
  employeeId: string | null;
  tenantId: string;
  /** Permission codes granted to this session's role, resolved server-side via GET /api/me. */
  permissions: string[];
}

const STORAGE_KEY = "peoplehub.session";

/** The session lives in sessionStorage because a client-only app cannot use httpOnly cookies. */
export function loadSession(): Session | null {
  if (typeof window === "undefined") return null;
  const raw = window.sessionStorage.getItem(STORAGE_KEY);
  if (!raw) return null;
  try {
    const session = JSON.parse(raw) as Session;
    if (new Date(session.expiresAt).getTime() <= Date.now()) {
      window.sessionStorage.removeItem(STORAGE_KEY);
      return null;
    }
    return session;
  } catch {
    window.sessionStorage.removeItem(STORAGE_KEY);
    return null;
  }
}

export function saveSession(session: Session): void {
  window.sessionStorage.setItem(STORAGE_KEY, JSON.stringify(session));
}

export function clearSession(): void {
  window.sessionStorage.removeItem(STORAGE_KEY);
}

export function getToken(): string | null {
  return loadSession()?.token ?? null;
}

/** Reads a claim from the JWT payload without verifying it; the API remains the authority. */
export function readTokenClaim(token: string, claim: string): string | null {
  try {
    const payload = token.split(".")[1].replace(/-/g, "+").replace(/_/g, "/");
    const json = JSON.parse(atob(payload.padEnd(Math.ceil(payload.length / 4) * 4, "=")));
    const value = json[claim];
    return typeof value === "string" ? value : null;
  } catch {
    return null;
  }
}

/** Does the session carry this permission code (e.g. "payroll.manage")? Null session (auth probe
 * still running, or signed out) never has permission - callers should gate on `ready` separately. */
export function hasPermission(session: Session | null, code: string): boolean {
  return session?.permissions.includes(code) ?? false;
}

const ACTOR_KEY = "peoplehub.actor";

/** Employee the user is acting as when authentication is disabled (sent as X-Actor-Employee-Id). */
export function getStoredActorId(): string | null {
  if (typeof window === "undefined") return null;
  return window.localStorage.getItem(ACTOR_KEY);
}

export function storeActorId(employeeId: string | null): void {
  if (employeeId) window.localStorage.setItem(ACTOR_KEY, employeeId);
  else window.localStorage.removeItem(ACTOR_KEY);
}

/** Headers every API call should carry: the bearer token when signed in, otherwise the acting employee. */
export function authHeaders(): Record<string, string> {
  const token = getToken();
  if (token) return { Authorization: `Bearer ${token}` };
  const actor = getStoredActorId();
  return actor ? { "X-Actor-Employee-Id": actor } : {};
}
