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
