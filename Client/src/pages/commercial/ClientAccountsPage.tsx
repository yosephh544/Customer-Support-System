import React, { useEffect, useState } from 'react';
import { clientAccountsApi } from '../../api/commercialApi';
import { projectsApi } from '../../api/projectsApi';
import { usersApi } from '../../api/usersApi';
import { Alert } from '../../components/common/Alert';
import { Badge } from '../../components/common/Badge';
import type { BadgeVariant } from '../../components/common/Badge';
import { Button } from '../../components/common/Button';
import { Modal } from '../../components/common/Modal';
import { Pagination } from '../../components/common/Pagination';
import { Table } from '../../components/common/Table';
import type { Column } from '../../components/common/Table';
import { BuildingIcon, ClockIcon, HeadphonesIcon } from '../../components/icons/Icons';
import { useAuth } from '../../context/AuthContext';
import type { AccountHealth, ClientAccount, Project, UserProfile } from '../../types';
import { UserRole } from '../../types';

const HEALTH_LABELS: Record<AccountHealth, { label: string; variant: BadgeVariant }> = {
  NotAssessed: { label: 'Not assessed', variant: 'neutral' },
  Healthy: { label: 'Healthy', variant: 'success' },
  NeedsAttention: { label: 'Needs attention', variant: 'warning' },
  AtRisk: { label: 'At risk', variant: 'danger' },
};

const formatDate = (value?: string) =>
  value ? new Date(value.length === 10 ? `${value}T00:00:00` : value).toLocaleDateString(undefined, { month: 'short', day: 'numeric', year: 'numeric' }) : '—';

/**
 * Customers after the sale. Customer Relations officers see the customers assigned to them and record
 * follow-ups; the marketing head (and Admin) see everyone and assign officers.
 */
