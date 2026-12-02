import { get, post, send, toPaged, type Paged } from "./http";

export type OpeningStatus = "Draft" | "Open" | "Closed";
export type ApplicationStage = "Applied" | "Screening" | "Interviewing" | "Offered" | "Hired" | "Rejected" | "Withdrawn";
export type InterviewStatus = "Scheduled" | "Completed" | "Cancelled";

export const pipelineStages: ApplicationStage[] = ["Applied", "Screening", "Interviewing", "Offered", "Hired", "Rejected", "Withdrawn"];

/** Mirrors RecruitmentRules; Hired is reached only through accept-offer. */
export const stageTransitions: Record<ApplicationStage, ApplicationStage[]> = {
  Applied: ["Screening", "Rejected", "Withdrawn"],
  Screening: ["Interviewing", "Rejected", "Withdrawn"],
  Interviewing: ["Offered", "Rejected", "Withdrawn"],
  Offered: ["Rejected", "Withdrawn"],
  Hired: [],
  Rejected: [],
  Withdrawn: [],
};

export interface JobOpening {
  id: string;
  title: string;
  description: string | null;
  departmentId: string;
  designationId: string | null;
  positions: number;
  openedOn: string;
  closedOn: string | null;
  status: OpeningStatus;
}

export interface Candidate {
  id: string;
  firstName: string;
  lastName: string;
  email: string;
  phone: string | null;
  resumeUrl: string | null;
}

export interface JobApplication {
  id: string;
  jobOpeningId: string;
  jobTitle: string;
  candidateId: string;
  candidateName: string;
  candidateEmail: string;
  appliedAt: string;
  status: ApplicationStage;
}

export interface Interview {
  id: string;
  jobApplicationId: string;
  interviewerId: string;
  scheduledAt: string;
  status: InterviewStatus;
  score: number | null;
  feedback: string | null;
  durationMinutes: number;
}

export type OfferStatus = "Draft" | "Extended" | "Accepted" | "Declined" | "Expired" | "Withdrawn";

export interface Offer {
  id: string;
  jobApplicationId: string;
  salary: number;
  currency: string;
  startDate: string;
  expiresOn: string;
  status: OfferStatus;
}

export type OnboardingStatus = "Pending" | "Completed" | "Skipped";

export interface OnboardingTask {
  id: string;
  checklistId: string;
  employeeId: string;
  title: string;
  description: string | null;
  assigneeId: string | null;
  dueDate: string | null;
  status: OnboardingStatus;
  completedAt: string | null;
  isOverdue: boolean;
}

export interface RecruitmentDocument {
  id: string;
  candidateId: string | null;
  employeeId: string | null;
  documentType: string;
  fileName: string;
  storageReference: string;
  contentType: string | null;
  sizeBytes: number | null;
  uploadedById: string | null;
  createdAt: string;
}

export interface DocumentInput {
  documentType: string;
  fileName: string;
  storageReference: string;
  contentType: string | null;
  sizeBytes: number | null;
}

export interface OfferAcceptance {
  application: JobApplication;
  employee: { id: string; code: string; email: string; firstName: string; lastName: string; hireDate: string };
  created: boolean;
  offerId: string | null;
  onboardingChecklistId: string | null;
}

export interface OpeningInput {
  title: string;
  description?: string | null;
  departmentId: string;
  designationId?: string | null;
  positions: number;
}

export interface CandidateInput {
  firstName: string;
  lastName: string;
  email: string;
  phone?: string | null;
  resumeUrl?: string | null;
}

export interface AcceptOfferInput {
  designationId?: string | null;
  managerId?: string | null;
  hireDate?: string | null;
  employeeCode?: string | null;
}

const base = "/api/recruitment";

async function paged<T>(path: string, params: Record<string, string | number>, page: number, pageSize: number): Promise<Paged<T>> {
  return toPaged(await get<Paged<T> | T[]>(path, { ...params, page, pageSize }), page, pageSize);
}

export const recruitmentApi = {
  openings: (status: string, search: string, page: number, pageSize: number) =>
    paged<JobOpening>(`${base}/job-openings`, { status, search }, page, pageSize),
  createOpening: (input: OpeningInput) => post<JobOpening>(`${base}/job-openings`, input),
  openOpening: (id: string) => post<JobOpening>(`${base}/job-openings/${id}/open`),
  closeOpening: (id: string) => post<JobOpening>(`${base}/job-openings/${id}/close`),

  candidates: (search: string, page: number, pageSize: number) => paged<Candidate>(`${base}/candidates`, { search }, page, pageSize),
  createCandidate: (input: CandidateInput) => post<Candidate>(`${base}/candidates`, input),

  applications: (jobOpeningId: string, page: number, pageSize: number) =>
    paged<JobApplication>(`${base}/applications`, { jobOpeningId }, page, pageSize),
  apply: (jobOpeningId: string, candidateId: string) => post<JobApplication>(`${base}/applications`, { jobOpeningId, candidateId }),
  async advance(id: string, status: ApplicationStage): Promise<JobApplication> {
    return (await send<JobApplication>("POST", `${base}/applications/${id}/advance`, { body: { status } })).data;
  },
  withdraw: (id: string) => post<JobApplication>(`${base}/applications/${id}/withdraw`),
  acceptOffer: (id: string, input: AcceptOfferInput) => post<OfferAcceptance>(`${base}/applications/${id}/accept-offer`, input),

  interviews: (status: string, page: number, pageSize: number) => paged<Interview>(`${base}/interviews`, { status }, page, pageSize),
  schedule: (jobApplicationId: string, interviewerId: string, scheduledAt: string, durationMinutes: number) =>
    post<Interview>(`${base}/interviews`, { jobApplicationId, interviewerId, scheduledAt, durationMinutes }),
  complete: (id: string, score: number, feedback: string | null) => post<Interview>(`${base}/interviews/${id}/complete`, { score, feedback }),
  cancel: (id: string) => post<Interview>(`${base}/interviews/${id}/cancel`),

  offers: (status: string, page: number, pageSize: number) => paged<Offer>(`${base}/offers`, { status }, page, pageSize),
  createOffer: (input: { jobApplicationId: string; salary: number; currency: string; startDate: string; expiresOn: string }) =>
    post<Offer>(`${base}/offers`, input),
  offerAction: (id: string, action: "extend" | "decline" | "expire" | "withdraw") => post<Offer>(`${base}/offers/${id}/${action}`),
  acceptOfferRow: (id: string, input: AcceptOfferInput) => post<OfferAcceptance>(`${base}/offers/${id}/accept`, input),

  onboardingTasks: (status: string, overdue: boolean, page: number, pageSize: number) =>
    paged<OnboardingTask>(`${base}/onboarding/tasks`, { status, overdue: overdue ? "true" : "" }, page, pageSize),
  onboardingAction: (id: string, action: "complete" | "skip") => post<OnboardingTask>(`${base}/onboarding/tasks/${id}/${action}`),

  documents: (kind: "candidates" | "employees", ownerId: string) => get<RecruitmentDocument[]>(`${base}/${kind}/${ownerId}/documents`),
  addDocument: (kind: "candidates" | "employees", ownerId: string, input: DocumentInput) =>
    post<RecruitmentDocument>(`${base}/${kind}/${ownerId}/documents`, input),
  async deleteDocument(id: string): Promise<void> {
    await send<void>("DELETE", `${base}/documents/${id}`);
  },
};
