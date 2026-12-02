import React, { useEffect, useState } from 'react';
import { organizationsApi } from '../../api/organizationsApi';
import { projectsApi } from '../../api/projectsApi';
import { Button } from '../../components/common/Button';
import { FilterBar } from '../../components/common/FilterBar';
import { Table } from '../../components/common/Table';
import type { Column } from '../../components/common/Table';
import { Pagination } from '../../components/common/Pagination';
import { Modal } from '../../components/common/Modal';
import { ConfirmDialog } from '../../components/common/ConfirmDialog';
import { Input } from '../../components/common/Input';
import { Badge } from '../../components/common/Badge';
import { Alert } from '../../components/common/Alert';
import { PlusIcon, EditIcon, TrashIcon, BuildingIcon, PdfIcon, LayersIcon, ProjectIcon, CheckIcon } from '../../components/icons/Icons';
import { exportToPdf } from '../../utils/exportUtils';
import type { Organization, Project, ServiceCatalogItem } from '../../types';
import { validateEmail, validatePhone, sanitizePhoneInput } from '../../utils/validation';
import { useAuth } from '../../context/AuthContext';

export interface OrganizationsPageProps {
  readOnly?: boolean;
}

interface ContractInsight {
  label: string;
  tone: 'success' | 'warning' | 'danger';
  progress: number;
}

interface ContractDraft {
  startDate: string;
  endDate: string;
  document: File | null;
}

const emptyContractDraft: ContractDraft = { startDate: '', endDate: '', document: null };

const validateContractDraft = (draft?: ContractDraft): string | null => {
  if (!draft || !draft.startDate || !draft.endDate || !draft.document) {
    return 'Each selected project needs contract start date, end date, and a contract document.';
  }
  if (draft.startDate > draft.endDate) {
    return 'Contract start date must be on or before its end date.';
  }
  if (draft.document.size > 10 * 1024 * 1024) {
    return 'Contract document must be no larger than 10 MB.';
  }
  return null;
};

const getInitials = (name: string) =>
  name
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((part) => part.charAt(0).toUpperCase())
    .join('') || '—';

const formatDate = (value?: string) => {
  if (!value) return '—';
  const date = new Date(value);
  return Number.isNaN(date.getTime())
    ? value
    : date.toLocaleDateString('en-US', { month: 'short', day: 'numeric', year: 'numeric' });
};

const getContractInsight = (org: Organization): ContractInsight | null => {
  if (!org.contractEndDate) return null;
  const end = new Date(org.contractEndDate);
  if (Number.isNaN(end.getTime())) return null;

  const now = new Date();
  const daysLeft = Math.ceil((end.getTime() - now.getTime()) / 86_400_000);
  let progress = 100;
  if (org.contractStartDate) {
    const start = new Date(org.contractStartDate);
    const total = end.getTime() - start.getTime();
    if (!Number.isNaN(start.getTime()) && total > 0) {
      progress = Math.min(100, Math.max(0, ((now.getTime() - start.getTime()) / total) * 100));
    }
  }

  if (daysLeft < 0) {
    return { label: `Expired ${Math.abs(daysLeft)}d ago`, tone: 'danger', progress: 100 };
  }
  if (daysLeft === 0) return { label: 'Expires today', tone: 'danger', progress };
  if (daysLeft <= 60) return { label: `${daysLeft}d left`, tone: 'warning', progress };
  return { label: `${daysLeft}d left`, tone: 'success', progress };
};

const getContractBadgeVariant = (status?: string): 'success' | 'danger' | 'neutral' => {
  const value = (status || '').toLowerCase();
  if (value.includes('expired')) return 'danger';
  if (value.includes('current')) return 'success';
  return 'neutral';
};

