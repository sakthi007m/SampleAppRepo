"use client";

import { useState, type FormEvent } from "react";
import { describeError } from "@/lib/api";
import { useToast } from "@/components/toast";
import { Button, Card, EmptyState, ErrorAlert, Field, Spinner, StatusBadge, Table, cellClass, inputClass } from "@/components/ui";
import { formatDate, formatDateTime, formatMoney, humanize, todayIso } from "@/lib/modules/format";
import { recruitmentApi, type Offer, type OfferStatus, type RecruitmentDocument } from "@/lib/modules/recruitment";
import { useDepsQuery } from "@/lib/modules/use-module-query";
import { fullName } from "@/lib/hooks";
import { Dialog, FormErrors, Pager, type EmployeeContext } from "./shared";

const offerStatuses: OfferStatus[] = ["Draft", "Extended", "Accepted", "Declined", "Expired", "Withdrawn"];

function OfferForm({ onClose, onSaved }: { onClose: () => void; onSaved: () => void }) {
  const toast = useToast();
  const apps = useDepsQuery(() => recruitmentApi.applications("", 1, 100), []);
  const [applicationId, setApplicationId] = useState("");
  const [salary, setSalary] = useState("");
  const [currency, setCurrency] = useState("USD");
  const [startDate, setStartDate] = useState("");
  const [expiresOn, setExpiresOn] = useState("");
  const [errors, setErrors] = useState<string[]>([]);
  const [busy, setBusy] = useState(false);

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    const problems: string[] = [];
    const amount = Number(salary);
    if (applicationId === "") problems.push("Choose an application.");
    if (salary.trim() === "" || !Number.isFinite(amount) || amount < 0 || amount > 1_000_000_000) problems.push("Salary must be between 0 and 1,000,000,000.");
    if (!/^[A-Za-z]{3}$/.test(currency)) problems.push("Currency must be a 3-letter code.");
    if (startDate === "" || expiresOn === "") problems.push("Start date and expiry date are required.");
    else {
      if (expiresOn < todayIso()) problems.push("The expiry date cannot be in the past.");
      if (startDate < todayIso()) problems.push("The start date cannot be in the past.");
    }
    setErrors(problems);
    if (problems.length > 0) return;
    setBusy(true);
    try {
      await recruitmentApi.createOffer({ jobApplicationId: applicationId, salary: amount, currency: currency.toUpperCase(), startDate, expiresOn });
      toast.success("Offer drafted.");
      onSaved();
      onClose();
    } catch (cause) {
      const d = describeError(cause);
      setErrors([d.detail ?? d.title]);
    } finally {
      setBusy(false);
    }
  }

  return (
    <Dialog open title="New offer" onClose={onClose}>
      <form onSubmit={onSubmit} noValidate className="space-y-3">
        <Field label="Application" htmlFor="of-app">
          <select id="of-app" className={inputClass} value={applicationId} onChange={(e) => setApplicationId(e.target.value)}>
            <option value="">Select an application…</option>
            {apps.data?.items
              .filter((a) => a.status === "Interviewing" || a.status === "Offered")
              .map((a) => (
                <option key={a.id} value={a.id}>
                  {a.candidateName} – {a.jobTitle} ({a.status})
                </option>
              ))}
          </select>
        </Field>
        <div className="grid gap-3 sm:grid-cols-2">
          <Field label="Salary" htmlFor="of-salary">
            <input id="of-salary" inputMode="decimal" className={inputClass} value={salary} onChange={(e) => setSalary(e.target.value)} />
          </Field>
          <Field label="Currency" htmlFor="of-cur">
            <input id="of-cur" maxLength={3} className={inputClass} value={currency} onChange={(e) => setCurrency(e.target.value)} />
          </Field>
          <Field label="Start date" htmlFor="of-start">
            <input id="of-start" type="date" className={inputClass} value={startDate} onChange={(e) => setStartDate(e.target.value)} />
          </Field>
          <Field label="Expires on" htmlFor="of-exp">
            <input id="of-exp" type="date" className={inputClass} value={expiresOn} onChange={(e) => setExpiresOn(e.target.value)} />
          </Field>
        </div>
        <FormErrors errors={errors} />
        <div className="flex justify-end gap-2">
          <Button variant="secondary" onClick={onClose}>Cancel</Button>
          <Button type="submit" disabled={busy}>{busy ? "Saving…" : "Create offer"}</Button>
        </div>
      </form>
    </Dialog>
  );
}

