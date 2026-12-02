"use client";

import Link from "next/link";
import { useState } from "react";
import { api } from "@/lib/api";
import { useQuery } from "@/lib/hooks";
import { Card, EmptyState, ErrorAlert, Field, PageHeader, Spinner, StatusBadge, Table, cellClass, inputClass } from "@/components/ui";
import { Pager } from "@/components/modules/shared";
import { attendanceApi } from "@/lib/modules/attendance";
import { formatDate, formatHours, formatTime, todayIso } from "@/lib/modules/format";
import { useDepsQuery } from "@/lib/modules/use-module-query";

const MAX_RANGE_DAYS = 366;

function daysBetween(from: string, to: string): number {
  return (Date.parse(to) - Date.parse(from)) / 86_400_000;
}

export default function AttendanceReportPage() {
  const departments = useQuery(api.listDepartments);
  const [from, setFrom] = useState(() => `${todayIso().slice(0, 8)}01`);
  const [to, setTo] = useState(todayIso);
  const [departmentId, setDepartmentId] = useState("");
  const [page, setPage] = useState(1);

  let rangeError: string | null = null;
  if (!from || !to) rangeError = "Both dates are required.";
  else if (to < from) rangeError = "The end date must not be before the start date.";
  else if (daysBetween(from, to) > MAX_RANGE_DAYS) rangeError = `The range cannot exceed ${MAX_RANGE_DAYS} days.`;

  const report = useDepsQuery(
    () => (rangeError ? Promise.resolve(null) : attendanceApi.report(from, to, departmentId, page, 25)),
    [from, to, departmentId, page, rangeError],
  );

  return (
    <>
      <PageHeader title="Attendance report" subtitle="Manager view across employees. Requires a manager role when authentication is on." />
      <Link href="/attendance" className="mb-4 inline-block text-sm font-medium text-indigo-700 hover:underline">
        ← Back to attendance
      </Link>
      <Card className="mb-6">
        <div className="grid gap-4 sm:grid-cols-3">
          <Field label="From" htmlFor="rep-from" error={rangeError}>
            <input id="rep-from" type="date" className={inputClass} value={from} onChange={(e) => { setFrom(e.target.value); setPage(1); }} />
          </Field>
          <Field label="To" htmlFor="rep-to">
            <input id="rep-to" type="date" className={inputClass} value={to} onChange={(e) => { setTo(e.target.value); setPage(1); }} />
          </Field>
          <Field label="Department" htmlFor="rep-dept">
            <select id="rep-dept" className={inputClass} value={departmentId} onChange={(e) => { setDepartmentId(e.target.value); setPage(1); }}>
              <option value="">All departments</option>
              {departments.data?.map((d) => (
                <option key={d.id} value={d.id}>
                  {d.name}
                </option>
              ))}
            </select>
          </Field>
        </div>
        {!rangeError && (
          <a
            href={attendanceApi.reportCsvUrl(from, to, departmentId)}
            download
            className="mt-4 inline-block rounded-lg border border-slate-300 bg-white px-3.5 py-2 text-sm font-medium text-slate-700 hover:bg-slate-50"
          >
            Download CSV
          </a>
        )}
      </Card>
      <Card>
        {report.loading && <Spinner />}
        {report.error && <ErrorAlert error={report.error} onRetry={report.reload} />}
        {report.data &&
          (report.data.items.length === 0 ? (
            <EmptyState message="No attendance records match these filters." />
          ) : (
            <>
              <Table headers={["Employee", "Date", "In", "Out", "Status", "Hours", "Overtime"]}>
                {report.data.items.map((r) => (
                  <tr key={`${r.employeeId}-${r.date}`}>
                    <td className={cellClass}>
                      {r.employeeName} <span className="text-xs text-slate-500">{r.employeeCode}</span>
                    </td>
                    <td className={cellClass}>{formatDate(r.date)}</td>
                    <td className={cellClass}>{formatTime(r.checkIn)}</td>
                    <td className={cellClass}>{formatTime(r.checkOut)}</td>
                    <td className={cellClass}>
                      <StatusBadge status={r.status} />
                    </td>
                    <td className={cellClass}>{formatHours(r.workingHours)}</td>
                    <td className={cellClass}>{formatHours(r.overtimeHours)}</td>
                  </tr>
                ))}
              </Table>
              <Pager page={report.data.page} pageSize={report.data.pageSize} total={report.data.total} onPage={setPage} />
            </>
          ))}
      </Card>
    </>
  );
}
