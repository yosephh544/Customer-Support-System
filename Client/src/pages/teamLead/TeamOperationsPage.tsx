import React, { useEffect, useState, useMemo } from 'react';
import { TeamLeadPulseDashboard } from '../../components/dashboards/TeamLeadPulseDashboard';
import { pickFocusSchedule } from '../../components/dashboards/dashboardUtils';
import { Button } from '../../components/common/Button';
import { Alert } from '../../components/common/Alert';
import { schedulesApi } from '../../api/schedulesApi';
import { assignmentsApi } from '../../api/assignmentsApi';
import { usersApi } from '../../api/usersApi';
import { feedbacksApi } from '../../api/feedbacksApi';
import { ticketsApi } from '../../api/ticketsApi';
import type { AgentPerformanceData } from '../../components/common/AgentPerformanceGraph';
import { CalendarIcon, PdfIcon } from '../../components/icons/Icons';
import { exportToPdf } from '../../utils/exportUtils';
import {
  UserRole,
  toUserRole,
  isCompletedTouchpoint,
  isPendingTouchpoint,
  isSkippedTouchpoint,
} from '../../types';
import type {
  Feedback,
  SupportAssignment,
  WeeklySchedule,
  ScheduleItem,
  UserProfile,
  TicketAnalytics,
} from '../../types';

export interface TeamOperationsPageProps {
  onNavigateToAssignments?: () => void;
  onNavigateToPlanner?: () => void;
  onNavigateToTickets?: () => void;
}

