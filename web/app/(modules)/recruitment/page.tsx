"use client";

import { useState } from "react";
import { PageHeader } from "@/components/ui";
import { CandidatesTab, InterviewsTab, OpeningsTab, PipelineTab } from "@/components/modules/recruitment-panels";
import { DocumentsTab, OffersTab, OnboardingTab } from "@/components/modules/recruitment-extras";
import { ActingBar, Tabs, useEmployeeContext } from "@/components/modules/shared";

type Tab = "pipeline" | "openings" | "candidates" | "interviews" | "offers" | "onboarding" | "documents";

export default function RecruitmentPage() {
  const ctx = useEmployeeContext();
  const [tab, setTab] = useState<Tab>("pipeline");

  return (
    <>
      <PageHeader title="Recruitment" subtitle="Openings, candidates, the hiring pipeline and interviews. Most actions need HR or Admin rights." />
      <ActingBar ctx={ctx} />
      <Tabs
        label="Recruitment sections"
        value={tab}
        onChange={setTab}
        tabs={[
          { id: "pipeline", label: "Pipeline" },
          { id: "openings", label: "Job openings" },
          { id: "candidates", label: "Candidates" },
          { id: "interviews", label: "Interviews" },
          { id: "offers", label: "Offers" },
          { id: "onboarding", label: "Onboarding" },
          { id: "documents", label: "Documents" },
        ]}
      />
      {tab === "pipeline" && <PipelineTab ctx={ctx} />}
      {tab === "openings" && <OpeningsTab />}
      {tab === "candidates" && <CandidatesTab />}
      {tab === "interviews" && <InterviewsTab ctx={ctx} />}
      {tab === "offers" && <OffersTab ctx={ctx} />}
      {tab === "onboarding" && <OnboardingTab ctx={ctx} />}
      {tab === "documents" && <DocumentsTab ctx={ctx} />}
    </>
  );
}