const offerActions: Record<OfferStatus, { action: "extend" | "decline" | "expire" | "withdraw"; label: string }[]> = {
  Draft: [
    { action: "extend", label: "Extend" },
    { action: "withdraw", label: "Withdraw" },
  ],
  Extended: [
    { action: "decline", label: "Decline" },
    { action: "expire", label: "Expire" },
    { action: "withdraw", label: "Withdraw" },
  ],
  Accepted: [],
  Declined: [],
  Expired: [],
  Withdrawn: [],
};

const offerResult = { extend: "extended", decline: "declined", expire: "expired", withdraw: "withdrawn" } as const;

export function OffersTab({ ctx }: { ctx: EmployeeContext }) {
  const toast = useToast();
  const [status, setStatus] = useState("");
  const [page, setPage] = useState(1);
  const [creating, setCreating] = useState(false);
  const [accepting, setAccepting] = useState<Offer | null>(null);
  const q = useDepsQuery(() => recruitmentApi.offers(status, page, 20), [status, page]);
  const apps = useDepsQuery(() => recruitmentApi.applications("", 1, 100), []);

  const candidateOf = (applicationId: string) => apps.data?.items.find((a) => a.id === applicationId)?.candidateName ?? applicationId.slice(0, 8);

  async function act(offer: Offer, action: "extend" | "decline" | "expire" | "withdraw") {
    if (action !== "extend" && !window.confirm(`${humanize(action)} this offer for ${candidateOf(offer.jobApplicationId)}?`)) return;
    try {
      await recruitmentApi.offerAction(offer.id, action);
      toast.success(`Offer ${offerResult[action]}.`);
      q.reload();
    } catch (cause) {
      toast.error(cause);
    }
  }

  return (
    <Card title="Offers">
      <div className="mb-4 flex flex-wrap items-end justify-between gap-3">
        <div className="w-48">
          <Field label="Status" htmlFor="of-status">
            <select id="of-status" className={inputClass} value={status} onChange={(e) => { setStatus(e.target.value); setPage(1); }}>
              <option value="">All</option>
              {offerStatuses.map((s) => <option key={s}>{s}</option>)}
            </select>
          </Field>
        </div>
        <Button onClick={() => setCreating(true)}>New offer</Button>
      </div>
      {q.loading && !q.data && <Spinner />}
      {q.error && <ErrorAlert error={q.error} onRetry={q.reload} />}
      {q.data &&
        (q.data.items.length === 0 ? (
          <EmptyState message="No offers found." />
        ) : (
          <>
            <Table headers={["Candidate", "Salary", "Start", "Expires", "Status", "Actions"]}>
              {q.data.items.map((o) => (
                <tr key={o.id}>
                  <td className={cellClass}>{candidateOf(o.jobApplicationId)}</td>
                  <td className={cellClass}>{formatMoney(o.salary, o.currency)}</td>
                  <td className={cellClass}>{formatDate(o.startDate)}</td>
                  <td className={cellClass}>{formatDate(o.expiresOn)}</td>
                  <td className={cellClass}>
                    <StatusBadge status={o.status} />
                  </td>
                  <td className={cellClass}>
                    <div className="flex flex-wrap gap-2">
                      {o.status === "Extended" && <Button onClick={() => setAccepting(o)}>Accept &amp; convert</Button>}
                      {offerActions[o.status].map((a) => (
                        <Button key={a.action} variant={a.action === "extend" ? "secondary" : "danger"} onClick={() => act(o, a.action)}>
                          {a.label}
                        </Button>
                      ))}
                    </div>
                  </td>
                </tr>
              ))}
            </Table>
            <Pager page={q.data.page} pageSize={q.data.pageSize} total={q.data.total} onPage={setPage} />
          </>
        ))}
      {creating && <OfferForm onClose={() => setCreating(false)} onSaved={q.reload} />}
      {accepting && (
        <AcceptDialog offer={accepting} name={candidateOf(accepting.jobApplicationId)} ctx={ctx} onClose={() => setAccepting(null)} onSaved={q.reload} />
      )}
    </Card>
  );
}