export const OrganizationsPage: React.FC<OrganizationsPageProps> = ({ readOnly = false }) => {
  const { hasPermission } = useAuth();
  const canManageCatalog = !readOnly && hasPermission('ServiceCatalog.Manage');
  const [organizations, setOrganizations] = useState<Organization[]>([]);
  const [projects, setProjects] = useState<Project[]>([]);
  const [serviceCatalog, setServiceCatalog] = useState<ServiceCatalogItem[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(10);
  const [searchTerm, setSearchTerm] = useState('');
  const [isLoading, setIsLoading] = useState(true);

  // Notifications & error states
  const [pageError, setPageError] = useState<{ message: string; details?: string[] } | null>(null);
  const [serviceCatalogError, setServiceCatalogError] = useState<{ message: string; details?: string[] } | null>(null);
  const [successMessage, setSuccessMessage] = useState<string | null>(null);

  // Modal states
  const [isModalOpen, setIsModalOpen] = useState(false);
  const [editingOrg, setEditingOrg] = useState<Organization | null>(null);
  const [name, setName] = useState('');
  const [email, setEmail] = useState('');
  const [phone, setPhone] = useState('');
  const [phoneError, setPhoneError] = useState<string | null>(null);
  const [emailError, setEmailError] = useState<string | null>(null);
  const [address, setAddress] = useState('');
  const [isActive, setIsActive] = useState(true);
  const [selectedProjectIds, setSelectedProjectIds] = useState<string[]>([]);
  const [projectContractDrafts, setProjectContractDrafts] = useState<Record<string, ContractDraft>>({});
  const [createFileKeys, setCreateFileKeys] = useState<Record<string, number>>({});
  const [formError, setFormError] = useState<{ message: string; details?: string[] } | null>(null);
  const [isSubmitting, setIsSubmitting] = useState(false);

  // Projects & contracts manager
  const [isContractsModalOpen, setIsContractsModalOpen] = useState(false);
  const [contractsOrg, setContractsOrg] = useState<Organization | null>(null);
  const [contractsLoading, setContractsLoading] = useState(false);
  const [contractsError, setContractsError] = useState<{ message: string; details?: string[] } | null>(null);
  const [contractActionBusy, setContractActionBusy] = useState<string | null>(null);
  const [renewingProjectId, setRenewingProjectId] = useState<string | null>(null);
  const [renewStartDate, setRenewStartDate] = useState('');
  const [renewEndDate, setRenewEndDate] = useState('');
  const [renewDocument, setRenewDocument] = useState<File | null>(null);
  const [renewFileKey, setRenewFileKey] = useState(0);
  const [addProjectId, setAddProjectId] = useState('');
  const [addStartDate, setAddStartDate] = useState('');
  const [addEndDate, setAddEndDate] = useState('');
  const [addDocument, setAddDocument] = useState<File | null>(null);
  const [addFileKey, setAddFileKey] = useState(0);
  const [projectToRemove, setProjectToRemove] = useState<{ projectId: string; projectName: string } | null>(null);

  // Delete confirm dialog
  const [orgToDelete, setOrgToDelete] = useState<Organization | null>(null);
  const [isDeleting, setIsDeleting] = useState(false);
  const [isCatalogModalOpen, setIsCatalogModalOpen] = useState(false);
  const [catalogEditingItem, setCatalogEditingItem] = useState<ServiceCatalogItem | null>(null);
  const [catalogName, setCatalogName] = useState('');
  const [catalogDescription, setCatalogDescription] = useState('');
  const [catalogItemIsActive, setCatalogItemIsActive] = useState(true);
  const [catalogError, setCatalogError] = useState<string | null>(null);
  const [isCatalogSaving, setIsCatalogSaving] = useState(false);

  const loadOrganizations = async () => {
    setIsLoading(true);
    setPageError(null);
    try {
      const res = await organizationsApi.getOrganizations({
        pageNumber: page,
        pageSize,
        searchTerm,
      });
      setOrganizations(res.items || []);
      setTotalCount(res.totalCount || 0);
    } catch (err: any) {
      setPageError({
        message: err.message || 'Failed to load customer organizations.',
        details: err.errors,
      });
    } finally {
      setIsLoading(false);
    }
  };

  useEffect(() => {
    loadOrganizations();
  }, [page, pageSize, searchTerm]);

  const loadServiceCatalog = async () => {
    try {
      setServiceCatalog(await organizationsApi.getServiceCatalog(true));
      setServiceCatalogError(null);
    } catch (err: any) {
      setServiceCatalogError({
        message: err.message || 'Failed to load project and service catalog.',
        details: err.errors,
      });
    }
  };

  const loadProjects = async () => {
    try {
      const res = await projectsApi.getProjects({ pageSize: 100 });
      setProjects(res.items || []);
    } catch {
      // Project list is optional metadata for the registration form
    }
  };

  useEffect(() => {
    if (!readOnly) {
      loadServiceCatalog();
      loadProjects();
    }
  }, [readOnly]);

  const resetCatalogForm = () => {
    setCatalogEditingItem(null);
    setCatalogName('');
    setCatalogDescription('');
    setCatalogItemIsActive(true);
    setCatalogError(null);
  };

  const handleOpenCatalogModal = () => {
    resetCatalogForm();
    setIsCatalogModalOpen(true);
  };

  const toggleProjectSelection = (projectId: string) => {
    setSelectedProjectIds((previous) =>
      previous.includes(projectId)
        ? previous.filter((id) => id !== projectId)
        : [...previous, projectId]
    );
    setProjectContractDrafts((previous) => {
      const next = { ...previous };
      if (next[projectId] && selectedProjectIds.includes(projectId)) {
        delete next[projectId];
      } else {
        next[projectId] = { ...emptyContractDraft };
      }
      return next;
    });
    setCreateFileKeys((previous) => ({ ...previous, [projectId]: (previous[projectId] || 0) + 1 }));
  };

  const updateProjectContractDraft = (projectId: string, patch: Partial<ContractDraft>) => {
    setProjectContractDrafts((previous) => ({
      ...previous,
      [projectId]: { ...(previous[projectId] || emptyContractDraft), ...patch },
    }));
  };

  const resetContractsManager = () => {
    setRenewingProjectId(null);
    setRenewStartDate('');
    setRenewEndDate('');
    setRenewDocument(null);
    setRenewFileKey((key) => key + 1);
    setAddProjectId('');
    setAddStartDate('');
    setAddEndDate('');
    setAddDocument(null);
    setAddFileKey((key) => key + 1);
    setContractsError(null);
  };

  const handleOpenCreateModal = () => {
    setEditingOrg(null);
    setName('');
    setEmail('');
    setPhone('');
    setPhoneError(null);
    setEmailError(null);
    setAddress('');
    setIsActive(true);
    setSelectedProjectIds([]);
    setProjectContractDrafts({});
    setCreateFileKeys({});
    setFormError(null);
    setIsModalOpen(true);
  };

  const handleOpenEditModal = (org: Organization) => {
    setEditingOrg(org);
    setName(org.name);
    setEmail(org.email || '');
    setPhone(org.phone || '');
    setPhoneError(null);
    setEmailError(null);
    setAddress(org.address || '');
    setIsActive(org.isActive);
    setFormError(null);
    setIsModalOpen(true);
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setFormError(null);
    setPhoneError(null);
    setEmailError(null);

    if (!name.trim()) {
      setFormError({ message: 'Organization name is required.' });
      return;
    }

    // Validate phone number format & digits
    if (phone.trim()) {
      const phoneValidationErr = validatePhone(phone.trim(), false);
      if (phoneValidationErr) {
        setPhoneError(phoneValidationErr);
        setFormError({ message: phoneValidationErr });
        return;
      }
    }

    // Validate email format & data type
    if (email.trim()) {
      const emailValidationErr = validateEmail(email.trim(), false);
      if (emailValidationErr) {
        setEmailError(emailValidationErr);
        setFormError({ message: emailValidationErr });
        return;
      }
    }

    if (!editingOrg) {
      for (const projectId of selectedProjectIds) {
        const contractError = validateContractDraft(projectContractDrafts[projectId]);
        if (contractError) {
          setFormError({ message: contractError });
          return;
        }
      }
    }

    setIsSubmitting(true);
    try {
      if (editingOrg) {
        await organizationsApi.updateOrganization(editingOrg.id, {
          name: name.trim(),
          email: email.trim() || undefined,
          phone: phone.trim() || undefined,
          address: address.trim() || undefined,
          isActive,
        });
        setSuccessMessage(`Organization "${name.trim()}" updated successfully.`);
      } else {
        await organizationsApi.createOrganizationWithContract({
          name: name.trim(),
          email: email.trim() || undefined,
          phone: phone.trim() || undefined,
          address: address.trim() || undefined,
          isActive,
          contracts: selectedProjectIds.map((projectId) => {
            const draft = projectContractDrafts[projectId];
            return {
              projectId,
              startDate: draft.startDate,
              endDate: draft.endDate,
              document: draft.document!,
            };
          }),
        });
        setSuccessMessage(
          selectedProjectIds.length > 0
            ? `Organization "${name.trim()}" and its per-project contracts registered successfully.`
            : `Organization "${name.trim()}" registered successfully. Link projects and contracts when they are ready.`
        );
      }
      setIsModalOpen(false);
      loadOrganizations();
    } catch (err: any) {
      setFormError({
        message: err.message || (editingOrg ? 'Failed to save organization.' : 'Failed to register organization.'),
        details: err.errors,
      });
    } finally {
      setIsSubmitting(false);
    }
  };

  const handleDelete = (org: Organization) => {
    setOrgToDelete(org);
  };

  const handleConfirmDelete = async () => {
    if (!orgToDelete) return;
    setIsDeleting(true);
    try {
      await organizationsApi.deleteOrganization(orgToDelete.id);
      setSuccessMessage(`Organization "${orgToDelete.name}" deleted successfully.`);
      setOrgToDelete(null);
      loadOrganizations();
    } catch (err: any) {
      setPageError({
        message: err.message || 'Failed to delete organization.',
        details: err.errors,
      });
    } finally {
      setIsDeleting(false);
    }
  };

  const handleDownloadContract = async (organizationId: string, contractId?: string, fileName?: string) => {
    if (!contractId) return;
    try {
      const file = await organizationsApi.getContractDocument(organizationId, contractId);
      const fileUrl = URL.createObjectURL(file);
      const link = document.createElement('a');
      link.href = fileUrl;
      link.download = fileName || 'project-contract';
      link.click();
      URL.revokeObjectURL(fileUrl);
    } catch (err: any) {
      setPageError({
        message: err.message || 'Failed to download project contract.',
        details: err.errors,
      });
    }
  };

  const loadOrganizationDetails = async (organizationId: string) => {
    const details = await organizationsApi.getOrganizationById(organizationId);
    setContractsOrg(details);
    return details;
  };

  const handleOpenContractsModal = async (org: Organization) => {
    setContractsOrg(org);
    setContractsError(null);
    resetContractsManager();
    setIsContractsModalOpen(true);
    setContractsLoading(true);
    try {
      await loadOrganizationDetails(org.id);
    } catch (err: any) {
      setContractsError({
        message: err.message || 'Failed to load projects and contracts.',
        details: err.errors,
      });
    } finally {
      setContractsLoading(false);
    }
  };

  const handleCloseContractsModal = () => {
    setIsContractsModalOpen(false);
    setContractsOrg(null);
    setProjectToRemove(null);
    setContractActionBusy(null);
  };

  const handleStartRenew = (projectId: string) => {
    setRenewingProjectId(projectId);
    setRenewStartDate('');
    setRenewEndDate('');
    setRenewDocument(null);
    setRenewFileKey((key) => key + 1);
  };

  const handleSubmitRenew = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!contractsOrg || !renewingProjectId) return;
    const contractError = validateContractDraft({
      startDate: renewStartDate,
      endDate: renewEndDate,
      document: renewDocument,
    });
    if (contractError) {
      setContractsError({ message: contractError });
      return;
    }

    setContractsError(null);
    setContractActionBusy(`renew:${renewingProjectId}`);
    try {
      await organizationsApi.renewContract(contractsOrg.id, renewingProjectId, {
        contractStartDate: renewStartDate,
        contractEndDate: renewEndDate,
        contractDocument: renewDocument!,
      });
      const projectName = contractsOrg.projectContracts?.find((c) => c.projectId === renewingProjectId)?.projectName;
      await loadOrganizationDetails(contractsOrg.id);
      loadOrganizations();
      setSuccessMessage(`Contract${projectName ? ` for "${projectName}"` : ''} renewed successfully.`);
      setRenewingProjectId(null);
    } catch (err: any) {
      setContractsError({
        message: err.message || 'Failed to renew project contract.',
        details: err.errors,
      });
    } finally {
      setContractActionBusy(null);
    }
  };

  const handleAddProjectContract = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!contractsOrg) return;
    if (!addProjectId) {
      setContractsError({ message: 'Select a project to add.' });
      return;
    }
    const contractError = validateContractDraft({
      startDate: addStartDate,
      endDate: addEndDate,
      document: addDocument,
    });
    if (contractError) {
      setContractsError({ message: contractError });
      return;
    }

    setContractsError(null);
    setContractActionBusy('add');
    try {
      await organizationsApi.addOrganizationProject(contractsOrg.id, {
        projectId: addProjectId,
        contractStartDate: addStartDate,
        contractEndDate: addEndDate,
        contractDocument: addDocument!,
      });
      await loadOrganizationDetails(contractsOrg.id);
      loadOrganizations();
      setSuccessMessage('Project and contract added to the organization.');
      setAddProjectId('');
      setAddStartDate('');
      setAddEndDate('');
      setAddDocument(null);
      setAddFileKey((key) => key + 1);
    } catch (err: any) {
      setContractsError({
        message: err.message || 'Failed to add project to the organization.',
        details: err.errors,
      });
    } finally {
      setContractActionBusy(null);
    }
  };

  const handleConfirmRemoveProject = async () => {
    if (!contractsOrg || !projectToRemove) return;
    setContractsError(null);
    setContractActionBusy(`remove:${projectToRemove.projectId}`);
    try {
      await organizationsApi.removeOrganizationProject(contractsOrg.id, projectToRemove.projectId);
      await loadOrganizationDetails(contractsOrg.id);
      loadOrganizations();
      setSuccessMessage(`Project "${projectToRemove.projectName}" removed from the organization.`);
      setProjectToRemove(null);
    } catch (err: any) {
      setContractsError({
        message: err.message || 'Failed to remove project from the organization.',
        details: err.errors,
      });
    } finally {
      setContractActionBusy(null);
    }
  };

  const handleEditCatalogItem = (item: ServiceCatalogItem) => {
    setCatalogEditingItem(item);
    setCatalogName(item.name);
    setCatalogDescription(item.description || '');
    setCatalogItemIsActive(item.isActive);
    setCatalogError(null);
  };

  const handleSaveCatalogItem = async (e: React.FormEvent) => {
    e.preventDefault();
    setCatalogError(null);
    if (!catalogName.trim()) {
      setCatalogError('A project or service name is required.');
      return;
    }

    setIsCatalogSaving(true);
    try {
      if (catalogEditingItem) {
        await organizationsApi.updateServiceCatalogItem(catalogEditingItem.id, {
          name: catalogName.trim(),
          description: catalogDescription.trim() || undefined,
          isActive: catalogItemIsActive,
        });
      } else {
        await organizationsApi.createServiceCatalogItem({
          name: catalogName.trim(),
          description: catalogDescription.trim() || undefined,
        });
      }

      setCatalogName('');
      setCatalogDescription('');
      setCatalogItemIsActive(true);
      setCatalogEditingItem(null);
      await loadServiceCatalog();
    } catch (err: any) {
      setCatalogError(err.message || 'Failed to save project or service.');
    } finally {
      setIsCatalogSaving(false);
    }
  };

  const columns: Column<Organization>[] = [
    {
      key: 'name',
      header: 'ORGANIZATION',
      render: (o) => (
        <div className="org-identity">
          <span className="org-monogram">{getInitials(o.name)}</span>
          <div className="org-identity-copy">
            <div className="org-identity-name">{o.name}</div>
            <div className="org-identity-sub" title={o.address || undefined}>
              {o.address || 'Address not provided'}
            </div>
          </div>
        </div>
      ),
    },
    {
      key: 'contact',
      header: 'CONTACT',
      render: (o) => (
        <div className="org-contact-cell">
          <span>{o.email || '—'}</span>
          <span className="text-xs text-muted">{o.phoneNumber || o.phone || '—'}</span>
        </div>
      ),
    },
    {
      key: 'projectCount',
      header: 'PROJECTS',
      render: (o) =>
        o.projectCount > 0 ? (
          <div className="org-project-count-stack">
            <span className="org-project-count">
              <ProjectIcon size={13} />
              {o.projectCount}
              <span className="org-project-count-label">
                {o.projectCount === 1 ? 'project' : 'projects'}
              </span>
            </span>
            {o.contractCount > 0 && (
              <span className="org-contract-count-label">
                {o.contractCount} active {o.contractCount === 1 ? 'contract' : 'contracts'}
              </span>
            )}
          </div>
        ) : (
          <span className="org-empty-hint">None linked</span>
        ),
    },
    {
      key: 'serviceNames',
      header: 'CONTRACTED SERVICES',
      render: (o) => {
        if (!o.serviceNames?.length) {
          return <span className="org-empty-hint">No services</span>;
        }
        const visible = o.serviceNames.slice(0, 2);
        const overflow = o.serviceNames.length - visible.length;
        return (
          <div className="org-service-chips" title={o.serviceNames.join(', ')}>
            {visible.map((serviceName) => (
              <Badge key={serviceName} variant="purple" size="sm">
                {serviceName}
              </Badge>
            ))}
            {overflow > 0 && (
              <Badge variant="neutral" size="sm">
                +{overflow}
              </Badge>
            )}
          </div>
        );
      },
    },
    {
      key: 'contractEndDate',
      header: 'CONTRACT WINDOW',
      render: (o) => {
        const insight = getContractInsight(o);
        if (!insight) {
          return <span className="org-empty-hint">No contract</span>;
        }
        return (
          <div className="org-contract-cell">
            <div className="org-contract-top">
              <span className="org-contract-date">{formatDate(o.contractEndDate)}</span>
              <span className={`org-contract-pill ${insight.tone}`}>{insight.label}</span>
            </div>
            <div className="org-contract-track" aria-hidden="true">
              <span
                className={`org-contract-fill ${insight.tone}`}
                style={{ width: `${insight.progress}%` }}
              />
            </div>
            <div className="org-contract-meta">
              {o.contractStatus && (
                <Badge variant={getContractBadgeVariant(o.contractStatus)} size="sm">
                  {o.contractStatus}
                </Badge>
              )}
              <span>Started {formatDate(o.contractStartDate)}</span>
            </div>
          </div>
        );
      },
    },
    {
      key: 'isActive',
      header: 'STATUS',
      render: (o) => (
        <Badge variant={o.isActive ? 'success' : 'neutral'} dot>
          {o.isActive ? 'Active' : 'Inactive'}
        </Badge>
      ),
    },
    ...(!readOnly
      ? [
          {
            key: 'actions',
            header: 'ACTIONS',
            align: 'right' as const,
            render: (o: Organization) => (
              <div className="action-buttons-cell">
                {o.currentContractId && (
                  <button
                    type="button"
                    className="icon-action-btn"
                    onClick={() => handleDownloadContract(o.id, o.currentContractId, o.contractFileName)}
                    title="Download latest contract"
                    aria-label={`Download latest contract for ${o.name}`}
                  >
                    <PdfIcon size={14} />
                  </button>
                )}
                <button
                  type="button"
                  className="icon-action-btn"
                  onClick={() => handleOpenContractsModal(o)}
                  title="Manage projects & contracts"
                  aria-label={`Manage projects and contracts for ${o.name}`}
                >
                  <LayersIcon size={14} />
                </button>
                <button
                  type="button"
                  className="icon-action-btn"
                  onClick={() => handleOpenEditModal(o)}
                  title="Edit Organization"
                  aria-label={`Edit ${o.name}`}
                >
                  <EditIcon size={14} />
                </button>
                <button
                  type="button"
                  className="icon-action-btn danger"
                  onClick={() => handleDelete(o)}
                  title="Delete Organization"
                  aria-label={`Delete ${o.name}`}
                >
                  <TrashIcon size={14} />
                </button>
              </div>
            ),
          },
        ]
      : []),
  ];

  const handleExportPdf = () => {
    const dateStr = new Date().toISOString().slice(0, 10);
    const rows = organizations.map((o) => [
      o.name,
      o.email || 'N/A',
      o.phoneNumber || o.phone || 'N/A',
      o.address || 'N/A',
      o.projectCount || 0,
      o.isActive ? 'Active' : 'Inactive',
    ]);

    exportToPdf({
      fileName: `Organizations_Directory_${dateStr}.pdf`,
      title: 'Customer Organizations Directory Dossier',
      subtitle: 'Registered Enterprise Customer Accounts & Profile Records',
      authorOrRole: 'Administration',
      kpis: [
        { label: 'Total Registered', value: totalCount, color: 'primary' },
        { label: 'Active Contracts', value: organizations.filter((o) => o.isActive).length, color: 'success' },
        { label: 'Currently in View', value: organizations.length, color: 'primary' },
      ],
      sections: [
        {
          title: 'Customer Organization Profiles',
          columns: ['Organization Name', 'Email Address', 'Phone Number', 'Office Address', 'Projects', 'Status'],
          columnWidths: [3, 3, 2, 2.5, 1.2, 1.5],
          rows,
        },
      ],
    });
  };

  return (
    <div className="organizations-page">
      <section className="orgs-hero">
        <div className="orgs-hero-main">
          <span className="orgs-hero-mark">
            <BuildingIcon size={20} />
          </span>
          <div className="orgs-hero-copy">
            <span className="orgs-eyebrow">Accounts &amp; Contracts</span>
            <h2 className="main-page-title orgs-hero-title">
              {readOnly ? 'Customer Organizations Directory' : 'Customer Organizations'}
            </h2>
            <p className="orgs-hero-subtitle">
              {readOnly
                ? 'Review registered customer accounts and their active support contracts.'
                : 'Register enterprise accounts, link their projects, and keep contracts current.'}
            </p>
            <div className="orgs-hero-meta">
              <span className="orgs-meta-chip">
                <BuildingIcon size={13} />
                <strong>{totalCount}</strong>
                {totalCount === 1 ? 'organization' : 'organizations'}
              </span>
              {!readOnly && (
                <span className="orgs-meta-chip">
                  <LayersIcon size={13} />
                  <strong>{serviceCatalog.length}</strong>
                  catalog {serviceCatalog.length === 1 ? 'offering' : 'offerings'}
                </span>
              )}
            </div>
          </div>
        </div>

        <div className="orgs-hero-actions">
          {canManageCatalog && (
            <button
              type="button"
              className="orgs-catalog-btn"
              onClick={handleOpenCatalogModal}
              aria-label="Manage service catalog"
            >
              <span className="orgs-catalog-mark">
                <LayersIcon size={16} />
              </span>
              <span className="orgs-catalog-copy">
                <span className="orgs-catalog-title">Service Catalog</span>
                <span className="orgs-catalog-sub">Curate projects &amp; offerings</span>
              </span>
              <span className="orgs-catalog-count">{serviceCatalog.length}</span>
            </button>
          )}

          <span className="orgs-hero-divider" aria-hidden="true" />

          <button
            type="button"
            className="orgs-icon-btn"
            onClick={handleExportPdf}
            title="Export directory as PDF"
            aria-label="Export directory as PDF"
          >
            <PdfIcon size={15} />
          </button>

          {!readOnly && (
            <Button
              variant="primary"
              size="sm"
              leftIcon={<PlusIcon size={15} />}
              onClick={handleOpenCreateModal}
            >
              Add Organization
            </Button>
          )}
        </div>
      </section>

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
            <Button size="sm" variant="outline" onClick={loadOrganizations}>
              Retry Connection
            </Button>
          }
        />
      )}

      {serviceCatalogError && (
        <Alert
          variant="error"
          message={serviceCatalogError.message}
          details={serviceCatalogError.details}
          onClose={() => setServiceCatalogError(null)}
          action={
            <Button size="sm" variant="outline" onClick={loadServiceCatalog}>
              Retry Catalog
            </Button>
          }
        />
      )}

      <FilterBar
        searchTerm={searchTerm}
        onSearchChange={setSearchTerm}
        actionButton={
          !isLoading ? (
            <span className="orgs-result-count">
              Showing <strong>{organizations.length}</strong> of <strong>{totalCount}</strong>
            </span>
          ) : undefined
        }
      />

      <div className="content-card orgs-table-card">
        <Table
          columns={columns}
          data={organizations}
          keyExtractor={(o) => o.id}
          isLoading={isLoading}
          emptyIcon={<BuildingIcon size={26} />}
          searchTerm={searchTerm}
          emptyTitle={searchTerm ? `No organizations matching "${searchTerm}"` : 'No organizations found'}
          emptyMessage={
            searchTerm
              ? `We couldn't find any organizations matching "${searchTerm}". Try checking your spelling or clear your search.`
              : 'No customer organizations registered yet. Add an organization to start onboarding projects and support contracts.'
          }
          emptyAction={
            !readOnly ? (
              <Button
                size="sm"
                leftIcon={<PlusIcon size={14} />}
                onClick={handleOpenCreateModal}
              >
                Add Organization
              </Button>
            ) : undefined
          }
          emptySecondaryAction={
            searchTerm ? (
              <Button
                variant="outline"
                size="sm"
                onClick={() => setSearchTerm('')}
              >
                Clear Search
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

      {/* Create / Edit Organization Modal */}
      <Modal
        isOpen={isModalOpen}
        onClose={() => setIsModalOpen(false)}
        title={editingOrg ? 'Edit Organization' : 'Register New Organization'}
        description={
          editingOrg
            ? 'Update customer company information and settings.'
            : 'Enter company details to register a new customer organization.'
        }
      >
        {formError && (
          <Alert
            variant="error"
            message={formError.message}
            details={formError.details}
            onClose={() => setFormError(null)}
          />
        )}

        <form onSubmit={handleSubmit}>
          <div className="org-form-section">
            <div className="org-form-section-head">
              <h3 className="org-form-section-title">Company Profile</h3>
              <p className="org-form-section-desc">Account identity and the people we contact.</p>
            </div>

            <Input
              label="Organization Name"
              required
              value={name}
              onChange={(e) => setName(e.target.value)}
            />

            <Input
              label="Contact Email"
              type="email"
              value={email}
              error={emailError || undefined}
              onChange={(e) => {
                setEmail(e.target.value);
                if (emailError) setEmailError(null);
              }}
            />
            <Input
              label="Phone Number"
              type="tel"
              value={phone}
              error={phoneError || undefined}
              onChange={(e) => {
                setPhone(sanitizePhoneInput(e.target.value));
                if (phoneError) setPhoneError(null);
              }}
            />
            <Input
              label="Physical Address"
              value={address}
              onChange={(e) => setAddress(e.target.value)}
            />
            {editingOrg && (
              <label className="checkbox-label mt-1 mb-1">
                <input
                  type="checkbox"
                  checked={isActive}
                  onChange={(e) => setIsActive(e.target.checked)}
                />
                <span>Organization is active</span>
              </label>
            )}
          </div>

          {editingOrg ? (
            <div className="org-form-section">
              <div className="org-form-section-head">
                <h3 className="org-form-section-title">
                  Linked Projects &amp; Contracts
                  <span className="org-form-section-count">{(editingOrg.projectIds || []).length}</span>
                </h3>
                <p className="org-form-section-desc">
                  Each project carries its own contract. Renew, add, or remove project coverage from the contracts manager.
                </p>
              </div>

              {(editingOrg.projectIds || []).length === 0 ? (
                <p className="org-project-hint">No projects are linked to this organization yet.</p>
              ) : (
                <div className="org-linked-project-list">
                  {(editingOrg.projectIds || []).map((projectId) => {
                    const project = projects.find((item) => item.id === projectId);
                    return (
                      <span key={projectId} className="org-staged-project-chip">
                        <ProjectIcon size={12} />
                        <span>{project?.name || 'Project'}</span>
                      </span>
                    );
                  })}
                </div>
              )}

              <Button
                type="button"
                variant="outline"
                size="sm"
                onClick={() => {
                  setIsModalOpen(false);
                  handleOpenContractsModal(editingOrg);
                }}
                leftIcon={<LayersIcon size={14} />}
              >
                Manage Projects &amp; Contracts
              </Button>
            </div>
          ) : (
            <div className="org-form-section">
              <div className="org-form-section-head">
                <h3 className="org-form-section-title">
                  Projects &amp; Contracts
                  <span className="org-form-section-count">{selectedProjectIds.length}</span>
                </h3>
                <p className="org-form-section-desc">
                  Projects are created on the Projects page first. Select the projects this organization covers — each one needs its own contract dates and document. You can also register now and link projects later.
                </p>
              </div>

              {projects.length > 0 ? (
                <div className="org-project-picker" role="group" aria-label="Linked projects">
                  {projects.map((project) => {
                    const selected = selectedProjectIds.includes(project.id);
                    return (
                      <label
                        key={project.id}
                        className={`org-project-option${selected ? ' selected' : ''}`}
                      >
                        <input
                          type="checkbox"
                          checked={selected}
                          onChange={() => toggleProjectSelection(project.id)}
                        />
                        <span className="org-project-check">
                          {selected && <CheckIcon size={11} />}
                        </span>
                        <span className="org-project-copy">
                          <span className="org-project-name">{project.name}</span>
                          <span className="org-project-orgs">
                            {project.organizationNames?.length
                              ? project.organizationNames.join(' · ')
                              : 'Not linked to any other organization'}
                          </span>
                        </span>
                      </label>
                    );
                  })}
                </div>
              ) : (
                <p className="org-project-hint">
                  No projects registered yet. You can register the organization now and link projects later from its Projects &amp; Contracts panel, or create a project on the Projects page first.
                </p>
              )}

              {selectedProjectIds.map((projectId) => {
                const project = projects.find((item) => item.id === projectId);
                const draft = projectContractDrafts[projectId] || emptyContractDraft;
                if (!project) return null;
                return (
                  <div key={projectId} className="org-contract-editor">
                    <div className="org-contract-editor-head">
                      <span className="org-contract-editor-title">
                        <ProjectIcon size={13} />
                        {project.name}
                      </span>
                      <button
                        type="button"
                        className="org-chip-remove"
                        onClick={() => toggleProjectSelection(projectId)}
                        aria-label={`Remove ${project.name}`}
                        title={`Remove ${project.name}`}
                      >
                        ×
                      </button>
                    </div>
                    <div className="user-form-grid">
                      <Input
                        label="Contract from"
                        type="date"
                        required
                        value={draft.startDate}
                        onChange={(e) => updateProjectContractDraft(projectId, { startDate: e.target.value })}
                      />
                      <Input
                        label="Contract to"
                        type="date"
                        required
                        value={draft.endDate}
                        onChange={(e) => updateProjectContractDraft(projectId, { endDate: e.target.value })}
                      />
                    </div>
                    <Input
                      key={`${projectId}-${createFileKeys[projectId] || 0}`}
                      label="Contract Document"
                      type="file"
                      accept=".pdf,.png,.jpg,.jpeg,application/pdf,image/png,image/jpeg"
                      required
                      onChange={(e) => updateProjectContractDraft(projectId, { document: e.target.files?.[0] || null })}
                      helperText="Required. PDF, PNG, or JPEG, up to 10 MB."
                    />
                  </div>
                );
              })}
            </div>
          )}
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
              {editingOrg ? 'Save Changes' : 'Register Organization'}
            </Button>
          </div>
        </form>
      </Modal>

      {/* Projects & Contracts Manager */}
      <Modal
        isOpen={isContractsModalOpen}
        onClose={handleCloseContractsModal}
        size="xl"
        title={contractsOrg ? `Projects & Contracts — ${contractsOrg.name}` : 'Projects & Contracts'}
        description="Every project carries its own contract. Add projects created on the Projects page, renew coverage, or remove a project."
      >
        {contractsError && (
          <Alert
            variant="error"
            message={contractsError.message}
            details={contractsError.details}
            onClose={() => setContractsError(null)}
          />
        )}

        {contractsLoading ? (
          <p className="org-project-hint">Loading projects and contracts…</p>
        ) : contractsOrg ? (
          <div className="org-contracts-workspace">
            <div className="org-form-section">
              <div className="org-form-section-head">
                <h3 className="org-form-section-title">
                  Linked Projects
                  <span className="org-form-section-count">
                    {contractsOrg.projectContracts?.length ?? 0}
                  </span>
                </h3>
                <p className="org-form-section-desc">
                  Renewal notices go to linked customer users, Marketing Heads, and Support Heads. Support access ends automatically when a project contract expires.
                </p>
              </div>

              {(contractsOrg.projectContracts?.length ?? 0) === 0 ? (
                <p className="org-project-hint">No projects linked yet. Add one below with its contract.</p>
              ) : (
                <div className="org-contract-list">
                  {contractsOrg.projectContracts!.map((contract) => {
                    const isRenewing = renewingProjectId === contract.projectId;
                    const isBusy = contractActionBusy === `renew:${contract.projectId}`
                      || contractActionBusy === `remove:${contract.projectId}`;
                    return (
                      <div key={contract.projectId} className="org-contract-row">
                        <div className="org-contract-row-head">
                          <span className="org-contract-editor-title">
                            <ProjectIcon size={13} />
                            {contract.projectName}
                          </span>
                          {contract.status && (
                            <Badge variant={getContractBadgeVariant(contract.status)} size="sm">
                              {contract.status}
                            </Badge>
                          )}
                          <span className="org-contract-row-window">
                            {formatDate(contract.startDate)} → {formatDate(contract.endDate)}
                          </span>
                        </div>

                        {isRenewing ? (
                          <form onSubmit={handleSubmitRenew} className="org-contract-renew-form">
                            <div className="user-form-grid">
                              <Input
                                label="Contract from"
                                type="date"
                                required
                                value={renewStartDate}
                                onChange={(e) => setRenewStartDate(e.target.value)}
                              />
                              <Input
                                label="Contract to"
                                type="date"
                                required
                                value={renewEndDate}
                                onChange={(e) => setRenewEndDate(e.target.value)}
                              />
                            </div>
                            <Input
                              key={`renew-${contract.projectId}-${renewFileKey}`}
                              label="New Contract Document"
                              type="file"
                              accept=".pdf,.png,.jpg,.jpeg,application/pdf,image/png,image/jpeg"
                              required
                              onChange={(e) => setRenewDocument(e.target.files?.[0] || null)}
                              helperText="PDF, PNG, or JPEG, up to 10 MB."
                            />
                            <div className="org-contract-row-actions">
                              <Button
                                type="button"
                                variant="outline"
                                size="sm"
                                onClick={() => setRenewingProjectId(null)}
                                disabled={contractActionBusy === `renew:${contract.projectId}`}
                              >
                                Cancel
                              </Button>
                              <Button
                                type="submit"
                                variant="primary"
                                size="sm"
                                isLoading={contractActionBusy === `renew:${contract.projectId}`}
                              >
                                Renew Contract
                              </Button>
                            </div>
                          </form>
                        ) : (
                          <div className="org-contract-row-meta">
                            <span className="org-contract-file-name" title={contract.documentFileName || undefined}>
                              {contract.documentFileName || 'No document on file'}
                            </span>
                            <div className="org-contract-row-actions">
                              {contract.currentContractId && (
                                <Button
                                  type="button"
                                  variant="outline"
                                  size="sm"
                                  onClick={() => handleDownloadContract(contractsOrg.id, contract.currentContractId, contract.documentFileName)}
                                >
                                  <PdfIcon size={14} /> Download
                                </Button>
                              )}
                              <Button
                                type="button"
                                variant="outline"
                                size="sm"
                                onClick={() => handleStartRenew(contract.projectId)}
                                disabled={isBusy || !!contractActionBusy}
                              >
                                Renew
                              </Button>
                              <Button
                                type="button"
                                variant="danger"
                                size="sm"
                                onClick={() => setProjectToRemove({ projectId: contract.projectId, projectName: contract.projectName })}
                                disabled={isBusy || !!contractActionBusy}
                              >
                                Remove
                              </Button>
                            </div>
                          </div>
                        )}
                      </div>
                    );
                  })}
                </div>
              )}
            </div>

            <div className="org-form-section">
              <div className="org-form-section-head">
                <h3 className="org-form-section-title">Add a Project</h3>
                <p className="org-form-section-desc">
                  Only projects created on the Projects page can be linked. Adding a project requires its own contract.
                </p>
              </div>

              {(() => {
                const linkedIds = new Set((contractsOrg.projects || []).map((project) => project.id));
                const availableProjects = projects.filter((project) => !linkedIds.has(project.id));
                return (
                  <>
                    {availableProjects.length === 0 ? (
                      <p className="org-project-hint">
                        No unlinked projects available. Create a new project on the Projects page first.
                      </p>
                    ) : (
                      <label className="org-select-field">
                        <span className="org-select-label">Project</span>
                        <select
                          className="org-select-control"
                          value={addProjectId}
                          onChange={(e) => setAddProjectId(e.target.value)}
                        >
                          <option value="">Select a project…</option>
                          {availableProjects.map((project) => (
                            <option key={project.id} value={project.id}>
                              {project.name}
                            </option>
                          ))}
                        </select>
                      </label>
                    )}

                    <form onSubmit={handleAddProjectContract}>
                      <div className="user-form-grid">
                        <Input
                          label="Contract from"
                          type="date"
                          required
                          value={addStartDate}
                          onChange={(e) => setAddStartDate(e.target.value)}
                        />
                        <Input
                          label="Contract to"
                          type="date"
                          required
                          value={addEndDate}
                          onChange={(e) => setAddEndDate(e.target.value)}
                        />
                      </div>
                      <Input
                        key={`add-${addProjectId}-${addFileKey}`}
                        label="Contract Document"
                        type="file"
                        accept=".pdf,.png,.jpg,.jpeg,application/pdf,image/png,image/jpeg"
                        required
                        onChange={(e) => setAddDocument(e.target.files?.[0] || null)}
                        helperText="PDF, PNG, or JPEG, up to 10 MB."
                      />
                      <div className="org-contract-row-actions">
                        <Button
                          type="submit"
                          variant="primary"
                          size="sm"
                          isLoading={contractActionBusy === 'add'}
                          disabled={!addProjectId || !!contractActionBusy}
                        >
                          <PlusIcon size={14} /> Add Project &amp; Contract
                        </Button>
                      </div>
                    </form>
                  </>
                );
              })()}
            </div>
          </div>
        ) : null}
      </Modal>

      <ConfirmDialog
        isOpen={!!projectToRemove}
        onClose={() => setProjectToRemove(null)}
        onConfirm={handleConfirmRemoveProject}
        title="Remove Project from Organization"
        description={
          projectToRemove ? (
            <div>
              Remove project <strong>"{projectToRemove.projectName}"</strong> and its contracts from{' '}
              <strong>"{contractsOrg?.name}"</strong>?
              <p style={{ marginTop: '6px', fontSize: '12px', color: 'var(--text-muted)' }}>
                The project itself stays available on the Projects page for other organizations.
              </p>
            </div>
          ) : ''
        }
        confirmText="Remove Project"
        cancelText="Cancel"
        variant="danger"
        isLoading={contractActionBusy === `remove:${projectToRemove?.projectId}`}
      />

      <Modal
        isOpen={isCatalogModalOpen}
        onClose={() => setIsCatalogModalOpen(false)}
        size="xl"
        title="Service Catalog"
        description="Curate the projects and offerings that can be attached to customer contracts."
      >
        {catalogError && (
          <Alert
            variant="error"
            message={catalogError}
            onClose={() => setCatalogError(null)}
          />
        )}

        <div className="catalog-workspace">
          <div className="catalog-pane catalog-form-pane">
            <div className="catalog-pane-head">
              <div className="catalog-pane-title-row">
                <span className="catalog-pane-title">
                  {catalogEditingItem ? 'Edit offering' : 'New offering'}
                </span>
                {catalogEditingItem && <Badge variant="warning" size="sm">Editing</Badge>}
              </div>
              <p className="catalog-pane-desc">
                {catalogEditingItem
                  ? 'Adjust the offering, then save it back to the catalog.'
                  : 'Add a project or service that sales and support can reference.'}
              </p>
            </div>

            <form onSubmit={handleSaveCatalogItem}>
              <Input
                label="Offering Name"
                required
                maxLength={150}
                value={catalogName}
                onChange={(e) => setCatalogName(e.target.value)}
              />
              <Input
                label="Description"
                maxLength={500}
                value={catalogDescription}
                onChange={(e) => setCatalogDescription(e.target.value)}
              />
              {catalogEditingItem && (
                <label className="checkbox-label mb-3">
                  <input
                    type="checkbox"
                    checked={catalogItemIsActive}
                    onChange={(e) => setCatalogItemIsActive(e.target.checked)}
                  />
                  <span>Available for new contracts</span>
                </label>
              )}
              <div className="catalog-form-actions">
                {catalogEditingItem && (
                  <Button
                    type="button"
                    variant="ghost"
                    size="sm"
                    onClick={resetCatalogForm}
                  >
                    Discard changes
                  </Button>
                )}
                <Button
                  type="submit"
                  variant="primary"
                  size="sm"
                  isLoading={isCatalogSaving}
                >
                  {catalogEditingItem ? 'Save Offering' : 'Add to Catalog'}
                </Button>
              </div>
            </form>
          </div>

          <div className="catalog-pane catalog-library-pane">
            <div className="catalog-pane-head">
              <div className="catalog-pane-title-row">
                <span className="catalog-pane-title">Catalog library</span>
                <span className="catalog-count-pill">{serviceCatalog.length}</span>
              </div>
              <p className="catalog-pane-desc">Offerings available for contract selection.</p>
            </div>

            <div className="catalog-list">
              {serviceCatalog.length === 0 ? (
                <div className="catalog-empty">
                  <span className="catalog-empty-mark">
                    <LayersIcon size={18} />
                  </span>
                  <p>No offerings yet. Add your first project or service.</p>
                </div>
              ) : (
                serviceCatalog.map((item) => (
                  <div
                    key={item.id}
                    className={`catalog-row${catalogEditingItem?.id === item.id ? ' is-editing' : ''}`}
                  >
                    <span className="catalog-row-mark">
                      <LayersIcon size={14} />
                    </span>
                    <div className="catalog-row-copy">
                      <div className="catalog-row-name">
                        {item.name}
                        {!item.isActive && <Badge variant="neutral" size="sm">Inactive</Badge>}
                      </div>
                      {item.description && <div className="catalog-row-desc">{item.description}</div>}
                    </div>
                    <button
                      type="button"
                      className="icon-action-btn"
                      onClick={() => handleEditCatalogItem(item)}
                      title={`Edit ${item.name}`}
                      aria-label={`Edit ${item.name}`}
                    >
                      <EditIcon size={14} />
                    </button>
                  </div>
                ))
              )}
            </div>
          </div>
        </div>
      </Modal>

      {/* --- Delete Organization Confirmation Dialog --- */}
      <ConfirmDialog
        isOpen={!!orgToDelete}
        onClose={() => setOrgToDelete(null)}
        onConfirm={handleConfirmDelete}
        title="Delete Organization"
        description={
          orgToDelete ? (
            <div>
              Are you sure you want to delete organization <strong>"{orgToDelete.name}"</strong>?
              <p style={{ marginTop: '6px', fontSize: '12px', color: 'var(--text-muted)' }}>
                This will remove its associations with customer projects and support touchpoints.
              </p>
            </div>
          ) : ''
        }
        confirmText="Delete Organization"
        cancelText="Cancel"
        variant="danger"
        isLoading={isDeleting}
      />
    </div>
  );
};
