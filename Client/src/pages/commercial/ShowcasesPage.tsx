import React, { useEffect, useState } from 'react';
import { clientAccountsApi } from '../../api/commercialApi';
import { Alert } from '../../components/common/Alert';
import { Badge } from '../../components/common/Badge';
import type { BadgeVariant } from '../../components/common/Badge';
import { Button } from '../../components/common/Button';
import { Modal } from '../../components/common/Modal';
import { Table } from '../../components/common/Table';
import type { Column } from '../../components/common/Table';
import { StarIcon } from '../../components/icons/Icons';
import { useAuth } from '../../context/AuthContext';
import type { ClientShowcase, PromotionStatus, UpdateShowcaseRequest } from '../../types';
import { UserRole } from '../../types';

const STATUS: Record<PromotionStatus, { label: string; variant: BadgeVariant }> = {
  NotRequested: { label: 'Not requested', variant: 'neutral' },
  Requested: { label: 'To do', variant: 'warning' },
  InProgress: { label: 'In progress', variant: 'info' },
  Published: { label: 'Published', variant: 'success' },
  Declined: { label: 'Declined', variant: 'neutral' },
};

/** Customers that agreed to be featured. Social Media plans and publishes posts about them and their projects. */
export const ShowcasesPage: React.FC = () => {
  const { role } = useAuth();
  const canManage = role === UserRole.SocialMedia || role === UserRole.MarketingHead || role === UserRole.Admin;
  const [items, setItems] = useState<ClientShowcase[]>([]);
  const [isLoading, setIsLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const [editing, setEditing] = useState<ClientShowcase | null>(null);

  const load = async () => {
    setIsLoading(true);
    try {
      setItems(await clientAccountsApi.getShowcases());
      setError(null);
    } catch (err: any) {
      setError(err.message || 'Failed to load showcases.');
    } finally {
      setIsLoading(false);
    }
  };

  useEffect(() => {
    load();
  }, []);

  const columns: Column<ClientShowcase>[] = [
    {
      key: 'customer',
      header: 'CUSTOMER & PROJECT',
      render: (s) => (
        <div>
          <div className="font-semibold text-dark">{s.organizationName}</div>
          <div className="text-xs text-muted">{s.projectName}</div>
        </div>
      ),
    },
    {
      key: 'about',
      header: 'ABOUT THE PROJECT',
      render: (s) => <span className="text-xs text-muted">{s.projectDescription || '—'}</span>,
    },
    {
      key: 'status',
      header: 'STATUS',
      render: (s) => {
        const status = STATUS[s.promotionStatusName] || STATUS.Requested;
        return (
          <div>
            <Badge variant={status.variant}>{status.label}</Badge>
            {s.promotionUrl && (
              <div className="text-xs" style={{ marginTop: '4px' }}>
                <a href={s.promotionUrl} target="_blank" rel="noopener noreferrer">View post</a>
              </div>
            )}
          </div>
        );
      },
    },
    {
      key: 'notes',
      header: 'NOTES',
      render: (s) => <span className="text-xs">{s.promotionNotes || '—'}</span>,
    },
    ...(canManage
      ? [
          {
            key: 'actions',
            header: 'ACTION',
            align: 'right' as const,
            render: (s: ClientShowcase) => (
              <Button variant="outline" size="sm" onClick={() => setEditing(s)}>Update</Button>
            ),
          },
        ]
      : []),
  ];

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: '16px' }}>
      <section className="orgs-hero">
        <div className="orgs-hero-main">
          <span className="orgs-hero-mark">
            <StarIcon size={20} />
          </span>
          <div className="orgs-hero-copy">
            <span className="orgs-eyebrow">Social Media</span>
            <h2 className="main-page-title orgs-hero-title">Customer Showcases</h2>
            <p className="orgs-hero-subtitle">
              Customers who agreed to be featured, with the project they use. Only these customers may appear in posts.
            </p>
          </div>
        </div>
      </section>

      {error && <Alert variant="error" message={error} onClose={() => setError(null)} />}
      {notice && <Alert variant="success" message={notice} onClose={() => setNotice(null)} />}

      <Table
        columns={columns}
        data={items}
        keyExtractor={(s) => s.accountId}
        isLoading={isLoading}
        emptyTitle="No customers to feature yet"
        emptyMessage="Customer Relations adds a customer here once the customer agrees to be featured."
        emptyIcon={<StarIcon size={28} />}
      />

      {editing && (
        <UpdateShowcaseModal
          showcase={editing}
          onClose={() => setEditing(null)}
          onSaved={(message) => {
            setNotice(message);
            setEditing(null);
            load();
          }}
        />
      )}
    </div>
  );
};

const UpdateShowcaseModal: React.FC<{ showcase: ClientShowcase; onClose: () => void; onSaved: (message: string) => void }> = ({ showcase, onClose, onSaved }) => {
  const initial: UpdateShowcaseRequest['status'] =
    showcase.promotionStatusName === 'Published' || showcase.promotionStatusName === 'Declined' ? showcase.promotionStatusName : 'InProgress';
  const [status, setStatus] = useState<UpdateShowcaseRequest['status']>(initial);
  const [url, setUrl] = useState(showcase.promotionUrl || '');
  const [notes, setNotes] = useState(showcase.promotionNotes || '');
  const [isSaving, setIsSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const submit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (status === 'Published' && !url.trim().startsWith('https://')) {
      setError('Add the https link to the published post.');
      return;
    }
    setIsSaving(true);
    try {
      await clientAccountsApi.updateShowcase(showcase.accountId, { status, url: url.trim() || undefined, notes: notes.trim() || undefined });
      onSaved(`${showcase.organizationName} showcase updated.`);
    } catch (err: any) {
      setError(err.message || 'Failed to update the showcase.');
    } finally {
      setIsSaving(false);
    }
  };

  return (
    <Modal isOpen onClose={onClose} title="Update showcase" description={`${showcase.organizationName} · ${showcase.projectName}`} size="md">
      <form onSubmit={submit} style={{ display: 'flex', flexDirection: 'column', gap: '12px' }}>
        {error && <Alert variant="error" message={error} />}
        <div>
          <label className="form-label text-xs">Status</label>
          <select className="form-input w-full" value={status} onChange={(e) => setStatus(e.target.value as UpdateShowcaseRequest['status'])}>
            <option value="InProgress">In progress</option>
            <option value="Published">Published</option>
            <option value="Declined">Not going ahead</option>
          </select>
        </div>
        <div>
          <label className="form-label text-xs">Link to the post {status === 'Published' ? '*' : '(optional)'}</label>
          <input type="url" className="form-input w-full" placeholder="https://" maxLength={500} value={url} onChange={(e) => setUrl(e.target.value)} />
        </div>
        <div>
          <label className="form-label text-xs">Notes</label>
          <textarea className="form-input w-full" rows={3} maxLength={500} value={notes} onChange={(e) => setNotes(e.target.value)} style={{ resize: 'vertical' }} />
        </div>
        <div style={{ display: 'flex', justifyContent: 'flex-end', gap: '8px' }}>
          <Button type="button" variant="outline" size="sm" onClick={onClose} disabled={isSaving}>Cancel</Button>
          <Button type="submit" variant="primary" size="sm" isLoading={isSaving}>Save</Button>
        </div>
      </form>
    </Modal>
  );
};
