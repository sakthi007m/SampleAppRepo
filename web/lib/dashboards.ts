export interface PendingApprovals {
  leave: number;
  timesheets: number;
  expenses: number;
  total: number;
}

export interface HrDashboard {
  asOf: string;
  totalEmployees: number;
  activeEmployees: number;
  newJoinersLast30Days: number;
  employeesOnLeaveToday: number;
  pendingApprovals: PendingApprovals;
  departmentDistribution: { departmentId: string; department: string; headcount: number }[];
  attendanceTrend: { date: string; present: number; remote: number; halfDay: number; absent: number }[];
  pendingOnboardingTasks: number;
  overdueOnboardingTasks: number;
}

export interface EmployeeDashboard {
  employeeId: string;
  asOf: string;
  attendance: { status: string; checkIn: string | null; checkOut: string | null } | null;
  leaveBalances: { leaveTypeId: string; leaveType: string; balance: number; used: number }[];
  openTaskCount: number;
  openTasks: { id: string; title: string; projectId: string; status: string; dueDate: string | null }[];
  draftTimesheets: number;
  submittedTimesheets: number;
  latestPayslip: { payslipId: string; periodStart: string; periodEnd: string; status: string; net: number | null } | null;
  unreadNotifications: number;
  upcomingHolidays: { date: string; name: string; location: string | null }[] | null;
}

export interface ManagerDashboard {
  managerId: string;
  asOf: string;
  teamMembers: number;
  attendanceToday: { present: number; remote: number; halfDay: number; absent: number; notRecorded: number };
  pendingApprovals: PendingApprovals;
  projects: { projectId: string; code: string; name: string; status: string; totalTasks: number; doneTasks: number; percentComplete: number }[];
  totalTasks: number;
  completedTasks: number;
  taskCompletionPercent: number;
}

export interface FinanceDashboard {
  asOf: string;
  latestRun: {
    id: string;
    periodStart: string;
    periodEnd: string;
    status: string;
    totalGross: number;
    totalNet: number;
    payslipCount: number;
    paidPayslips: number;
  } | null;
  pendingPayrollApprovals: number;
  expensesAwaitingApproval: number;
  expenseReimbursementsPending: { currency: string; count: number; total: number }[];
}
