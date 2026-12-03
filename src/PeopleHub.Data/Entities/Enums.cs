namespace PeopleHub.Data.Entities;

// All enums are persisted as strings (see ConfigurationExtensions.StringEnum).
public enum EmployeeStatus { Active, OnLeave, Terminated }
public enum AttendanceStatus { Present, Absent, HalfDay, Remote }
public enum LeaveRequestStatus { Pending, Approved, Rejected, Cancelled }
public enum ProjectStatus { Planned, Active, OnHold, Completed, Cancelled }
public enum WorkItemStatus { Todo, InProgress, Done, Blocked, InReview, Cancelled }
public enum TaskPriority { Low, Medium, High, Critical }
public enum TimesheetStatus { Draft, Submitted, Approved, Rejected }
public enum PayrollRunStatus { Draft, Processing, Completed, Cancelled }
public enum PayslipStatus { Draft, Issued, Paid }
public enum ReviewStatus { Draft, Submitted, Acknowledged }
public enum GoalStatus { NotStarted, InProgress, Completed, Cancelled }
public enum JobOpeningStatus { Draft, Open, Closed }
public enum ApplicationStatus { Applied, Screening, Interviewing, Offered, Hired, Rejected, Withdrawn }
public enum InterviewStatus { Scheduled, Completed, Cancelled }
public enum ExpenseStatus { Draft, Submitted, Approved, Rejected, Reimbursed }
public enum AssetStatus { Available, Assigned, InRepair, Retired }
public enum AttendanceCorrectionStatus { Pending, Approved, Rejected }
public enum OfferStatus { Draft, Extended, Accepted, Declined, Expired, Withdrawn }
public enum OnboardingTaskStatus { Pending, Completed, Skipped }
public enum CustomFieldEntityType { Employee, Project, Asset }
public enum CustomFieldDataType { Text, Number, Date, Boolean }
public enum WorkflowModuleType { Leave, Expense, Payroll, Recruitment }
public enum WorkflowApproverType { Role, SpecificEmployee }
public enum WorkflowInstanceStatus { Pending, Approved, Rejected }
public enum WorkflowStepStatus { Pending, Approved, Rejected, Skipped }
public enum ReportSourceModule { Employees, Attendance, Leave, Expenses, Payroll, Performance }
public enum ReportExportFormat { Csv, Xlsx }
public enum BenefitPlanType { Health, Dental, Vision, Life, Retirement, Other }
public enum BenefitEnrollmentStatus { Active, Waived, Terminated }
public enum HelpdeskCaseStatus { Open, InProgress, Resolved, Closed }
public enum HelpdeskCasePriority { Low, Medium, High, Urgent }
public enum SurveyStatus { Draft, Open, Closed }
public enum SurveyQuestionType { Rating, Text, Enps }