function AcceptDialog({ offer, name, ctx, onClose, onSaved }: { offer: Offer; name: string; ctx: EmployeeContext; onClose: () => void; onSaved: () => void }) {
  const toast = useToast();
  const [managerId, setManagerId] = useState("");
  const [hireDate, setHireDate] = useState("");
  const [code, setCode] = useState("");
  const [confirmed, setConfirmed] = useState(false);
  const [errors, setErrors] = useState<string[]>([]);
  const [busy, setBusy] = useState(false);

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    const problems: string[] = [];
    if (!confirmed) problems.push("Confirm that you want to convert this candidate into an employee.");
    if (code.length > 30) problems.push("Employee code cannot exceed 30 characters.");
    setErrors(problems);
    if (problems.length > 0) return;
    setBusy(true);
    try {
      const result = await recruitmentApi.acceptOfferRow(offer.id, {
        managerId: managerId || null,
        hireDate: hireDate || null,
        employeeCode: code.trim() || null,
      });
      toast.success(`${result.employee.firstName} ${result.employee.lastName} is now employee ${result.employee.code}; onboarding checklist created.`);
      onSaved();
      onClose();
    } catch (cause) {
      const d = describeError(cause);
      setErrors([d.detail ?? d.title]);
    } finally {
      setBusy(false);
    }
  }

  return (
    <Dialog open title={`Accept offer – ${name}`} onClose={onClose}>
      <form onSubmit={onSubmit} noValidate className="space-y-3">
        <p className="text-sm text-slate-600">
          Accepting marks the application as Hired, creates an active employee and an onboarding checklist. The hire date defaults to the
          offer start date ({formatDate(offer.startDate)}).
        </p>
        <Field label="Manager (optional)" htmlFor="ao-mgr">
          <select id="ao-mgr" className={inputClass} value={managerId} onChange={(e) => setManagerId(e.target.value)}>
            <option value="">None</option>
            {ctx.employees.map((e) => <option key={e.id} value={e.id}>{fullName(e)}</option>)}
          </select>
        </Field>
        <Field label="Hire date (optional)" htmlFor="ao-hire">
          <input id="ao-hire" type="date" className={inputClass} value={hireDate} onChange={(e) => setHireDate(e.target.value)} />
        </Field>
        <Field label="Employee code (optional)" htmlFor="ao-code">
          <input id="ao-code" maxLength={30} className={inputClass} value={code} onChange={(e) => setCode(e.target.value)} />
        </Field>
        <label className="flex items-start gap-2 text-sm text-slate-700">
          <input type="checkbox" className="mt-1" checked={confirmed} onChange={(e) => setConfirmed(e.target.checked)} />
          I confirm converting this candidate into an employee.
        </label>
        <FormErrors errors={errors} />
        <div className="flex justify-end gap-2">
          <Button variant="secondary" onClick={onClose}>Cancel</Button>
          <Button type="submit" disabled={busy}>{busy ? "Converting…" : "Accept and convert"}</Button>
        </div>
      </form>
    </Dialog>
  );
}

