"use client";

import { useAuth } from "@/components/auth-provider";
import { Card, EmptyState, ErrorAlert, PageHeader, Spinner } from "@/components/ui";
import { api, type OrgChartNode } from "@/lib/api";
import { useQuery } from "@/lib/hooks";

function TreeNode({ node, depth }: { node: OrgChartNode; depth: number }) {
  return (
    <li>
      <div className="flex items-center gap-2 py-1">
        <span className="h-2 w-2 rounded-full bg-indigo-500" />
        <span className="font-medium text-slate-900">{node.fullName}</span>
        <span className="text-xs text-slate-500">{node.code}</span>
      </div>
      {node.directReports.length > 0 && (
        <ul className="ml-4 border-l border-slate-200 pl-4">
          {node.directReports.map((child) => (
            <TreeNode key={child.id} node={child} depth={depth + 1} />
          ))}
        </ul>
      )}
    </li>
  );
}

export default function OrgChartPage() {
  const { can } = useAuth();
  const chart = useQuery(api.getOrgChart);

  if (!can("employees.read")) {
    return (
      <>
        <PageHeader title="Org chart" />
        <Card>
          <EmptyState message="You do not have permission to view the org chart." />
        </Card>
      </>
    );
  }

  return (
    <>
      <PageHeader title="Org chart" subtitle="The employee hierarchy, rooted at employees with no manager." />
      <Card>
        {chart.loading && <Spinner />}
        {chart.error && <ErrorAlert error={chart.error} onRetry={chart.reload} />}
        {chart.data &&
          (chart.data.length === 0 ? (
            <EmptyState message="No employees yet." />
          ) : (
            <ul>
              {chart.data.map((root) => (
                <TreeNode key={root.id} node={root} depth={0} />
              ))}
            </ul>
          ))}
      </Card>
    </>
  );
}
