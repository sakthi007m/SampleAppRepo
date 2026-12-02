"use client";

import { useState, type FormEvent } from "react";
import { useToast } from "@/components/toast";
import { Button, Card, EmptyState, ErrorAlert, Field, Spinner, inputClass } from "@/components/ui";
import { notificationApi, type NotificationPreference } from "@/lib/modules/notifications";
import { useDepsQuery } from "@/lib/modules/use-module-query";

const channels = [
  { key: "inAppEnabled", label: "In-app" },
  { key: "emailEnabled", label: "Email" },
  { key: "pushEnabled", label: "Push" },
] as const;

function PreferenceRow({ pref, onSaved }: { pref: NotificationPreference; onSaved: () => void }) {
  const toast = useToast();
  const [draft, setDraft] = useState(pref);
  const [busy, setBusy] = useState(false);
  const dirty = channels.some((c) => draft[c.key] !== pref[c.key]);

  async function save() {
    setBusy(true);
    try {
      await notificationApi.savePreference(draft);
      toast.success(`Preferences saved for ${pref.type === "*" ? "all types" : pref.type}.`);
      onSaved();
    } catch (cause) {
      toast.error(cause);
    } finally {
      setBusy(false);
    }
  }

  return (
    <li className="flex flex-wrap items-center justify-between gap-3 py-3">
      <span className="text-sm font-medium text-slate-800">{pref.type === "*" ? "All other types (default)" : pref.type}</span>
      <div className="flex flex-wrap items-center gap-4">
        {channels.map((c) => (
          <label key={c.key} className="inline-flex items-center gap-2 text-sm text-slate-700">
            <input type="checkbox" checked={draft[c.key]} onChange={(e) => setDraft({ ...draft, [c.key]: e.target.checked })} />
            {c.label}
          </label>
        ))}
        <Button variant="secondary" disabled={!dirty || busy} onClick={save} aria-label={`Save preferences for ${pref.type}`}>
          Save
        </Button>
      </div>
    </li>
  );
}

export function NotificationPreferences() {
  const toast = useToast();
  const q = useDepsQuery(() => notificationApi.preferences(), []);
  const [newType, setNewType] = useState("");
  const [typeError, setTypeError] = useState<string | null>(null);

  async function addType(event: FormEvent) {
    event.preventDefault();
    const type = newType.trim();
    if (type === "" || type.length > 100) return setTypeError("Enter a type or prefix such as \"expense.\" (max 100 characters).");
    if (q.data?.some((p) => p.type === type)) return setTypeError("That type already has preferences.");
    setTypeError(null);
    try {
      await notificationApi.savePreference({ type, inAppEnabled: true, emailEnabled: false, pushEnabled: false });
      setNewType("");
      q.reload();
    } catch (cause) {
      toast.error(cause);
    }
  }

  return (
    <Card title="Delivery preferences">
      <p className="mb-3 text-sm text-slate-500">
        Choose how each notification type reaches you. If nothing is stored, only in-app notifications are delivered.
      </p>
      {q.loading && !q.data && <Spinner />}
      {q.error && <ErrorAlert error={q.error} onRetry={q.reload} />}
      {q.data && q.data.length === 0 && <EmptyState message="No saved preferences; defaults apply (in-app only)." />}
      {q.data && q.data.length > 0 && (
        <ul className="divide-y divide-slate-100">
          {q.data.map((p) => (
            <PreferenceRow key={`${p.type}-${p.inAppEnabled}-${p.emailEnabled}-${p.pushEnabled}`} pref={p} onSaved={q.reload} />
          ))}
        </ul>
      )}
      <form onSubmit={addType} noValidate className="mt-4 flex flex-wrap items-end gap-3">
        <div className="min-w-56 flex-1">
          <Field label="Add a type or prefix" htmlFor="pref-type" error={typeError}>
            <input id="pref-type" maxLength={100} className={inputClass} value={newType} onChange={(e) => setNewType(e.target.value)} />
          </Field>
        </div>
        <Button type="submit" variant="secondary">
          Add
        </Button>
      </form>
    </Card>
  );
}
