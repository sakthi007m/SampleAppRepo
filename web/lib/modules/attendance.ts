import { ApiError } from "@/lib/api";
import { get, post, send, toPaged, type Paged } from "./http";

export type AttendanceStatus = "Present" | "Absent" | "HalfDay" | "Remote";
export const attendanceStatuses: AttendanceStatus[] = ["Present", "Absent", "HalfDay", "Remote"];

export interface AttendanceDay {
  id: string;
  employeeId: string;
  date: string;
  checkIn: string | null;
  checkOut: string | null;
  status: AttendanceStatus;
  workingHours: number | null;
  overtimeHours: number | null;
  isWeekend: boolean;
  isOpen: boolean;
  isHoliday: boolean;
}

export interface AttendanceMonthly {
  employeeId: string;
  year: number;
  month: number;
  daysRecorded: number;
  weekendDaysWorked: number;
  openRecords: number;
  totalHours: number;
  overtimeHours: number;
  averageHoursPerDay: number;
  statusCounts: Record<string, number>;
  holidaysWorked: number;
}

export interface AttendanceReportRow {
  employeeId: string;
  employeeCode: string;
  employeeName: string;
  departmentId: string;
  date: string;
  checkIn: string | null;
  checkOut: string | null;
  status: AttendanceStatus;
  workingHours: number | null;
  overtimeHours: number | null;
}

export type CorrectionStatus = "Pending" | "Approved" | "Rejected";

export interface CorrectionRequest {
  id: string;
  employeeId: string;
  attendanceRecordId: string | null;
  date: string;
  requestedCheckIn: string | null;
  requestedCheckOut: string | null;
  reason: string;
  status: CorrectionStatus;
  reviewerId: string | null;
  reviewNote: string | null;
  reviewedAt: string | null;
  createdAt: string;
}

export interface Holiday {
  id: string;
  date: string;
  name: string;
  location: string | null;
}

export interface HolidayInput {
  date: string;
  name: string;
  location: string | null;
}

export interface CorrectionInput {
  checkIn?: string | null;
  checkOut?: string | null;
  status?: AttendanceStatus | null;
  reason: string;
}

export const attendanceApi = {
  checkIn: (employeeId: string) => post<AttendanceDay>("/api/attendance/check-in", { employeeId }),
  checkOut: (employeeId: string) => post<AttendanceDay>("/api/attendance/check-out", { employeeId }),

  /** Returns null when nothing is recorded for the day (the API answers 404). */
  async daily(employeeId: string, date?: string): Promise<AttendanceDay | null> {
    try {
      return await get<AttendanceDay>(`/api/attendance/${employeeId}/daily`, { date });
    } catch (cause) {
      if (cause instanceof ApiError && cause.status === 404) return null;
      throw cause;
    }
  },

  monthly: (employeeId: string, year: number, month: number) =>
    get<AttendanceMonthly>(`/api/attendance/${employeeId}/monthly`, { year, month }),

  async history(employeeId: string, from: string, to: string, page: number, pageSize: number): Promise<Paged<AttendanceDay>> {
    const raw = await get<Paged<AttendanceDay> | AttendanceDay[]>(`/api/attendance/${employeeId}/history`, {
      from,
      to,
      page,
      pageSize,
    });
    return toPaged(raw, page, pageSize);
  },

  requestCorrection: (input: { employeeId: string; date: string; requestedCheckIn: string | null; requestedCheckOut: string | null; reason: string }) =>
    post<CorrectionRequest>("/api/attendance/corrections", input),
  async corrections(employeeId: string, status: string, page: number, pageSize: number): Promise<Paged<CorrectionRequest>> {
    const raw = await get<Paged<CorrectionRequest> | CorrectionRequest[]>("/api/attendance/corrections", { employeeId, status, page, pageSize });
    return toPaged(raw, page, pageSize);
  },
  approveCorrection: (id: string, reviewerId: string, note: string | null) =>
    post<CorrectionRequest>(`/api/attendance/corrections/${id}/approve`, { reviewerId, note }),
  rejectCorrection: (id: string, reviewerId: string, note: string) =>
    post<CorrectionRequest>(`/api/attendance/corrections/${id}/reject`, { reviewerId, note }),

  holidays: (year: number) => get<Holiday[]>("/api/holidays", { year }),
  createHoliday: (input: HolidayInput) => post<Holiday>("/api/holidays", input),
  async deleteHoliday(id: string): Promise<void> {
    await send<void>("DELETE", `/api/holidays/${id}`);
  },

  async correct(recordId: string, input: CorrectionInput): Promise<AttendanceDay> {
    return (await send<AttendanceDay>("POST", `/api/attendance/records/${recordId}/correction`, { body: input })).data;
  },

  async report(from: string, to: string, departmentId: string, page: number, pageSize: number): Promise<Paged<AttendanceReportRow>> {
    const raw = await get<Paged<AttendanceReportRow> | AttendanceReportRow[]>("/api/attendance/report", {
      from,
      to,
      departmentId,
      page,
      pageSize,
    });
    return toPaged(raw, page, pageSize);
  },

  reportCsvUrl(from: string, to: string, departmentId: string): string {
    const params = new URLSearchParams({ from, to, format: "csv" });
    if (departmentId) params.set("departmentId", departmentId);
    return `/api/attendance/report?${params.toString()}`;
  },
};
