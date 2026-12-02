import React, { useEffect, useState } from 'react';
import { organizationsApi } from '../../api/organizationsApi';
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
import { PlusIcon, EditIcon, TrashIcon, BuildingIcon, PdfIcon } from '../../components/icons/Icons';
import { exportToPdf } from '../../utils/exportUtils';
import type { Organization, ServiceCatalogItem } from '../../types';
import { validateEmail, validatePhone, sanitizePhoneInput } from '../../utils/validation';

export interface OrganizationsPageProps {
  readOnly?: boolean;
}

export const OrganizationsPage: React.FC<OrganizationsPageProps> = ({ readOnly = false }) => {
  const [organizations, setOrganizations] = useState<Organization[]>([]);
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
  const [selectedServiceIds, setSelectedServiceIds] = useState<string[]>([]);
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

  useEffect(() => {
    if (!readOnly) {
      loadServiceCatalog();
    }
  }, [readOnly]);

  const handleOpenCreateModal = () => {
    setEditingOrg(null);
    setName('');
    setEmail('');
    setPhone('');
    setPhoneError(null);
    setEmailError(null);
    setAddress('');
    setIsActive(true);
    setSelectedServiceIds([]);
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
    setSelectedServiceIds(org.serviceCatalogItemIds || []);
    setContractStartDate(org.contractStartDate || '');
    setContractEndDate(org.contractEndDate || '');
    setContractDocument(null);
    setContractFileInputKey((key) => key + 1);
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

    if (!editingOrg && (!contractStartDate || !contractEndDate || !contractDocument)) {
      setFormError({ message: 'Contract start date, end date, and contract document are required.' });
      return;
    }

    if (!editingOrg && selectedServiceIds.length === 0) {
      setFormError({ message: 'Select at least one project or service from the catalog.' });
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
          serviceCatalogItemIds: selectedServiceIds,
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
          serviceCatalogItemIds: selectedServiceIds,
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
        <div className="agent-cell">
          <span className="agent-avatar"><BuildingIcon size={14} /></span>
          <div>
            <div className="font-semibold text-dark">{o.name}</div>
          </div>
        </div>
      ),
    },
    {
      key: 'contact',
      header: 'CONTACT',
      render: (o) => (
        <div>
          <div className="text-sm">{o.email || '—'}</div>
          <div className="text-xs text-muted">{o.phone || '—'}</div>
        </div>
      ),
    },
    {
      key: 'projectCount',
      header: 'PROJECTS',
      render: (o) => (
        <Badge variant="purple" size="sm">
          {o.projectCount} projects
        </Badge>
      ),
    },
    {
      key: 'serviceNames',
      header: 'CONTRACTED SERVICES',
      render: (o) => <span className="text-sm">{o.serviceNames?.join(', ') || '—'}</span>,
    },
    {
      key: 'contractEndDate',
      header: 'CONTRACT ENDS',
      render: (o) => (
        <div>
          <div className="text-sm">{o.contractEndDate || '—'}</div>
          {o.contractStatus && (
            <Badge variant={o.contractStatus === 'Current' ? 'success' : 'neutral'} size="sm">
              {o.contractStatus}
            </Badge>
          )}
        </div>
      ),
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
                  >
                    <PdfIcon size={14} />
                  </button>
                )}
                <button
                  type="button"
                  className="icon-action-btn"
                  onClick={() => handleOpenEditModal(o)}
                  title="Edit Organization"
                >
                  <EditIcon size={14} />
                </button>
                <button
                  type="button"
                  className="icon-action-btn danger"
                  onClick={() => handleDelete(o)}
                  title="Delete Organization"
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
      <div className="page-header-row mb-3 flex-wrap gap-2">
        <div>
          <h2 className="main-page-title">
            {readOnly ? 'Customer Organizations Directory' : 'Customer Organizations'}
          </h2>
        </div>

        {!readOnly && (
          <Button
            variant="outline"
            size="sm"
            onClick={() => {
              setCatalogEditingItem(null);
              setCatalogName('');
              setCatalogDescription('');
              setCatalogItemIsActive(true);
              setCatalogError(null);
              setIsCatalogModalOpen(true);
            }}
          >
            Manage Project / Service Catalog
          </Button>
        )}

        <Button
          variant="outline"
          size="sm"
          onClick={handleExportPdf}
          className="flex items-center gap-1.5"
          title="Export directory as PDF"
        >
          <PdfIcon size={14} />
          <span>Export Directory (.pdf)</span>
        </Button>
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
          !readOnly ? (
            <Button
              variant="primary"
              size="sm"
              leftIcon={<PlusIcon size={15} />}
              onClick={handleOpenCreateModal}
            >
              Add Organization
            </Button>
          ) : undefined
        }
      />

      <div className="content-card">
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
          <Select
            label="Projects / Services Included"
            multiple
            size={4}
            value={selectedServiceIds}
            onChange={(e) => setSelectedServiceIds(
              Array.from(e.currentTarget.selectedOptions, (option) => option.value)
            )}
            options={serviceCatalog
              .filter((item) => item.isActive || selectedServiceIds.includes(item.id))
              .map((item) => ({
                value: item.id,
                label: item.isActive ? item.name : `${item.name} (Inactive)`,
              }))}
            helperText="Choose catalog items covered by this organization’s agreement. Hold Ctrl or Command to select multiple."
          />
          <div className="config-section-heading mt-3">
            <div>
              <h3 className="config-section-title">Support Contract</h3>
              <p className="config-section-description">
                Renewal notices go to linked client portal users, Marketing Leads, and Support Team Leads.
                Support access ends automatically when the contract expires.
              </p>
            </div>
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
          {editingOrg && (
            <div className="form-group">
              <label className="checkbox-label mt-2">
                <input
                  type="checkbox"
                  checked={isActive}
                  onChange={(e) => setIsActive(e.target.checked)}
                />
                <span>Organization is Active</span>
              </label>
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

      <Modal
        isOpen={isCatalogModalOpen}
        onClose={() => setIsCatalogModalOpen(false)}
        title="Project / Service Catalog"
        description="Maintain reusable project or service offerings that can be included in organization contracts."
      >
        {catalogError && (
          <Alert
            variant="error"
            message={catalogError}
            onClose={() => setCatalogError(null)}
          />
        )}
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
          <div className="modal-actions-right mb-3">
            {catalogEditingItem && (
              <Button
                type="button"
                variant="outline"
                size="sm"
                onClick={() => {
                  setCatalogEditingItem(null);
                  setCatalogName('');
                  setCatalogDescription('');
                  setCatalogItemIsActive(true);
                  setCatalogError(null);
                }}
              >
                Add Another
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
        <div className="catalog-item-list">
          {serviceCatalog.length === 0 ? (
            <p className="text-sm text-muted">No catalog entries yet.</p>
          ) : serviceCatalog.map((item) => (
            <div key={item.id} className="page-header-row flex-wrap gap-2 py-2">
              <div>
                <strong>{item.name}</strong>
                {item.description && <div className="text-xs text-muted">{item.description}</div>}
                {!item.isActive && <Badge variant="neutral" size="sm">Inactive</Badge>}
              </div>
              <Button
                type="button"
                variant="ghost"
                size="sm"
                onClick={() => handleEditCatalogItem(item)}
              >
                <EditIcon size={14} /> Edit
              </Button>
            </div>
          ))}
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
