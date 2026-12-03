import React, { useEffect, useState } from 'react';
import { campaignsApi } from '../../api/commercialApi';
import { Modal } from '../common/Modal';
import { Button } from '../common/Button';
import { Alert } from '../common/Alert';
import type { Campaign, CampaignStatus } from '../../types';

interface UpdateCampaignModalProps {
  campaign: Campaign | null;
  isOpen: boolean;
  onClose: () => void;
  onCampaignUpdated: () => void;
}

export const UpdateCampaignModal: React.FC<UpdateCampaignModalProps> = ({
  campaign,
  isOpen,
  onClose,
  onCampaignUpdated,
}) => {
  const [status, setStatus] = useState<CampaignStatus>('Planning');
  const [actualSpendETB, setActualSpendETB] = useState<number>(0);
  const [budgetETB, setBudgetETB] = useState<number>(0);
  const [description, setDescription] = useState('');
  const [isLoading, setIsLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (!campaign) return;
    setStatus(campaign.status);
    setActualSpendETB(campaign.actualSpendETB);
    setBudgetETB(campaign.budgetETB);
    setDescription(campaign.description || '');
    setError(null);
  }, [campaign]);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!campaign) return;

    if (Number(actualSpendETB) > Number(budgetETB)) {
      setError('Actual spend cannot exceed the allocated budget.');
      return;
    }

    setIsLoading(true);
    setError(null);
    try {
      await campaignsApi.updateCampaign(campaign.id, {
        title: campaign.title,
        type: campaign.type,
        budgetETB: Number(budgetETB) || 0,
        actualSpendETB: Number(actualSpendETB) || 0,
        targetRegion: campaign.targetRegion,
        startDate: new Date(campaign.startDate).toISOString(),
        endDate: new Date(campaign.endDate).toISOString(),
        status,
        description: description.trim() || undefined,
      });
      onCampaignUpdated();
      onClose();
    } catch (err: any) {
      setError(err.message || 'Failed to update campaign.');
    } finally {
      setIsLoading(false);
    }
  };

  if (!isOpen || !campaign) return null;

  return (
    <Modal
      isOpen={isOpen}
      onClose={onClose}
      title="Update Campaign Progress"
      description={`${campaign.title} · ${campaign.typeName} · ${campaign.targetRegion}`}
      size="md"
    >
      <form onSubmit={handleSubmit} style={{ display: 'flex', flexDirection: 'column', gap: '14px' }}>
        {error && <Alert variant="danger" message={error} />}

        <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: '12px' }}>
          <div>
            <label className="form-label text-xs">Campaign Status</label>
            <select
              className="form-input w-full"
              style={{ width: '100%', fontSize: '0.85rem' }}
              value={status}
              onChange={(e) => setStatus(e.target.value as CampaignStatus)}
            >
              <option value="Planning">Planning</option>
              <option value="Active">Active</option>
              <option value="Completed">Completed</option>
              <option value="Cancelled">Cancelled</option>
            </select>
          </div>

          <div>
            <label className="form-label text-xs">Allocated Budget (ETB)</label>
            <input
              type="number"
              className="form-input w-full"
              value={budgetETB}
              onChange={(e) => setBudgetETB(Number(e.target.value))}
              style={{ width: '100%', fontSize: '0.85rem' }}
              min={0}
              step={5000}
            />
          </div>
        </div>

        <div>
          <label className="form-label text-xs">Actual Spend To Date (ETB)</label>
          <input
            type="number"
            className="form-input w-full"
            value={actualSpendETB}
            onChange={(e) => setActualSpendETB(Number(e.target.value))}
            style={{ width: '100%', fontSize: '0.85rem' }}
            min={0}
            step={1000}
          />
        </div>

        <div>
          <label className="form-label text-xs">Execution Notes</label>
          <textarea
            className="form-input w-full"
            rows={3}
            value={description}
            onChange={(e) => setDescription(e.target.value)}
            style={{ width: '100%', fontSize: '0.85rem', resize: 'vertical' }}
          />
        </div>

        <div style={{ display: 'flex', justifyContent: 'flex-end', gap: '8px', marginTop: '8px' }}>
          <Button type="button" variant="outline" size="sm" onClick={onClose} disabled={isLoading}>
            Cancel
          </Button>
          <Button type="submit" variant="primary" size="sm" isLoading={isLoading}>
            Save Update
          </Button>
        </div>
      </form>
    </Modal>
  );
};
