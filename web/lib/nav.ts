import type { Role } from "./auth";
import { moduleNav } from "./nav-modules";

export interface NavItem {
  href: string;
  label: string;
  group: string;
  /** Roles that see the item; omitted means everyone. */
  roles?: Role[];
}

const coreNav: NavItem[] = [
  { href: "/", label: "Dashboard", group: "Overview" },
  { href: "/employees", label: "Employees", group: "People" },
  { href: "/departments", label: "Departments", group: "People" },
  { href: "/designations", label: "Designations", group: "People" },
  { href: "/projects", label: "Projects", group: "Work" },
  { href: "/timesheets", label: "Timesheets", group: "Work" },
  { href: "/leave", label: "Leave", group: "Work" },
  { href: "/holidays", label: "Holidays", group: "Operations" },
  { href: "/assets", label: "Assets", group: "Operations" },
  { href: "/payroll", label: "Payroll", group: "Operations", roles: ["Admin", "HR"] },
  { href: "/audit", label: "Audit log", group: "Operations", roles: ["Admin", "HR"] },
];

const GROUP_ORDER = ["Overview", "People", "Work", "Operations"];

/** Core pages plus whatever the module pages contribute, filtered for the role and grouped for display. */
export function navFor(role: Role): { group: string; items: NavItem[] }[] {
  const modules: NavItem[] = moduleNav.map((m) => ({ href: m.href, label: m.label, group: m.group ?? "More" }));
  const visible = [...coreNav, ...modules].filter((item) => !item.roles || item.roles.includes(role));
  const groups = Array.from(new Set(visible.map((i) => i.group)));
  groups.sort((a, b) => {
    const left = GROUP_ORDER.indexOf(a);
    const right = GROUP_ORDER.indexOf(b);
    return (left === -1 ? 99 : left) - (right === -1 ? 99 : right);
  });
  return groups.map((group) => ({ group, items: visible.filter((i) => i.group === group) }));
}
