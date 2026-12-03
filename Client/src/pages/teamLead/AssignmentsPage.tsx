import React, { useEffect, useState } from 'react';
import { assignmentsApi } from '../../api/assignmentsApi';
import { projectsApi } from '../../api/projectsApi';
import { usersApi } from '../../api/usersApi';
import { Button } from '../../components/common/Button';
import { FilterBar } from '../../components/common/FilterBar';
import { Table } from '../../components/common/Table';
import type { Column } from '../../components/common/Table';
import { Pagination } from '../../components/common/Pagination';
import { Modal } from '../../components/common/Modal';
import { ConfirmDialog } from '../../components/common/ConfirmDialog';
import { Input } from '../../components/common/Input';
import { Select } from '../../components/common/Select';
import { Badge } from '../../components/common/Badge';
import { Alert } from '../../components/common/Alert';
import { PlusIcon, TrashIcon, UsersIcon } from '../../components/icons/Icons';
import type { Project, ProjectModule, SupportAssignment, UserProfile } from '../../types';

export interface AssignmentsPageProps {
  readOnly?: boolean;
}

export const AssignmentsPage: React.FC<AssignmentsPageProps> = ({ readOnly = false }) => {
  const [assignments, setAssignments] = useState<SupportAssignment[]>([]);
  const [projects, setProjects] = useState<Project[]>([]);
  const [agents, setAgents] = useState<UserProfile[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(10);
  const [searchTerm, setSearchTerm] = useState('');
  const [filterProjectId, setFilterProjectId] = useState('');
  const [isLoading, setIsLoading] = useState(true);

  // Notifications
  const [pageError, setPageError] = useState<{ message: string; details?: string[] } | null>(null);
  const [successMessage, setSuccessMessage] = useState<string | null>(null);

  // Modal
  const [isModalOpen, setIsModalOpen] = useState(false);
  const [selectedAgentId, setSelectedAgentId] = useState('');
  const [selectedProjectId, setSelectedProjectId] = useState('');
  const [availableModules, setAvailableModules] = useState<ProjectModule[]>([]);
  const [selectedModuleId, setSelectedModuleId] = useState('');
  const [dailyTarget, setDailyTarget] = useState('1');
  const [notes, setNotes] = useState('');
  const [formError, setFormError] = useState<{ message: string; details?: string[] } | null>(null);
  const [isSubmitting, setIsSubmitting] = useState(false);

  // Delete confirm dialog state
  const [assignmentToDelete, setAssignmentToDelete] = useState<SupportAssignment | null>(null);
  const [isDeletingAssignment, setIsDeletingAssignment] = useState(false);

  const loadAssignments = async () => {
    setIsLoading(true);
    setPageError(null);
    try {
      const res = await assignmentsApi.getAssignments({
        pageNumber: page,
        pageSize,
        searchTerm,
        projectId: filterProjectId || undefined,
      });
      setAssignments(res.items || []);
      setTotalCount(res.totalCount || 0);
    } catch (err: any) {
      setPageError({
        message: err.message || 'Failed to load team assignments.',
        details: err.errors,
      });
    } finally {
      setIsLoading(false);
    }
  };

  useEffect(() => {
    loadAssignments();
  }, [page, pageSize, searchTerm, filterProjectId]);

  useEffect(() => {
    const fetchPrjsAndAgents = async () => {
      try {
        const [prjRes, agentRes] = await Promise.all([
          projectsApi.getProjects({ pageSize: 100 }),
          usersApi.getUsers({ pageSize: 100, role: 'SupportAgent' }),
        ]);
        setProjects(prjRes.items || []);
        setAgents(agentRes.items || []);
      } catch {
        // Handled silently
      }
    };
    fetchPrjsAndAgents();
  }, []);

  const handleProjectSelectInModal = async (pId: string) => {
    setSelectedProjectId(pId);
    setSelectedModuleId('');
    if (pId) {
      try {
        const mods = await projectsApi.getProjectModules(pId);
        setAvailableModules(mods);
      } catch {
        setAvailableModules([]);
      }
    } else {
      setAvailableModules([]);
    }
  };

  const handleOpenModal = () => {
    setSelectedAgentId('');
    setSelectedProjectId('');
    setAvailableModules([]);
    setSelectedModuleId('');
    setDailyTarget('1');
    setNotes('');
    setFormError(null);
    setIsModalOpen(true);
  };

  const handleCreateAssignment = async (e: React.FormEvent) => {
    e.preventDefault();
    setFormError(null);
    if (!selectedAgentId || !selectedProjectId) {
      setFormError({ message: 'Support agent and target project are required.' });
      return;
    }

    const target = parseInt(dailyTarget, 10);
    if (isNaN(target) || target < 1 || target > 10) {
      setFormError({ message: 'Daily touchpoints per day must be between 1 and 10.' });
      return;
    }

    setIsSubmitting(true);
    try {
      await assignmentsApi.createAssignment({
        userId: selectedAgentId,
        supportAgentId: selectedAgentId,
        projectId: selectedProjectId,
        projectModuleId: selectedModuleId || undefined,
        dailyTouchpointTarget: target,
        notes: notes.trim() || undefined,
      });
      setSuccessMessage('Agent assigned to project successfully.');
      setIsModalOpen(false);
      loadAssignments();
    } catch (err: any) {
      setFormError({
        message: err.message || 'Failed to assign team member.',
        details: err.errors,
      });
    } finally {
      setIsSubmitting(false);
    }
  };

  const handleDeleteAssignment = (assignment: SupportAssignment) => {
    setAssignmentToDelete(assignment);
  };

  const handleConfirmDeleteAssignment = async () => {
    if (!assignmentToDelete) return;
    setIsDeletingAssignment(true);
    try {
      await assignmentsApi.deleteAssignment(assignmentToDelete.id);
      setSuccessMessage('Assignment deactivated. The record is retained for audit.');
      setAssignmentToDelete(null);
      loadAssignments();
    } catch (err: any) {
      setPageError({
        message: err.message || 'Failed to remove assignment.',
        details: err.errors,
      });
    } finally {
      setIsDeletingAssignment(false);
    }
  };

  const handleUpdateDailyTarget = async (assignment: SupportAssignment, rawValue: string) => {
    const target = parseInt(rawValue, 10);
    const current = assignment.dailyTouchpointTarget ?? 1;
    if (isNaN(target) || target < 1 || target > 10) {
      setPageError({ message: 'Daily touchpoints per day must be between 1 and 10.' });
      loadAssignments();
      return;
    }
    if (target === current) return;

    try {
      await assignmentsApi.updateAssignment(assignment.id, {
        projectModuleId: assignment.projectModuleId,
        isActive: assignment.isActive,
        dailyTouchpointTarget: target,
        notes: assignment.notes,
      });
      setSuccessMessage(
        `Daily target for ${assignment.agentName || assignment.userFullName} updated to ${target} touchpoint${target > 1 ? 's' : ''} per day.`
      );
      loadAssignments();
    } catch (err: any) {
      setPageError({
        message: err.message || 'Failed to update daily touchpoint target.',
        details: err.errors,
      });
      loadAssignments();
    }
  };

  const columns: Column<SupportAssignment>[] = [
    {
      key: 'agent',
      header: 'SUPPORT AGENT',
      render: (a) => {
        const displayName = a.agentName || a.userFullName || a.userName || 'Support Agent';
        const displayEmail = a.agentEmail || a.userEmail || '';
        return (
          <div className="agent-cell">
            <span className="agent-avatar">{displayName.charAt(0).toUpperCase()}</span>
            <div>
              <div className="font-semibold text-dark">{displayName}</div>
              {displayEmail && <div className="text-xs text-muted">{displayEmail}</div>}
            </div>
          </div>
        );
      },
    },
    {
      key: 'project',
      header: 'ASSIGNED PROJECT',
      render: (a) => (
        <div>
          <div className="font-semibold text-dark">{a.projectName}</div>
          {a.organizationName ? (
            <div className="text-xs text-muted">Client: {a.organizationName}</div>
          ) : null}
        </div>
      ),
    },
    {
      key: 'module',
      header: 'FOCUSED MODULE',
      render: (a) =>
        a.moduleName ? (
          <Badge variant="purple" size="sm">
            {a.moduleName}
          </Badge>
        ) : (
          <span className="text-xs text-muted">All Modules (General)</span>
        ),
    },
    {
      key: 'dailyTarget',
      header: 'TOUCHPOINTS / DAY',
      render: (a) => {
        const value = a.dailyTouchpointTarget ?? 1;
        if (readOnly) {
          return <span className="font-semibold text-dark">{value}</span>;
        }
        return (
          <input
            type="number"
            min={1}
            max={10}
            defaultValue={value}
            key={`${a.id}-${value}`}
            className="form-input"
            style={{ width: 72 }}
            title="Touchpoints the auto-generator creates for this agent each day"
            onBlur={(e) => {
              handleUpdateDailyTarget(a, e.target.value);
            }}
            onKeyDown={(e) => {
              if (e.key === 'Enter') {
                (e.target as HTMLInputElement).blur();
              }
            }}
          />
        );
      },
    },
    {
      key: 'assignedBy',
      header: 'ASSIGNED BY',
      render: (a) => (
        <span className="text-xs text-muted">
          {a.assignedByName || 'Support Head'}
        </span>
      ),
    },
    ...(!readOnly
      ? [
          {
            key: 'actions',
            header: 'ACTIONS',
            align: 'right' as const,
            render: (a: SupportAssignment) => (
              <div className="action-buttons-cell">
                <button
                  type="button"
                  className="icon-action-btn danger"
                  onClick={() => handleDeleteAssignment(a)}
                  title="Remove Assignment"
                >
                  <TrashIcon size={14} />
                </button>
              </div>
            ),
          },
        ]
      : []),
  ];

  return (
    <div className="assignments-page">
      <div className="page-header-row mb-3">
        <div>
          <h2 className="main-page-title">
            {readOnly ? 'Resource Allocation & Assignments' : 'Team Member Assignments'}
          </h2>
        </div>
      </div>

      {successMessage && (
        <Alert
          variant="success"
          message={successMessage}
          onClose={() => setSuccessMessage(null)}
        />
      )}

      {pageError && (
        <Alert
          variant="error"
          message={pageError.message}
          details={pageError.details}
          onClose={() => setPageError(null)}
          action={
            <Button size="sm" variant="outline" onClick={loadAssignments}>
              Retry Connection
            </Button>
          }
        />
      )}

      <FilterBar
        searchTerm={searchTerm}
        onSearchChange={setSearchTerm}
        filters={
          <Select
            value={filterProjectId}
            onChange={(e) => setFilterProjectId(e.target.value)}
            options={[
              { value: '', label: 'All Projects' },
              ...projects.map((p) => ({ value: p.id, label: p.name })),
            ]}
          />
        }
        actionButton={
          !readOnly ? (
            <Button
              variant="primary"
              size="sm"
              leftIcon={<PlusIcon size={15} />}
              onClick={handleOpenModal}
            >
              Assign Member
            </Button>
          ) : undefined
        }
      />

      <div className="content-card">
        <Table
          columns={columns}
          data={assignments}
          keyExtractor={(a) => a.id}
          isLoading={isLoading}
          emptyIcon={<UsersIcon size={26} />}
          searchTerm={searchTerm}
          emptyTitle={searchTerm ? `No assignments matching "${searchTerm}"` : 'No team assignments recorded'}
          emptyMessage={
            searchTerm
              ? `We couldn't find any team assignments matching "${searchTerm}". Try checking your spelling or clear your filters.`
              : 'No agents are currently assigned to projects matching your filters. Click "Assign Member" to allocate agents.'
          }
          emptyAction={
            !readOnly ? (
              <Button
                size="sm"
                leftIcon={<PlusIcon size={14} />}
                onClick={handleOpenModal}
              >
                Assign Member
              </Button>
            ) : undefined
          }
          emptySecondaryAction={
            (searchTerm || filterProjectId) ? (
              <Button
                variant="outline"
                size="sm"
                onClick={() => {
                  setSearchTerm('');
                  setFilterProjectId('');
                }}
              >
                Clear Filters
              </Button>
            ) : undefined
          }
        />
        <Pagination
          currentPage={page}
          totalCount={totalCount}
          pageSize={pageSize}
          onPageChange={setPage}
          onPageSizeChange={setPageSize}
        />
      </div>

      {/* Modal */}
      <Modal
        isOpen={isModalOpen}
        onClose={() => setIsModalOpen(false)}
        title="Assign Agent to Project"
        description="Allocate dedicated support capacity to a customer engagement."
      >
        {formError && (
          <Alert
            variant="error"
            message={formError.message}
            details={formError.details}
            onClose={() => setFormError(null)}
          />
        )}

        <form onSubmit={handleCreateAssignment}>
          <Select
            label="Support Agent"
            required
            value={selectedAgentId}
            onChange={(e) => setSelectedAgentId(e.target.value)}
            options={[
              { value: '', label: 'Select support agent...' },
              ...agents.map((ag) => ({ value: ag.id, label: `${ag.fullName} (${ag.email})` })),
            ]}
          />

          <Select
            label="Customer Project"
            required
            value={selectedProjectId}
            onChange={(e) => handleProjectSelectInModal(e.target.value)}
            options={[
              { value: '', label: 'Select project...' },
              ...projects.map((pr) => ({
                value: pr.id,
                label: pr.organizationName ? `${pr.name} — ${pr.organizationName}` : pr.name,
              })),
            ]}
          />

          {availableModules.length > 0 && (
            <Select
              label="Specific Module (Optional)"
              value={selectedModuleId}
              onChange={(e) => setSelectedModuleId(e.target.value)}
              options={[
                { value: '', label: 'All Project Modules (General)' },
                ...availableModules.map((m) => ({ value: m.id, label: `${m.moduleName} (${m.version || 'v1.0'})` })),
              ]}
              helperText="Target a specific domain module or leave general."
            />
          )}

          <Input
            label="Touchpoints Per Day"
            type="number"
            min={1}
            max={10}
            required
            value={dailyTarget}
            onChange={(e) => setDailyTarget(e.target.value)}
            helperText="How many customer touchpoints the auto-generator creates for this agent each day (1–10)."
          />

          <Input
            label="Assignment Scope & Guidelines"
            value={notes}
            onChange={(e) => setNotes(e.target.value)}
          />

          <div className="modal-actions-right">
            <Button
              type="button"
              variant="outline"
              size="sm"
              onClick={() => setIsModalOpen(false)}
              disabled={isSubmitting}
            >
              Cancel
            </Button>
            <Button
              type="submit"
              variant="primary"
              size="sm"
              isLoading={isSubmitting}
            >
              Confirm Assignment
            </Button>
          </div>
        </form>
      </Modal>

      {/* --- Remove Assignment Confirmation Dialog --- */}
      <ConfirmDialog
        isOpen={!!assignmentToDelete}
        onClose={() => setAssignmentToDelete(null)}
        onConfirm={handleConfirmDeleteAssignment}
        title="Remove Team Assignment"
        description={
          assignmentToDelete ? (
            <div>
              Are you sure you want to remove agent <strong>"{assignmentToDelete.agentName}"</strong> from project <strong>"{assignmentToDelete.projectName}"</strong>?
              <p style={{ marginTop: '6px', fontSize: '12px', color: 'var(--text-muted)' }}>
                Their access and touchpoint tickets for this project will be unassigned. The assignment is retained for audit.
              </p>
            </div>
          ) : ''
        }
        confirmText="Remove Assignment"
        cancelText="Cancel"
        variant="danger"
        isLoading={isDeletingAssignment}
      />
    </div>
  );
};