export const ClientAccountsPage: React.FC = () => {
  const { role } = useAuth();
  const isOfficer = role === UserRole.CustomerRelations;
  const canAssign = role === UserRole.MarketingHead || role === UserRole.Admin;
  const canFollowUp = isOfficer || canAssign;

  const [accounts, setAccounts] = useState<ClientAccount[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(10);
  const [searchTerm, setSearchTerm] = useState('');
  const [view, setView] = useState<'all' | 'due' | 'unassigned'>('all');
  const [isLoading, setIsLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const [officers, setOfficers] = useState<UserProfile[]>([]);

  const [selected, setSelected] = useState<ClientAccount | null>(null);
  const [mode, setMode] = useState<'details' | 'followUp' | 'refer' | null>(null);

  const load = async () => {
    setIsLoading(true);
    try {
      const res = await clientAccountsApi.getAccounts({
        pageNumber: page,
        pageSize,
        searchTerm: searchTerm.trim() || undefined,
        dueOnly: view === 'due' || undefined,
        unassignedOnly: view === 'unassigned' || undefined,
      });
      setAccounts(res.items || []);
      setTotalCount(res.totalCount || 0);
      setError(null);
    } catch (err: any) {
      setError(err.message || 'Failed to load customers.');
    } finally {
      setIsLoading(false);
    }
  };

  useEffect(() => {
    load();
  }, [page, pageSize, searchTerm, view]);

  useEffect(() => {
    if (!canAssign) return;
    usersApi
      .getUsers({ pageSize: 100, role: 'CustomerRelations' })
      .then((res) => setOfficers((res.items || []).filter((u) => u.isActive)))
      .catch(() => setOfficers([]));
  }, [canAssign]);

  const openAccount = async (account: ClientAccount, nextMode: 'details' | 'followUp' | 'refer') => {
    setNotice(null);
    try {
      setSelected(nextMode === 'details' ? await clientAccountsApi.getAccount(account.id) : account);
      setMode(nextMode);
    } catch (err: any) {
      setError(err.message || 'Failed to open this customer.');
    }
  };

  const closeModal = () => {
    setSelected(null);
    setMode(null);
  };

  const handleAssign = async (account: ClientAccount, officerId: string) => {
    try {
      await clientAccountsApi.assignRelationshipManager(account.id, officerId || null);
      setNotice(officerId ? `${account.organizationName} was assigned.` : `${account.organizationName} is now unassigned.`);
      load();
    } catch (err: any) {
      setError(err.message || 'Failed to assign the officer.');
    }
  };

  const handleShowcase = async (account: ClientAccount) => {
    try {
      await clientAccountsApi.requestShowcase(account.id);
      setNotice(`Social Media has been asked to feature ${account.organizationName}.`);
      load();
    } catch (err: any) {
      setError(err.message || 'Failed to request the showcase.');
    }
  };

  const columns: Column<ClientAccount>[] = [
    {
      key: 'customer',
      header: 'CUSTOMER & PROJECT',
      render: (a) => (
        <div>
          <div className="font-semibold text-dark">{a.organizationName}</div>
          <div className="text-xs text-muted">{a.projectName}</div>
        </div>
      ),
    },
    {
      key: 'health',
      header: 'HEALTH',
      render: (a) => {
        const health = HEALTH_LABELS[a.healthName] || HEALTH_LABELS.NotAssessed;
        return <Badge variant={health.variant}>{health.label}</Badge>;
      },
    },
    {
      key: 'followUp',
      header: 'NEXT FOLLOW-UP',
      render: (a) => (
        <div>
          <span className={a.isFollowUpDue ? 'font-semibold text-danger text-xs' : 'text-xs'}>
            {formatDate(a.nextFollowUpDate)}
            {a.isFollowUpDue ? ' · due' : ''}
          </span>
          <div className="text-xs text-muted">Last: {formatDate(a.lastFollowUpAt)}</div>
        </div>
      ),
    },
    {
      key: 'contract',
      header: 'CONTRACT ENDS',
      render: (a) => <span className="text-xs">{formatDate(a.contractEndDate)}</span>,
    },
    {
      key: 'officer',
      header: 'CUSTOMER RELATIONS',
      render: (a) =>
        canAssign ? (
          <select
            className="form-input"
            style={{ fontSize: '0.78rem', minWidth: '150px' }}
            value={a.relationshipManagerUserId || ''}
            onChange={(e) => handleAssign(a, e.target.value)}
            onClick={(e) => e.stopPropagation()}
          >
            <option value="">-- Unassigned --</option>
            {officers.map((o) => (
              <option key={o.id} value={o.id}>{o.fullName}</option>
            ))}
          </select>
        ) : (
          <span className="text-xs">{a.relationshipManagerName || 'Unassigned'}</span>
        ),
    },
    {
      key: 'actions',
      header: 'ACTIONS',
      align: 'right',
      render: (a) => (
        <div style={{ display: 'flex', gap: '6px', justifyContent: 'flex-end', flexWrap: 'wrap' }}>
          <Button variant="outline" size="sm" onClick={() => openAccount(a, 'details')}>History</Button>
          {canFollowUp && (
            <>
              <Button variant="primary" size="sm" onClick={() => openAccount(a, 'followUp')}>Log follow-up</Button>
              <Button variant="ghost" size="sm" onClick={() => openAccount(a, 'refer')}>Refer new project</Button>
              {(a.promotionStatusName === 'NotRequested' || a.promotionStatusName === 'Declined') && (
                <Button variant="ghost" size="sm" onClick={() => handleShowcase(a)} title="Only when the customer agreed to be featured">
                  Customer agreed to a showcase
                </Button>
              )}
            </>
          )}
        </div>
      ),
    },
  ];

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: '16px' }}>
      <section className="orgs-hero">
        <div className="orgs-hero-main">
          <span className="orgs-hero-mark">
            <HeadphonesIcon size={20} />
          </span>
          <div className="orgs-hero-copy">
            <span className="orgs-eyebrow">Customer Relations</span>
            <h2 className="main-page-title orgs-hero-title">{isOfficer ? 'My Customers' : 'Customer Accounts'}</h2>
            <p className="orgs-hero-subtitle">
              After Sales closes a deal, Customer Relations follows up on how each project is going. New projects
              a customer wants go back to Sales as a referral.
            </p>
            <div className="orgs-hero-meta">
              <span className="orgs-meta-chip">
                <BuildingIcon size={13} />
                <strong>{totalCount}</strong> customer {totalCount === 1 ? 'project' : 'projects'}
              </span>
            </div>
          </div>
        </div>
      </section>

      {error && <Alert variant="error" message={error} onClose={() => setError(null)} />}
      {notice && <Alert variant="success" message={notice} onClose={() => setNotice(null)} />}

      <div style={{ display: 'flex', gap: '10px', flexWrap: 'wrap', alignItems: 'center' }}>
        <input
          type="search"
          className="form-input"
          placeholder="Search customer or project"
          value={searchTerm}
          onChange={(e) => {
            setSearchTerm(e.target.value);
            setPage(1);
          }}
          style={{ minWidth: '240px', fontSize: '0.85rem' }}
        />
        <select
          className="form-input"
          value={view}
          onChange={(e) => {
            setView(e.target.value as 'all' | 'due' | 'unassigned');
            setPage(1);
          }}
          style={{ fontSize: '0.85rem' }}
        >
          <option value="all">All customers</option>
          <option value="due">Follow-up due</option>
          {!isOfficer && <option value="unassigned">No officer assigned</option>}
        </select>
      </div>

      <Table
        columns={columns}
        data={accounts}
        keyExtractor={(a) => a.id}
        isLoading={isLoading}
        emptyTitle={isOfficer ? 'No customers assigned to you yet' : 'No customers found'}
        emptyMessage={isOfficer ? 'The marketing head assigns customers to you after Sales closes a deal.' : 'Customers appear here once Sales converts a deal.'}
        emptyIcon={<ClockIcon size={28} />}
      />
      <Pagination
        currentPage={page}
        totalCount={totalCount}
        pageSize={pageSize}
        onPageChange={setPage}
        onPageSizeChange={(size: number) => {
          setPageSize(size);
          setPage(1);
        }}
      />

      {selected && mode === 'details' && <AccountHistoryModal account={selected} onClose={closeModal} />}
      {selected && mode === 'followUp' && (
        <FollowUpModal
          account={selected}
          onClose={closeModal}
          onSaved={() => {
            setNotice(`Follow-up for ${selected.organizationName} recorded.`);
            closeModal();
            load();
          }}
        />
      )}
      {selected && mode === 'refer' && (
        <ReferProjectModal
          account={selected}
          onClose={closeModal}
          onSaved={() => {
            setNotice(`New project for ${selected.organizationName} referred to Sales.`);
            closeModal();
          }}
        />
      )}
    </div>
  );
};

