"use client";

import { useState } from "react";
import { useAuth } from "@/components/auth-provider";
import { EmployeePanel, FinancePanel, HrPanel, ManagerPanel } from "@/components/dashboards";
import { EmptyState, PageHeader } from "@/components/ui";

type TabId = "hr" | "finance" | "manager" | "me";

export default function DashboardPage() {
  const { role, can, employeeId } = useAuth();
  const [chosen, setChosen] = useState<TabId | null>(null);

  const tabs: { id: TabId; label: string }[] = [];
  if (can("dashboards.hr.view")) tabs.push({ id: "hr", label: "HR" });
  if (can("dashboards.finance.view")) tabs.push({ id: "finance", label: "Finance" });
  if (can("timesheets.approve") && employeeId) tabs.push({ id: "manager", label: "My team" });
  if (employeeId) tabs.push({ id: "me", label: "My dashboard" });

  const active = tabs.find((t) => t.id === chosen)?.id ?? tabs[0]?.id;

  return (
    <>
      <PageHeader title="Dashboard" subtitle={`Signed in as ${role}.`} />
      {tabs.length === 0 && <EmptyState message="Your account is not linked to an employee, so there is no dashboard to show." />}
      {tabs.length > 1 && (
        <div role="tablist" aria-label="Dashboards" className="mb-6 flex gap-2 border-b border-slate-200">
          {tabs.map((t) => (
            <button
              key={t.id}
              role="tab"
              type="button"
              aria-selected={active === t.id}
              onClick={() => setChosen(t.id)}
              className={`-mb-px border-b-2 px-4 py-2 text-sm font-medium ${active === t.id ? "border-indigo-600 text-indigo-700" : "border-transparent text-slate-600 hover:text-slate-900"}`}
            >
              {t.label}
            </button>
          ))}
        </div>
      )}
      {active === "hr" && <HrPanel />}
      {active === "finance" && <FinancePanel />}
      {active === "manager" && employeeId && <ManagerPanel managerId={employeeId} />}
      {active === "me" && employeeId && <EmployeePanel employeeId={employeeId} />}
    </>
  );
}
