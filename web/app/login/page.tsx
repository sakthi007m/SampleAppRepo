"use client";

import { useRouter } from "next/navigation";
import { useEffect, useState, type FormEvent } from "react";
import { useAuth } from "@/components/auth-provider";
import { useToast } from "@/components/toast";
import { Button, Card, ErrorAlert, Field, inputClass } from "@/components/ui";
import { describeError } from "@/lib/api";

export default function LoginPage() {
  const { ready, authEnabled, session, login } = useAuth();
  const router = useRouter();
  const toast = useToast();
  const [tenantSlug, setTenantSlug] = useState("");
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [errors, setErrors] = useState<{ tenantSlug?: string; email?: string; password?: string }>({});
  const [formError, setFormError] = useState<{ title: string; detail: string | null } | null>(null);
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    if (ready && (!authEnabled || session)) router.replace("/");
  }, [ready, authEnabled, session, router]);

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    const next: typeof errors = {};
    if (tenantSlug.trim() === "") next.tenantSlug = "Organization is required.";
    if (email.trim() === "") next.email = "Email is required.";
    if (password === "") next.password = "Password is required.";
    setErrors(next);
    if (Object.keys(next).length > 0) return;

    setBusy(true);
    setFormError(null);
    try {
      await login(tenantSlug.trim(), email.trim(), password);
      toast.success("Signed in.");
      router.replace("/");
    } catch (cause) {
      setFormError(describeError(cause));
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="mx-auto mt-24 w-full max-w-sm px-4">
      <Card title="Sign in to PeopleHub">
        <form onSubmit={onSubmit} noValidate className="space-y-4">
          {formError && <ErrorAlert error={formError} />}
          <Field label="Organization" htmlFor="login-tenant" error={errors.tenantSlug}>
            <input id="login-tenant" type="text" autoComplete="organization" placeholder="acme" className={inputClass} value={tenantSlug} onChange={(e) => setTenantSlug(e.target.value)} />
          </Field>
          <Field label="Email" htmlFor="login-email" error={errors.email}>
            <input id="login-email" type="email" autoComplete="username" className={inputClass} value={email} onChange={(e) => setEmail(e.target.value)} />
          </Field>
          <Field label="Password" htmlFor="login-password" error={errors.password}>
            <input id="login-password" type="password" autoComplete="current-password" className={inputClass} value={password} onChange={(e) => setPassword(e.target.value)} />
          </Field>
          <Button type="submit" disabled={busy} className="w-full">
            {busy ? "Signing in…" : "Sign in"}
          </Button>
        </form>
      </Card>
    </div>
  );
}