const AccountHistoryModal: React.FC<{ account: ClientAccount; onClose: () => void }> = ({ account, onClose }) => (
  <Modal isOpen onClose={onClose} title={`${account.organizationName} · ${account.projectName}`} description="Follow-up history" size="lg">
    {account.followUps.length === 0 ? (
      <p className="text-muted text-sm">No follow-ups recorded yet.</p>
    ) : (
      <div style={{ display: 'flex', flexDirection: 'column', gap: '10px' }}>
        {account.followUps.map((f) => {
          const health = HEALTH_LABELS[f.healthName] || HEALTH_LABELS.NotAssessed;
          return (
            <div key={f.id} style={{ border: '1px solid var(--border)', borderRadius: '8px', padding: '10px 12px' }}>
              <div style={{ display: 'flex', justifyContent: 'space-between', gap: '8px', fontSize: '0.8rem' }}>
                <span>
                  <strong>{formatDate(f.createdAt)}</strong> · {f.channel} · {f.recordedByName || 'Officer'}
                </span>
                <Badge variant={health.variant}>{health.label}</Badge>
              </div>
              <p style={{ margin: '6px 0 0 0', fontSize: '0.85rem', whiteSpace: 'pre-wrap' }}>{f.notes}</p>
            </div>
          );
        })}
      </div>
    )}
  </Modal>
);