export function OnboardingTab({ ctx }: { ctx: EmployeeContext }) {
  const toast = useToast();
  const [status, setStatus] = useState("Pending");
  const [overdue, setOverdue] = useState(false);
  const [page, setPage] = useState(1);
  const q = useDepsQuery(() => recruitmentApi.onboardingTasks(status, overdue, page, 20), [status, overdue, page]);

  async function act(id: string, action: "complete" | "skip") {
    try {
      await recruitmentApi.onboardingAction(id, action);
      toast.success(action === "complete" ? "Task completed." : "Task skipped.");
      q.reload();
    } catch (cause) {
      toast.error(cause);
    }
  }

  return (
    <Card title="Onboarding tasks">
      <div className="mb-4 flex flex-wrap items-end gap-4">
        <div className="w-48">
          <Field label="Status" htmlFor="ob-status">
            <select id="ob-status" className={inputClass} value={status} onChange={(e) => { setStatus(e.target.value); setPage(1); }}>
              <option value="">All</option>
              {["Pending", "Completed", "Skipped"].map((s) => <option key={s}>{s}</option>)}
            </select>
          </Field>
        </div>
        <label className="inline-flex items-center gap-2 pb-2 text-sm text-slate-700">
          <input type="checkbox" checked={overdue} onChange={(e) => { setOverdue(e.target.checked); setPage(1); }} />
          Overdue only
        </label>
      </div>
      {q.loading && !q.data && <Spinner />}
      {q.error && <ErrorAlert error={q.error} onRetry={q.reload} />}
      {q.data &&
        (q.data.items.length === 0 ? (
          <EmptyState message="No onboarding tasks found." />
        ) : (
          <>
            <Table headers={["Task", "New hire", "Assignee", "Due", "Status", "Actions"]}>
              {q.data.items.map((t) => (
                <tr key={t.id}>
                  <td className={cellClass}>
                    {t.title}
                    {t.description && <p className="max-w-64 truncate text-xs text-slate-500">{t.description}</p>}
                  </td>
                  <td className={cellClass}>{ctx.nameOf(t.employeeId)}</td>
                  <td className={cellClass}>{t.assigneeId ? ctx.nameOf(t.assigneeId) : "—"}</td>
                  <td className={cellClass}>
                    {t.dueDate ? formatDate(t.dueDate) : "—"}
                    {t.isOverdue && <span className="ml-1 text-xs font-medium text-red-600">overdue</span>}
                  </td>
                  <td className={cellClass}>
                    {t.status}
                    {t.completedAt && <p className="text-xs text-slate-500">{formatDateTime(t.completedAt)}</p>}
                  </td>
                  <td className={cellClass}>
                    {t.status === "Pending" && (
                      <div className="flex gap-2">
                        <Button onClick={() => act(t.id, "complete")}>Complete</Button>
                        <Button variant="secondary" onClick={() => act(t.id, "skip")}>Skip</Button>
                      </div>
                    )}
                  </td>
                </tr>
              ))}
            </Table>
            <Pager page={q.data.page} pageSize={q.data.pageSize} total={q.data.total} onPage={setPage} />
          </>
        ))}
    </Card>
  );
}

