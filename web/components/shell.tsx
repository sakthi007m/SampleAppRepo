"use client";

import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { useEffect, useState, type ReactNode } from "react";
import { api } from "@/lib/api";
import { fullName, useQuery } from "@/lib/hooks";
import { useAuth } from "./auth-provider";
import { GlobalSearch } from "./global-search";
import { NotificationBell } from "./notification-bell";
import { Sidebar } from "./sidebar";
import { ThemeToggle } from "./theme";
import { Spinner } from "./ui";

const COLLAPSE_KEY = "peoplehub.sidebar.collapsed";

function ActingAsPicker() {
  const { employeeId, setActingEmployee } = useAuth();
  const employees = useQuery(api.listEmployees);
  if (!employees.data) return null;
  return (
    <div className="hidden items-center gap-2 lg:flex">
      <label htmlFor="acting-as" className="text-xs text-slate-500">
        Acting as
      </label>
      <select
        id="acting-as"
        value={employeeId ?? ""}
        onChange={(e) => setActingEmployee(e.target.value || null)}
        className="max-w-44 rounded-lg border border-slate-300 bg-white px-2 py-1.5 text-sm text-slate-900"
      >
        <option value="">No one</option>
        {employees.data.map((e) => (
          <option key={e.id} value={e.id}>
            {fullName(e)}
          </option>
        ))}
      </select>
    </div>
  );
}

function UserMenu() {
  const { session, role, logout } = useAuth();
  const [open, setOpen] = useState(false);
  if (!session) return null;
  return (
    <div className="relative">
      <button
        type="button"
        aria-haspopup="menu"
        aria-expanded={open}
        onClick={() => setOpen((v) => !v)}
        className="flex items-center gap-2 rounded-lg border border-slate-300 px-3 py-1.5 text-sm hover:bg-slate-100"
      >
        <span className="max-w-32 truncate">{session.email}</span>
        <span className="rounded-full bg-indigo-100 px-2 text-xs font-medium text-indigo-800">{role}</span>
      </button>
      {open && (
        <div role="menu" className="absolute right-0 z-30 mt-1 w-44 rounded-lg border border-slate-200 bg-white py-1 text-sm shadow-lg">
          <button type="button" role="menuitem" onClick={logout} className="block w-full px-3 py-2 text-left hover:bg-slate-100">
            Sign out
          </button>
        </div>
      )}
    </div>
  );
}

export function AppShell({ children }: { children: ReactNode }) {
  const { ready, authEnabled, session, role } = useAuth();
  const pathname = usePathname();
  const router = useRouter();
  const [collapsed, setCollapsed] = useState(false);
  const [mobileOpen, setMobileOpen] = useState(false);

  useEffect(() => {
    setCollapsed(window.localStorage.getItem(COLLAPSE_KEY) === "1");
  }, []);

  const onLoginPage = pathname === "/login";
  const mustSignIn = ready && authEnabled && !session && !onLoginPage;

  useEffect(() => {
    if (mustSignIn) router.replace("/login");
  }, [mustSignIn, router]);

  if (!ready) return <Spinner label="Starting…" />;
  if (onLoginPage) return <>{children}</>;
  if (mustSignIn) return <Spinner label="Redirecting to sign in…" />;

  function toggleSidebar() {
    if (window.matchMedia("(min-width: 768px)").matches) {
      const next = !collapsed;
      setCollapsed(next);
      window.localStorage.setItem(COLLAPSE_KEY, next ? "1" : "0");
    } else {
      setMobileOpen((v) => !v);
    }
  }

  return (
    <div className="flex min-h-screen flex-col">
      <header className="flex items-center gap-3 border-b border-slate-200 bg-white px-4 py-2.5">
        <button
          type="button"
          onClick={toggleSidebar}
          aria-controls="main-nav"
          aria-expanded={mobileOpen || !collapsed}
          aria-label="Toggle navigation"
          className="rounded-lg border border-slate-300 px-2.5 py-1.5 text-sm hover:bg-slate-100"
        >
          <span aria-hidden="true">☰</span>
        </button>
        <Link href="/" className="font-bold text-indigo-700">
          PeopleHub
        </Link>
        <div className="mx-2 flex flex-1 justify-center md:justify-start">
          <GlobalSearch />
        </div>
        {!authEnabled && <ActingAsPicker />}
        <NotificationBell />
        <ThemeToggle />
        <UserMenu />
      </header>
      <div className="flex min-h-0 flex-1 flex-col md:flex-row">
        <Sidebar role={role} collapsed={collapsed} mobileOpen={mobileOpen} onNavigate={() => setMobileOpen(false)} />
        <main className="min-w-0 flex-1 p-4 sm:p-8">{children}</main>
      </div>
    </div>
  );
}
