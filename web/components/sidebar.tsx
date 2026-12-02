"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { navFor } from "@/lib/nav";
import type { Role } from "@/lib/auth";

interface SidebarProps {
  role: Role;
  collapsed: boolean;
  mobileOpen: boolean;
  onNavigate: () => void;
}

export function Sidebar({ role, collapsed, mobileOpen, onNavigate }: SidebarProps) {
  const pathname = usePathname();
  const groups = navFor(role);

  return (
    <aside
      id="main-nav"
      className={`${mobileOpen ? "block" : "hidden"} ${collapsed ? "md:hidden" : "md:block"} w-full shrink-0 overflow-y-auto border-r border-slate-200 bg-white md:w-60`}
    >
      <nav aria-label="Main" className="flex flex-col gap-4 px-3 py-4">
        {groups.map(({ group, items }) => (
          <div key={group}>
            <p className="px-3 pb-1 text-xs font-semibold tracking-wide text-slate-400 uppercase">{group}</p>
            <ul className="flex flex-col gap-0.5">
              {items.map((item) => {
                const active = item.href === "/" ? pathname === "/" : pathname.startsWith(item.href);
                return (
                  <li key={item.href}>
                    <Link
                      href={item.href}
                      aria-current={active ? "page" : undefined}
                      onClick={onNavigate}
                      className={`block rounded-lg px-3 py-2 text-sm font-medium ${
                        active ? "bg-indigo-50 text-indigo-700" : "text-slate-700 hover:bg-slate-100"
                      }`}
                    >
                      {item.label}
                    </Link>
                  </li>
                );
              })}
            </ul>
          </div>
        ))}
      </nav>
    </aside>
  );
}