const FollowUpModal: React.FC<{ account: ClientAccount; onClose: () => void; onSaved: () => void }> = ({ account, onClose, onSaved }) => {
  const [channel, setChannel] = useState('Call');
  const [health, setHealth] = useState<AccountHealth>('Healthy');
  const [notes, setNotes] = useState('');
  const [nextDate, setNextDate] = useState('');
  const [isSaving, setIsSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const submit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!notes.trim()) {
      setError('Write down what was discussed.');
      return;
    }
    setIsSaving(true);
    try {
      await clientAccountsApi.addFollowUp(account.id, { channel, health, notes: notes.trim(), nextFollowUpDate: nextDate || undefined });
      onSaved();
    } catch (err: any) {
      setError(err.message || 'Failed to record the follow-up.');
    } finally {
      setIsSaving(false);
    }
  };

  return (
    <Modal isOpen onClose={onClose} title="Log follow-up" description={`${account.organizationName} · ${account.projectName}`} size="md">
      <form onSubmit={submit} style={{ display: 'flex', flexDirection: 'column', gap: '12px' }}>
        {error && <Alert variant="error" message={error} />}
        <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: '10px' }}>
          <div>
            <label className="form-label text-xs">How you reached them</label>
            <select className="form-input w-full" value={channel} onChange={(e) => setChannel(e.target.value)}>
              <option value="Call">Phone call</option>
              <option value="Visit">On-site visit</option>
              <option value="Email">Email</option>
              <option value="Meeting">Online meeting</option>
            </select>
          </div>
          <div>
            <label className="form-label text-xs">How is the project going?</label>
            <select className="form-input w-full" value={health} onChange={(e) => setHealth(e.target.value as AccountHealth)}>
              <option value="Healthy">Healthy</option>
              <option value="NeedsAttention">Needs attention</option>
              <option value="AtRisk">At risk</option>
            </select>
          </div>
        </div>
        <div>
          <label className="form-label text-xs">What was discussed *</label>
          <textarea className="form-input w-full" rows={4} maxLength={2000} value={notes} onChange={(e) => setNotes(e.target.value)} style={{ resize: 'vertical' }} />
        </div>
        <div>
          <label className="form-label text-xs">Next follow-up (optional)</label>
          <input type="date" className="form-input w-full" value={nextDate} onChange={(e) => setNextDate(e.target.value)} />
          <div className="text-xs text-muted">Left empty: in 30 days, or 7 days when the customer needs attention or is at risk.</div>
        </div>
        <div style={{ display: 'flex', justifyContent: 'flex-end', gap: '8px' }}>
          <Button type="button" variant="outline" size="sm" onClick={onClose} disabled={isSaving}>Cancel</Button>
          <Button type="submit" variant="primary" size="sm" isLoading={isSaving}>Save follow-up</Button>
        </div>
      </form>
    </Modal>
  );
};

const ReferProjectModal: React.FC<{ account: ClientAccount; onClose: () => void; onSaved: () => void }> = ({ account, onClose, onSaved }) => {
  const [projects, setProjects] = useState<Project[]>([]);
  const [inUse, setInUse] = useState<string[]>([]);
  const [projectId, setProjectId] = useState('');
  const [notes, setNotes] = useState('');
  const [value, setValue] = useState<number>(0);
  const [isSaving, setIsSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    Promise.all([
      projectsApi.getProjects({ pageSize: 100 }).catch(() => ({ items: [] as Project[] })),
      projectsApi.getProjectsByOrganization(account.organizationId).catch(() => [] as Project[]),
    ]).then(([all, used]) => {
      setProjects(all.items || []);
      setInUse(((Array.isArray(used) ? used : (used as any)?.items) || []).map((p: Project) => p.id));
    });
  }, [account.organizationId]);

  const submit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!notes.trim()) {
      setError('Describe what the customer is asking for.');
      return;
    }
    setIsSaving(true);
    try {
      await clientAccountsApi.referNewProject(account.id, { projectId: projectId || undefined, notes: notes.trim(), estimatedValueETB: value || 0 });
      onSaved();
    } catch (err: any) {
      setError(err.message || 'Failed to refer the project to Sales.');
    } finally {
      setIsSaving(false);
    }
  };

  return (
    <Modal isOpen onClose={onClose} title="Refer a new project to Sales" description={`${account.organizationName} wants something they don't have yet. Sales takes it from here.`} size="md">
      <form onSubmit={submit} style={{ display: 'flex', flexDirection: 'column', gap: '12px' }}>
        {error && <Alert variant="error" message={error} />}
        <div>
          <label className="form-label text-xs">Project</label>
          <select className="form-input w-full" value={projectId} onChange={(e) => setProjectId(e.target.value)}>
            <option value="">Something not in our catalog yet</option>
            {projects.filter((p) => !inUse.includes(p.id)).map((p) => (
              <option key={p.id} value={p.id}>{p.name}</option>
            ))}
          </select>
        </div>
        <div>
          <label className="form-label text-xs">What the customer needs *</label>
          <textarea className="form-input w-full" rows={4} maxLength={1500} value={notes} onChange={(e) => setNotes(e.target.value)} style={{ resize: 'vertical' }} />
        </div>
        <div>
          <label className="form-label text-xs">Estimated value (ETB)</label>
          <input type="number" className="form-input w-full" min={0} step={1000} value={value} onChange={(e) => setValue(Number(e.target.value))} />
        </div>
        <div style={{ display: 'flex', justifyContent: 'flex-end', gap: '8px' }}>
          <Button type="button" variant="outline" size="sm" onClick={onClose} disabled={isSaving}>Cancel</Button>
          <Button type="submit" variant="primary" size="sm" isLoading={isSaving}>Send to Sales</Button>
        </div>
      </form>
    </Modal>
  );
};
