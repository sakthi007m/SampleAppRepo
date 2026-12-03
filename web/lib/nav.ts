import { moduleNav } from "./nav-modules";

export interface NavItem {
  href: string;
  label: string;
  group: string;
  /** Permission code required to see the item; omitted means everyone signed in. */
  permission?: string;
}

const coreNav: NavItem[] = [
  { href: "/", label: "Dashboard", group: "Overview" },
  { href: "/employees", label: "Employees", group: "People" },
  { href: "/org-chart", label: "Org chart", group: "People", permission: "employees.read" },
  { href: "/departments", label: "Departments", group: "People" },
  { href: "/designations", label: "Designations", group: "People" },
  { href: "/projects", label: "Projects", group: "Work" },
  { href: "/timesheets", label: "Timesheets", group: "Work" },
  { href: "/leave", label: "Leave", group: "Work" },
  { href: "/holidays", label: "Holidays", group: "Operations" },
  { href: "/assets", label: "Assets", group: "Operations" },
  { href: "/payroll", label: "Payroll", group: "Operations", permission: "payroll.manage" },
  { href: "/audit", label: "Audit log", group: "Operations", permission: "audit.view" },
  { href: "/admin/roles", label: "Roles & permissions", group: "Admin", permission: "admin.roles" },
];

const GROUP_ORDER = ["Overview", "People", "Work", "Operations", "Admin"];

/** Core pages plus whatever the module pages contribute, filtered by permission and grouped for display.
 * `can` should return true for every code when auth is disabled, matching the rest of the app's
 * "nothing is hidden in dev mode" behaviour. */
export function navFor(can: (code: string) => boolean): { group: string; items: NavItem[] }[] {
  const modules: NavItem[] = moduleNav.map((m) => ({ href: m.href, label: m.label, group: m.group ?? "More" }));
  const visible = [...coreNav, ...modules].filter((item) => !item.permission || can(item.permission));
  const groups = Array.from(new Set(visible.map((i) => i.group)));
  groups.sort((a, b) => {
    const left = GROUP_ORDER.indexOf(a);
    const right = GROUP_ORDER.indexOf(b);
    return (left === -1 ? 99 : left) - (right === -1 ? 99 : right);
  });
  return groups.map((group) => ({ group, items: visible.filter((i) => i.group === group) }));
}