export const TeamOperationsPage: React.FC<TeamOperationsPageProps> = ({
  onNavigateToAssignments,
  onNavigateToPlanner,
  onNavigateToTickets,
}) => {
  const [currentSchedule, setCurrentSchedule] = useState<WeeklySchedule | null>(null);
  const [scheduleItems, setScheduleItems] = useState<ScheduleItem[]>([]);
  const [assignments, setAssignments] = useState<SupportAssignment[]>([]);
  const [specialists, setSpecialists] = useState<UserProfile[]>([]);
  const [feedbacks, setFeedbacks] = useState<Feedback[]>([]);
  const [ticketAnalytics, setTicketAnalytics] = useState<TicketAnalytics | null>(null);
  const [, setIsLoading] = useState(true);
  const [pageError, setPageError] = useState<{ message: string; details?: string[] } | null>(null);

  const loadData = async () => {
    setIsLoading(true);
    setPageError(null);
    try {
      let activeSched: WeeklySchedule | null = null;
      try {
        activeSched = await schedulesApi.getCurrentSchedule();
      } catch {
        // Fallback to the active schedule in system
        const res = await schedulesApi.getSchedules({ pageSize: 20 });
        activeSched = pickFocusSchedule(res.items || []);
      }

      const [assignRes, usersRes, feedbackRes, ticketsRes] = await Promise.all([
        assignmentsApi.getAssignments({ pageSize: 100 }).catch(() => null),
        usersApi.getUsers({ pageSize: 100 }).catch(() => null),
        feedbacksApi.getFeedbacks({ pageSize: 100 }).catch(() => null),
        ticketsApi.getAnalytics().catch(() => null),
      ]);

      if (activeSched) {
        setCurrentSchedule(activeSched);
        try {
          const itemsRes = await schedulesApi.getScheduleItems(activeSched.id, { pageSize: 200 });
          setScheduleItems(itemsRes.items || []);
        } catch {
          setScheduleItems([]);
        }
      }
      if (assignRes) {
        setAssignments(assignRes.items || []);
      }
      if (usersRes) {
        const agents = (usersRes.items || []).filter((u) => toUserRole(u.role) === UserRole.SupportAgent);
        setSpecialists(agents);
      }
      if (feedbackRes) {
        setFeedbacks(feedbackRes.items || []);
      }
      if (ticketsRes) {
        setTicketAnalytics(ticketsRes);
      }
    } catch (err: unknown) {
      const e = err as { message?: string; errors?: string[] };
      setPageError({
        message: e.message || 'Failed to synchronize latest team operations data.',
        details: e.errors,
      });
    } finally {
      setIsLoading(false);
    }
  };

  useEffect(() => {
    loadData();
  }, []);

  // Compute per-agent performance metrics
  const agentPerformanceData: AgentPerformanceData[] = useMemo(() => {
    return specialists.map((sp) => {
      const agentItems = scheduleItems.filter((i) => i.assignedUserId === sp.id);
      const done = agentItems.filter((i) => isCompletedTouchpoint(i.status)).length;
      const skipped = agentItems.filter((i) => isSkippedTouchpoint(i.status)).length;
      const pending = agentItems.filter((i) => isPendingTouchpoint(i.status)).length;
      const total = agentItems.length;
      const rate = total > 0 ? Math.round((done / total) * 100) : 0;
      const assignedProjects = assignments.filter((a) => a.userId === sp.id && a.isActive).length;

      return {
        agentId: sp.id,
        agentName: sp.fullName,
        agentEmail: sp.email,
        totalAssigned: total,
        completed: done,
        pending,
        skipped,
        completionRate: rate,
        assignedProjectsCount: assignedProjects,
      };
    });
  }, [specialists, scheduleItems, assignments]);

  // Calculate delivery stats from real data
  const totalPlanned = scheduleItems.length > 0 ? scheduleItems.length : currentSchedule?.totalItems || 0;
  const completed = scheduleItems.length > 0
    ? scheduleItems.filter((i) => isCompletedTouchpoint(i.status)).length
    : currentSchedule?.completedItems || 0;
  const pending = scheduleItems.length > 0
    ? scheduleItems.filter((i) => isPendingTouchpoint(i.status)).length
    : currentSchedule?.pendingItems || 0;
  const skipped = scheduleItems.length > 0
    ? scheduleItems.filter((i) => isSkippedTouchpoint(i.status)).length
    : currentSchedule?.skippedItems || 0;
  const completionRate = totalPlanned > 0 ? Math.round((completed / totalPlanned) * 100) : 0;
  const activeAssignmentsCount = assignments.filter((a) => a.isActive).length;

  const specialistIds = useMemo(() => new Set(specialists.map((s) => s.id)), [specialists]);
  const teamFeedbacks = useMemo(
    () => feedbacks.filter((f) => f.assignedUserId && specialistIds.has(f.assignedUserId)),
    [feedbacks, specialistIds]
  );
  const csatScore =
    teamFeedbacks.length > 0
      ? Number(
          (teamFeedbacks.reduce((sum, f) => sum + f.rating, 0) / teamFeedbacks.length).toFixed(1)
        )
      : null;
  const reviewCount = teamFeedbacks.length;

  const handleExportShiftPdf = () => {
    const cycleLabel = currentSchedule ? `Year ${currentSchedule.year} - Week ${currentSchedule.weekNumber}` : 'Current Week';
    const dateStr = new Date().toISOString().slice(0, 10);
    const assignmentRows = assignments.map((a) => [
      a.userFullName || 'Assigned Specialist',
      a.projectName || 'Active Project',
      a.organizationName || 'Client Org',
      a.moduleName || 'General',
      a.isActive ? 'Active Duty' : 'Inactive',
    ]);

    exportToPdf({
      fileName: `Team_Shift_Report_${dateStr}.pdf`,
      title: `Team Operations Shift Execution Report (${cycleLabel})`,
      subtitle: 'Real-time Weekly Schedule Execution, Workforce Capacity & Touchpoints Progress',
      authorOrRole: 'Support Head Operations',
      kpis: [
        { label: 'Weekly Completion', value: `${completionRate}%`, color: 'success' },
        { label: 'Resolved Touchpoints', value: `${completed} / ${totalPlanned}`, color: 'primary' },
        { label: 'Pending in Queue', value: pending, color: 'warning' },
        { label: 'Skipped Inquiries', value: skipped, color: 'danger' },
        { label: 'Active Assignments', value: activeAssignmentsCount, color: 'primary' },
      ],
      sections: [
        {
          title: 'Specialist Project Assignments & Coverage',
          columns: ['Specialist Name', 'Project Assigned', 'Client Organization', 'Module Scope', 'Status'],
          columnWidths: [3, 2.5, 2.5, 2, 1.5],
          rows: assignmentRows,
        },
      ],
      notes: [
        'Shift metrics generated from live operational schedule feeds.',
        'Weekly completion is calculated as completed items divided by total planned schedule items.',
      ],
    });
  };

  return (
    <div className="team-operations-view">
      {/* Page Title & Subtitle Banner */}
      <div className="view-headline-row">
        <div>
          <h1 className="main-page-title">Operations Dashboard</h1>
          <p className="main-page-subtitle">
            Weekly delivery, specialist capacity, and escalations that need attention.
          </p>
        </div>

        <div className="headline-actions flex items-center gap-2">
          <Button
            variant="outline"
            size="sm"
            onClick={handleExportShiftPdf}
            className="flex items-center gap-1.5"
            title="Export shift operations report as PDF"
          >
            <PdfIcon size={14} />
            <span>Export Shift Report (.pdf)</span>
          </Button>

          <div className="pill-date-button">
            <CalendarIcon size={14} aria-hidden="true" />
            <span>{currentSchedule ? `Week ${currentSchedule.weekNumber}, ${currentSchedule.year}` : 'Current Week'}</span>
          </div>
        </div>
      </div>

      {pageError && (
        <Alert
          variant="warning"
          message={pageError.message}
          details={pageError.details}
          onClose={() => setPageError(null)}
          action={
            <Button size="sm" variant="outline" onClick={loadData}>
              Retry Connection
            </Button>
          }
        />
      )}

      <TeamLeadPulseDashboard
        currentSchedule={currentSchedule}
        scheduleItems={scheduleItems}
        agentPerformanceData={agentPerformanceData}
        csatScore={csatScore}
        reviewCount={reviewCount}
        ticketAnalytics={ticketAnalytics}
        onNavigateToAssignments={onNavigateToAssignments}
        onNavigateToPlanner={onNavigateToPlanner}
        onNavigateToTickets={onNavigateToTickets}
      />
    </div>
  );
};
