import React, { useState, useEffect } from 'react';
import { leadsApi } from '../../api/commercialApi';
import { organizationsApi } from '../../api/organizationsApi';
import { usersApi } from '../../api/usersApi';
import { Modal } from '../common/Modal';
import { Button } from '../common/Button';
import { Alert } from '../common/Alert';
import { Badge } from '../common/Badge';
import type { ConvertLeadResult, Lead, ServiceCatalogItem, UserProfile } from '../../types';

interface ConvertLeadModalProps {
  lead: Lead | null;
  isOpen: boolean;
  onClose: () => void;
  onLeadConverted: () => void;
}

export const ConvertLeadModal: React.FC<ConvertLeadModalProps> = ({
  lead,
  isOpen,
  onClose,
  onLeadConverted,
}) => {
  const [supportWindowMonths, setSupportWindowMonths] = useState(12);
  const [specialistUserId, setSpecialistUserId] = useState('');
  const [specialists, setSpecialists] = useState<UserProfile[]>([]);
  const [serviceCatalog, setServiceCatalog] = useState<ServiceCatalogItem[]>([]);
  const [serviceCatalogItemIds, setServiceCatalogItemIds] = useState<string[]>([]);
  const [contractStartDate, setContractStartDate] = useState('');
  const [contractEndDate, setContractEndDate] = useState('');
  const [contractDocument, setContractDocument] = useState<File | null>(null);

  const [isLoading, setIsLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [result, setResult] = useState<ConvertLeadResult | null>(null);

  useEffect(() => {
    if (!isOpen) return;
    let isCurrent = true;
    const loadOnboardingOptions = async () => {
      try {
        const [users, catalog] = await Promise.all([
          usersApi.getUsers({ pageSize: 100 }),
          organizationsApi.getServiceCatalog(),
        ]);
        if (!isCurrent) return;
        setSpecialists(users.items || []);
        setServiceCatalog(catalog.filter((item) => item.isActive));
      } catch (err) {
        if (isCurrent) setError(getErrorMessage(err, 'Failed to load onboarding options.'));
      }
    };
    void loadOnboardingOptions();
    return () => {
      isCurrent = false;
    };
  }, [isOpen]);

  const resetAndClose = () => {
    setResult(null);
    setError(null);
    setSupportWindowMonths(12);
    setSpecialistUserId('');
    setServiceCatalogItemIds([]);
    setContractStartDate('');
    setContractEndDate('');
    setContractDocument(null);
    onClose();
  };

  const handleConvert = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!lead || !contractDocument) return;
    if (serviceCatalogItemIds.length === 0) {
      setError('Select at least one project or service.');
      return;
    }

    setIsLoading(true);
    setError(null);
    try {
      const res = await leadsApi.convertToClient(lead.id, {
        supportWindowMonths,
        primarySupportSpecialistUserId: specialistUserId || undefined,
        serviceCatalogItemIds,
        contractStartDate,
        contractEndDate,
        contractDocument,
      });
      setResult(res);
      onLeadConverted();
    } catch (err) {
      setError(getErrorMessage(err, 'Failed to convert lead to customer organization.'));
    } finally {
      setIsLoading(false);
    }
  };

  if (!isOpen || !lead) return null;

  return (
    <Modal
      isOpen={isOpen}
      onClose={resetAndClose}
      title="1-Click Lead-to-Client Onboarding"
      description="Creates the organization, assigns its catalog services, records the signed contract, and provisions its primary contact and project."
      size="md"
    >
      {result ? (
        <div style={{ display: 'flex', flexDirection: 'column', gap: '16px', padding: '10px 0' }}>
          <Alert variant="success" message={result.message} />

          <div
            style={{
              padding: '16px',
              borderRadius: '8px',
              backgroundColor: 'rgba(16, 185, 129, 0.06)',
              border: '1px solid rgba(16, 185, 129, 0.25)',
              fontSize: '0.85rem',
              display: 'flex',
              flexDirection: 'column',
              gap: '8px',
            }}
          >
            <div><strong>Created Organization:</strong> {result.organizationName}</div>
            <div><strong>Provisioned Project:</strong> {result.projectName}</div>
            <div><strong>Primary Contact:</strong> {result.contactPersonName}</div>
            <div><strong>Modules Deployed:</strong> {result.modulesProvisionedCount} active module(s)</div>
            <div><strong>Warranty Coverage:</strong> {supportWindowMonths} Months Active Support Window</div>
            <div><strong>Contract Coverage:</strong> {contractStartDate} to {contractEndDate}</div>
          </div>

          <div style={{ display: 'flex', justifyContent: 'flex-end', marginTop: '10px' }}>
            <Button variant="primary" size="sm" onClick={resetAndClose}>
              Done & View Pipeline
            </Button>
          </div>
        </div>
      ) : (
        <form onSubmit={handleConvert} style={{ display: 'flex', flexDirection: 'column', gap: '14px' }}>
          {error && <Alert variant="danger" message={error} />}

          {/* Lead Summary Overview */}
          <div
            style={{
              padding: '12px 14px',
              borderRadius: '8px',
              backgroundColor: 'var(--bg-secondary-surface)',
              border: '1px solid var(--border)',
              fontSize: '0.82rem',
              display: 'flex',
              flexDirection: 'column',
              gap: '6px',
            }}
          >
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
              <span style={{ fontWeight: 700, fontSize: '0.9rem', color: 'var(--text-dark)' }}>
                {lead.organizationName}
              </span>
              <Badge variant="success">Stage: {lead.stageName}</Badge>
            </div>
            <div><strong>Contact:</strong> {lead.fullName} ({lead.phoneNumber} · {lead.email})</div>
            <div><strong>Region:</strong> {lead.region}</div>
            <div><strong>Contract Value:</strong> {lead.estimatedValueETB.toLocaleString()} ETB</div>
            {lead.interestedModules && (
              <div><strong>Scope Modules:</strong> {lead.interestedModules}</div>
            )}
          </div>

          {/* Support Window Months */}
          <div>
            <label className="form-label text-xs" htmlFor="lead-service-catalog">Projects / Services *</label>
            <select
              id="lead-service-catalog"
              className="form-input w-full"
              style={{ width: '100%', minHeight: '90px', fontSize: '0.85rem' }}
              multiple
              required
              value={serviceCatalogItemIds}
              onChange={(e) => setServiceCatalogItemIds(
                Array.from(e.target.selectedOptions, (option) => option.value)
              )}
            >
              {serviceCatalog.map((item) => (
                <option key={item.id} value={item.id}>{item.name}</option>
              ))}
            </select>
            {serviceCatalog.length === 0 && (
              <div className="text-xs text-red-600">Add an active project or service to the catalog before conversion.</div>
            )}
          </div>

          <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: '10px' }}>
            <div>
              <label className="form-label text-xs" htmlFor="lead-contract-start">Contract starts *</label>
              <input
                id="lead-contract-start"
                type="date"
                className="form-input w-full"
                value={contractStartDate}
                onChange={(e) => setContractStartDate(e.target.value)}
                required
              />
            </div>
            <div>
              <label className="form-label text-xs" htmlFor="lead-contract-end">Contract ends *</label>
              <input
                id="lead-contract-end"
                type="date"
                className="form-input w-full"
                value={contractEndDate}
                onChange={(e) => setContractEndDate(e.target.value)}
                required
              />
            </div>
          </div>

          <div>
            <label className="form-label text-xs" htmlFor="lead-contract-document">Signed contract (PDF or image) *</label>
            <input
              id="lead-contract-document"
              type="file"
              className="form-input w-full"
              accept=".pdf,.png,.jpg,.jpeg,application/pdf,image/png,image/jpeg"
              onChange={(e) => setContractDocument(e.target.files?.[0] || null)}
              required
            />
            <div className="text-xs">Maximum file size: 10 MB.</div>
          </div>

          <div>
            <label className="form-label text-xs">Included Warranty / Support Window (Months) *</label>
            <select
              className="form-input w-full"
              style={{ width: '100%', fontSize: '0.85rem' }}
              value={supportWindowMonths}
              onChange={(e) => setSupportWindowMonths(Number(e.target.value))}
              required
            >
              <option value={6}>6 Months Complimentary Support</option>
              <option value={12}>12 Months (1 Year Standard Warranty)</option>
              <option value={24}>24 Months (2 Years Enterprise Agreement)</option>
              <option value={36}>36 Months (3 Years Strategic Partner)</option>
            </select>
          </div>

          {/* Primary Support Specialist Allocation */}
          <div>
            <label className="form-label text-xs">Initial Support Specialist Allocation (Optional)</label>
            <select
              className="form-input w-full"
              style={{ width: '100%', fontSize: '0.85rem' }}
              value={specialistUserId}
              onChange={(e) => setSpecialistUserId(e.target.value)}
            >
              <option value="">-- Assign Later in Operations Desk --</option>
              {specialists.map((s) => (
                <option key={s.id} value={s.id}>
                  {s.fullName} ({s.role})
                </option>
              ))}
            </select>
          </div>

          {/* Actions */}
          <div style={{ display: 'flex', justifyContent: 'flex-end', gap: '8px', marginTop: '10px' }}>
            <Button type="button" variant="outline" size="sm" onClick={resetAndClose} disabled={isLoading}>
              Cancel
            </Button>
            <Button type="submit" variant="primary" size="sm" isLoading={isLoading}>
              Convert & provision client
            </Button>
          </div>
        </form>
      )}
    </Modal>
  );
};

function getErrorMessage(error: unknown, fallback: string): string {
  return error instanceof Error ? error.message : fallback;
}