export function DocumentsTab({ ctx }: { ctx: EmployeeContext }) {
  const toast = useToast();
  const [kind, setKind] = useState<"candidates" | "employees">("candidates");
  const [ownerId, setOwnerId] = useState("");
  const candidates = useDepsQuery(() => recruitmentApi.candidates("", 1, 100), []);
  const docs = useDepsQuery(() => (ownerId ? recruitmentApi.documents(kind, ownerId) : Promise.resolve([] as RecruitmentDocument[])), [kind, ownerId]);
  const [type, setType] = useState("");
  const [fileName, setFileName] = useState("");
  const [reference, setReference] = useState("");
  const [errors, setErrors] = useState<string[]>([]);

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    const problems: string[] = [];
    if (ownerId === "") problems.push("Choose who the document belongs to.");
    if (type.trim() === "" || type.length > 50) problems.push("Document type is required (max 50 characters).");
    if (fileName.trim() === "" || fileName.length > 260) problems.push("File name is required (max 260 characters).");
    if (reference.trim() === "" || reference.length > 500) problems.push("Storage reference is required (max 500 characters).");
    setErrors(problems);
    if (problems.length > 0) return;
    try {
      await recruitmentApi.addDocument(kind, ownerId, {
        documentType: type.trim(),
        fileName: fileName.trim(),
        storageReference: reference.trim(),
        contentType: null,
        sizeBytes: null,
      });
      toast.success("Document recorded.");
      setType("");
      setFileName("");
      setReference("");
      docs.reload();
    } catch (cause) {
      const d = describeError(cause);
      setErrors([d.detail ?? d.title]);
    }
  }

  async function remove(doc: RecruitmentDocument) {
    if (!window.confirm(`Remove the record for "${doc.fileName}"?`)) return;
    try {
      await recruitmentApi.deleteDocument(doc.id);
      toast.success("Document record removed.");
      docs.reload();
    } catch (cause) {
      toast.error(cause);
    }
  }

  return (
    <Card title="Documents">
      <p className="mb-4 text-sm text-slate-500">
        Only metadata is stored. The file itself lives in external storage and is referenced by its storage reference.
      </p>
      <div className="mb-4 grid gap-3 sm:grid-cols-2">
        <Field label="Belongs to" htmlFor="doc-kind">
          <select id="doc-kind" className={inputClass} value={kind} onChange={(e) => { setKind(e.target.value as "candidates" | "employees"); setOwnerId(""); }}>
            <option value="candidates">Candidate</option>
            <option value="employees">Employee</option>
          </select>
        </Field>
        <Field label={kind === "candidates" ? "Candidate" : "Employee"} htmlFor="doc-owner">
          <select id="doc-owner" className={inputClass} value={ownerId} onChange={(e) => setOwnerId(e.target.value)}>
            <option value="">Select…</option>
            {kind === "candidates"
              ? candidates.data?.items.map((c) => <option key={c.id} value={c.id}>{c.firstName} {c.lastName}</option>)
              : ctx.employees.map((e) => <option key={e.id} value={e.id}>{fullName(e)}</option>)}
          </select>
        </Field>
      </div>
      {ownerId && docs.loading && !docs.data && <Spinner />}
      {docs.error && <ErrorAlert error={docs.error} onRetry={docs.reload} />}
      {ownerId && docs.data &&
        (docs.data.length === 0 ? (
          <EmptyState message="No documents recorded." />
        ) : (
          <Table headers={["Type", "File", "Reference", "Added", "Actions"]}>
            {docs.data.map((d) => (
              <tr key={d.id}>
                <td className={cellClass}>{d.documentType}</td>
                <td className={cellClass}>{d.fileName}</td>
                <td className={`${cellClass} max-w-64 truncate`}>{d.storageReference}</td>
                <td className={cellClass}>{formatDate(d.createdAt)}</td>
                <td className={cellClass}>
                  <Button variant="danger" onClick={() => remove(d)} aria-label={`Remove ${d.fileName}`}>Remove</Button>
                </td>
              </tr>
            ))}
          </Table>
        ))}
      {ownerId && (
        <form onSubmit={onSubmit} noValidate className="mt-5 grid gap-3 border-t border-slate-200 pt-4 sm:grid-cols-3">
          <Field label="Document type" htmlFor="doc-type">
            <input id="doc-type" maxLength={50} className={inputClass} value={type} onChange={(e) => setType(e.target.value)} />
          </Field>
          <Field label="File name" htmlFor="doc-file">
            <input id="doc-file" maxLength={260} className={inputClass} value={fileName} onChange={(e) => setFileName(e.target.value)} />
          </Field>
          <Field label="Storage reference" htmlFor="doc-ref">
            <input id="doc-ref" maxLength={500} className={inputClass} value={reference} onChange={(e) => setReference(e.target.value)} />
          </Field>
          <div className="sm:col-span-3">
            <FormErrors errors={errors} />
            <Button type="submit">Record document</Button>
          </div>
        </form>
      )}
    </Card>
  );
}
