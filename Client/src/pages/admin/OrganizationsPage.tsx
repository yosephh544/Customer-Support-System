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

export interface OrganizationsPageProps {
  readOnly?: boolean;
}

interface ContractInsight {
  label: string;
  tone: 'success' | 'warning' | 'danger';
  progress: number;
}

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
  const [newProjectNames, setNewProjectNames] = useState<string[]>([]);
  const [newProjectDraft, setNewProjectDraft] = useState('');
  const [contractStartDate, setContractStartDate] = useState('');
  const [contractEndDate, setContractEndDate] = useState('');
  const [contractDocument, setContractDocument] = useState<File | null>(null);
  const [contractFileInputKey, setContractFileInputKey] = useState(0);
  const [formError, setFormError] = useState<{ message: string; details?: string[] } | null>(null);
  const [isSubmitting, setIsSubmitting] = useState(false);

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
    setNewProjectNames([]);
    setNewProjectDraft('');
    setContractStartDate('');
    setContractEndDate('');
    setContractDocument(null);
    setContractFileInputKey((key) => key + 1);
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
    setSelectedProjectIds(org.projectIds || []);
    setNewProjectNames([]);
    setNewProjectDraft('');
    setContractStartDate(org.contractStartDate || '');
    setContractEndDate(org.contractEndDate || '');
    setContractDocument(null);
    setContractFileInputKey((key) => key + 1);
    setFormError(null);
    setIsModalOpen(true);
  };

  const handleAddNewProject = () => {
    const value = newProjectDraft.trim();
    if (!value) {
      return;
    }
    if (!newProjectNames.some((projectName) => projectName.toLowerCase() === value.toLowerCase())) {
      setNewProjectNames((previous) => [...previous, value]);
    }
    setNewProjectDraft('');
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

    if (!editingOrg && (!contractStartDate || !contractEndDate || !contractDocument)) {
      setFormError({ message: 'Contract start date, end date, and contract document are required.' });
      return;
    }

    if (editingOrg &&
        !contractDocument &&
        (contractStartDate !== (editingOrg.contractStartDate || '') ||
         contractEndDate !== (editingOrg.contractEndDate || ''))) {
      setFormError({ message: 'Upload a replacement contract when changing contract dates.' });
      return;
    }

    if (contractStartDate && contractEndDate && contractStartDate > contractEndDate) {
      setFormError({ message: 'Contract start date must be on or before its end date.' });
      return;
    }

    if (contractDocument && contractDocument.size > 10 * 1024 * 1024) {
      setFormError({ message: 'Contract document must be no larger than 10 MB.' });
      return;
    }

    setIsSubmitting(true);
    let organizationProfileSaved = false;
    try {
      if (editingOrg) {
        await organizationsApi.updateOrganization(editingOrg.id, {
          name: name.trim(),
          email: email.trim() || undefined,
          phone: phone.trim() || undefined,
          address: address.trim() || undefined,
          isActive,
          projectIds: selectedProjectIds,
          newProjectNames,
        });
        organizationProfileSaved = true;
        if (contractDocument) {
          if (!contractStartDate || !contractEndDate) {
            throw new Error('Provide both contract dates before uploading a replacement contract.');
          }
          await organizationsApi.renewContract(editingOrg.id, {
            contractStartDate,
            contractEndDate,
            contractDocument,
          });
          setSuccessMessage(`Organization "${name.trim()}" updated and contract renewed successfully.`);
        } else {
          setSuccessMessage(`Organization "${name.trim()}" updated successfully.`);
        }
      } else {
        await organizationsApi.createOrganizationWithContract({
          name: name.trim(),
          email: email.trim() || undefined,
          phone: phone.trim() || undefined,
          address: address.trim() || undefined,
          isActive,
          projectIds: selectedProjectIds,
          newProjectNames,
          contractStartDate,
          contractEndDate,
          contractDocument: contractDocument!,
        });
        setSuccessMessage(`Organization "${name.trim()}" and its support contract registered successfully.`);
      }
      setIsModalOpen(false);
      loadOrganizations();
    } catch (err: any) {
      setFormError({
        message: organizationProfileSaved
          ? `Organization details were saved, but contract renewal failed: ${err.message || 'Please try again.'}`
          : err.message || (editingOrg ? 'Failed to save organization.' : 'Failed to register organization.'),
        details: err.errors,
      });
      if (organizationProfileSaved) {
        loadOrganizations();
      }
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

  const handleDownloadContract = async (org: Organization) => {
    if (!org.currentContractId) return;
    try {
      const file = await organizationsApi.getContractDocument(org.id, org.currentContractId);
      const fileUrl = URL.createObjectURL(file);
      const link = document.createElement('a');
      link.href = fileUrl;
      link.download = org.contractFileName || 'organization-contract';
      link.click();
      URL.revokeObjectURL(fileUrl);
    } catch (err: any) {
      setPageError({
        message: err.message || 'Failed to download organization contract.',
        details: err.errors,
      });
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
          <span className="org-project-count">
            <ProjectIcon size={13} />
            {o.projectCount}
            <span className="org-project-count-label">
              {o.projectCount === 1 ? 'project' : 'projects'}
            </span>
          </span>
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
                    onClick={() => handleDownloadContract(o)}
                    title="Download contract"
                    aria-label={`Download contract for ${o.name}`}
                  >
                    <PdfIcon size={14} />
                  </button>
                )}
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
          {!readOnly && (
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

          <div className="org-form-section">
            <div className="org-form-section-head">
              <h3 className="org-form-section-title">
                Linked Projects
                <span className="org-form-section-count">
                  {selectedProjectIds.length + newProjectNames.length}
                </span>
              </h3>
              <p className="org-form-section-desc">
                Pick registered projects or create new ones inline. Projects can be shared across organizations.
              </p>
            </div>

            {projects.length > 0 && (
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
            )}
            {projects.length === 0 && (
              <p className="org-project-hint">
                No projects registered yet. Create one below and it will be linked automatically.
              </p>
            )}

            <Input
              label="Create a Project"
              value={newProjectDraft}
              onChange={(e) => setNewProjectDraft(e.target.value)}
              onKeyDown={(e) => {
                if (e.key === 'Enter') {
                  e.preventDefault();
                  handleAddNewProject();
                }
              }}
              helperText="Type a project name and press Add if it does not exist yet."
            />
            <div className="flex justify-end -mt-2 mb-3">
              <Button
                type="button"
                variant="outline"
                size="sm"
                onClick={handleAddNewProject}
                disabled={!newProjectDraft.trim()}
              >
                Add Project
              </Button>
            </div>
            {newProjectNames.length > 0 && (
              <div className="org-staged-projects">
                {newProjectNames.map((projectName) => (
                  <span key={projectName} className="org-staged-project-chip">
                    <ProjectIcon size={12} />
                    <span>{projectName}</span>
                    <button
                      type="button"
                      className="org-chip-remove"
                      onClick={() => setNewProjectNames((previous) => previous.filter((name) => name !== projectName))}
                      aria-label={`Remove ${projectName}`}
                      title={`Remove ${projectName}`}
                    >
                      ×
                    </button>
                  </span>
                ))}
              </div>
            )}
          </div>
          <div className="org-form-section">
            <div className="org-form-section-head">
              <h3 className="org-form-section-title">Support Contract</h3>
              <p className="org-form-section-desc">
                Renewal notices go to linked customer users, Marketing Heads, and Support Heads.
                Support access ends automatically when the contract expires.
              </p>
            </div>
            <div className="user-form-grid">
              <Input
                label={editingOrg ? 'Replacement contract from' : 'Contract from'}
                type="date"
                required={!editingOrg}
                value={contractStartDate}
                onChange={(e) => setContractStartDate(e.target.value)}
              />
              <Input
                label={editingOrg ? 'Replacement contract to' : 'Contract to'}
                type="date"
                required={!editingOrg}
                value={contractEndDate}
                onChange={(e) => setContractEndDate(e.target.value)}
              />
            </div>
            <Input
              key={contractFileInputKey}
              label={editingOrg ? 'Replacement Contract Document (Optional)' : 'Contract Document'}
              type="file"
              accept=".pdf,.png,.jpg,.jpeg,application/pdf,image/png,image/jpeg"
              required={!editingOrg}
              onChange={(e) => setContractDocument(e.target.files?.[0] || null)}
              helperText={editingOrg
                ? `Upload a new PDF or image to renew. Current document: ${editingOrg.contractFileName || 'none'}`
                : 'Required. PDF, PNG, or JPEG, up to 10 MB.'}
            />
            {editingOrg?.currentContractId && (
              <Button
                type="button"
                variant="outline"
                size="sm"
                onClick={() => handleDownloadContract(editingOrg)}
                className="mb-3"
              >
                <PdfIcon size={14} /> Download Current Contract
              </Button>
            )}
          </div>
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
