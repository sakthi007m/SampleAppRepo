"use client";

import Link from "next/link";
import { useState } from "react";
import { Card, Field, PageHeader, inputClass } from "@/components/ui";
import { CheckInCard, CorrectionForm, HistoryView, MonthlyView } from "@/components/modules/attendance-panels";
import { CorrectionApprovals, HolidaysPanel, MyCorrections } from "@/components/modules/attendance-requests";
import { ActingBar, NeedActingEmployee, Tabs, useEmployeeContext } from "@/components/modules/shared";
import { fullName } from "@/lib/hooks";

type Tab = "today" | "month" | "history" | "requests" | "approvals" | "corrections" | "holidays";

export default function AttendancePage() {
  const ctx = useEmployeeContext();
  const [tab, setTab] = useState<Tab>("today");
  const [targetId, setTargetId] = useState("");

  return (
    <>
      <PageHeader title="Attendance" subtitle="Check in and out, review your month, and manage corrections." />
      <ActingBar ctx={ctx} />
      <div className="mb-4 flex justify-end">
        <Link href="/attendance/report" className="text-sm font-medium text-indigo-700 hover:underline">
          Attendance report (managers) →
        </Link>
      </div>
      <Tabs
        label="Attendance sections"
        value={tab}
        onChange={setTab}
        tabs={[
          { id: "today", label: "Today" },
          { id: "month", label: "Monthly" },
          { id: "history", label: "History" },
          { id: "requests", label: "My corrections" },
          { id: "approvals", label: "Approvals (manager)" },
          { id: "corrections", label: "Direct correction (manager)" },
          { id: "holidays", label: "Holidays" },
        ]}
      />
      {tab !== "corrections" && tab !== "holidays" && !ctx.actingId && <NeedActingEmployee what="see attendance" />}
      {tab === "today" && ctx.actingId && <CheckInCard key={ctx.actingId} employeeId={ctx.actingId} />}
      {tab === "month" && ctx.actingId && <MonthlyView key={ctx.actingId} employeeId={ctx.actingId} />}
      {tab === "history" && ctx.actingId && <HistoryView key={ctx.actingId} employeeId={ctx.actingId} />}
      {tab === "requests" && ctx.actingId && <MyCorrections key={ctx.actingId} ctx={ctx} employeeId={ctx.actingId} />}
      {tab === "approvals" && ctx.actingId && <CorrectionApprovals key={ctx.actingId} ctx={ctx} />}
      {tab === "holidays" && <HolidaysPanel />}
      {tab === "corrections" && (
        <div className="space-y-4">
          <Card>
            <Field label="Employee whose record to correct" htmlFor="corr-employee">
              <select id="corr-employee" className={inputClass} value={targetId} onChange={(e) => setTargetId(e.target.value)}>
                <option value="">Select an employee…</option>
                {ctx.employees.map((e) => (
                  <option key={e.id} value={e.id}>
                    {fullName(e)} ({e.code})
                  </option>
                ))}
              </select>
            </Field>
          </Card>
          {targetId ? <CorrectionForm key={targetId} employeeId={targetId} /> : <NeedActingEmployee what="correct a record, choose the employee above (this tab uses the employee selector above)" />}
        </div>
      )}
    </>
  );
}
