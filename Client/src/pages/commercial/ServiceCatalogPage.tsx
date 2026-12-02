import React, { useEffect, useState } from 'react';
import { organizationsApi } from '../../api/organizationsApi';
import { Button } from '../../components/common/Button';
import { Input } from '../../components/common/Input';
import { Badge } from '../../components/common/Badge';
import { Alert } from '../../components/common/Alert';
import { EditIcon, LayersIcon, CheckIcon } from '../../components/icons/Icons';
import type { ServiceCatalogItem } from '../../types';

export const ServiceCatalogPage: React.FC = () => {
  const [items, setItems] = useState<ServiceCatalogItem[]>([]);
  const [isLoading, setIsLoading] = useState(true);
  const [loadError, setLoadError] = useState<string | null>(null);

  const [editingItem, setEditingItem] = useState<ServiceCatalogItem | null>(null);
  const [name, setName] = useState('');
  const [description, setDescription] = useState('');
  const [isActive, setIsActive] = useState(true);
  const [formError, setFormError] = useState<string | null>(null);
  const [isSaving, setIsSaving] = useState(false);
  const [notice, setNotice] = useState<string | null>(null);

  const loadCatalog = async () => {
    setIsLoading(true);
    try {
      setItems(await organizationsApi.getServiceCatalog(true));
      setLoadError(null);
    } catch (err: any) {
      setLoadError(err.message || 'Failed to load the service catalog.');
    } finally {
      setIsLoading(false);
    }
  };

  useEffect(() => {
    loadCatalog();
  }, []);

  const resetForm = () => {
    setEditingItem(null);
    setName('');
    setDescription('');
    setIsActive(true);
    setFormError(null);
  };

  const handleEdit = (item: ServiceCatalogItem) => {
    setEditingItem(item);
    setName(item.name);
    setDescription(item.description || '');
    setIsActive(item.isActive);
    setFormError(null);
    setNotice(null);
  };

  const handleSave = async (e: React.FormEvent) => {
    e.preventDefault();
    setFormError(null);
    setNotice(null);

    if (!name.trim()) {
      setFormError('An offering name is required.');
      return;
    }

    setIsSaving(true);
    try {
      if (editingItem) {
        await organizationsApi.updateServiceCatalogItem(editingItem.id, {
          name: name.trim(),
          description: description.trim() || undefined,
          isActive,
        });
        setNotice(`"${name.trim()}" was updated.`);
      } else {
        await organizationsApi.createServiceCatalogItem({
          name: name.trim(),
          description: description.trim() || undefined,
        });
        setNotice(`"${name.trim()}" was added to the catalog.`);
      }

      resetForm();
      await loadCatalog();
    } catch (err: any) {
      setFormError(err.message || 'Failed to save the offering.');
    } finally {
      setIsSaving(false);
    }
  };

  const activeCount = items.filter((item) => item.isActive).length;

  return (
    <div className="service-catalog-page">
      <section className="orgs-hero">
        <div className="orgs-hero-main">
          <span className="orgs-hero-mark">
            <LayersIcon size={20} />
          </span>
          <div className="orgs-hero-copy">
            <span className="orgs-eyebrow">Marketing Operations</span>
            <h2 className="main-page-title orgs-hero-title">Service Catalog</h2>
            <p className="orgs-hero-subtitle">
              Curate the projects and service offerings that can be attached to customer contracts.
              This catalog is referenced by sales conversions and customer onboarding.
            </p>
            <div className="orgs-hero-meta">
              <span className="orgs-meta-chip">
                <LayersIcon size={13} />
                <strong>{items.length}</strong>
                {items.length === 1 ? 'offering' : 'offerings'}
              </span>
              <span className="orgs-meta-chip">
                <CheckIcon size={13} />
                <strong>{activeCount}</strong>
                available for contracts
              </span>
            </div>
          </div>
        </div>
      </section>

      {loadError && (
        <Alert variant="error" message={loadError} onClose={() => setLoadError(null)} />
      )}
      {notice && (
        <Alert variant="success" message={notice} onClose={() => setNotice(null)} />
      )}

      <div className="catalog-workspace">
        <div className="catalog-pane catalog-form-pane">
          <div className="catalog-pane-head">
            <div className="catalog-pane-title-row">
              <span className="catalog-pane-title">
                {editingItem ? 'Edit offering' : 'New offering'}
              </span>
              {editingItem && <Badge variant="warning" size="sm">Editing</Badge>}
            </div>
            <p className="catalog-pane-desc">
              {editingItem
                ? 'Adjust the offering, then save it back to the catalog.'
                : 'Add a project or service that sales and support can reference.'}
            </p>
          </div>

          {formError && (
            <Alert variant="error" message={formError} onClose={() => setFormError(null)} />
          )}

          <form onSubmit={handleSave}>
            <Input
              label="Offering Name"
              required
              maxLength={150}
              value={name}
              onChange={(e) => setName(e.target.value)}
            />
            <Input
              label="Description"
              maxLength={500}
              value={description}
              onChange={(e) => setDescription(e.target.value)}
            />
            {editingItem && (
              <label className="checkbox-label mb-3">
                <input
                  type="checkbox"
                  checked={isActive}
                  onChange={(e) => setIsActive(e.target.checked)}
                />
                <span>Available for new contracts</span>
              </label>
            )}
            <div className="catalog-form-actions">
              {editingItem && (
                <Button type="button" variant="ghost" size="sm" onClick={resetForm}>
                  Discard changes
                </Button>
              )}
              <Button type="submit" variant="primary" size="sm" isLoading={isSaving}>
                {editingItem ? 'Save Offering' : 'Add to Catalog'}
              </Button>
            </div>
          </form>
        </div>

        <div className="catalog-pane catalog-library-pane">
          <div className="catalog-pane-head">
            <div className="catalog-pane-title-row">
              <span className="catalog-pane-title">Catalog library</span>
              <span className="catalog-count-pill">{items.length}</span>
            </div>
            <p className="catalog-pane-desc">Offerings available for contract selection.</p>
          </div>

          <div className="catalog-list">
            {isLoading ? (
              <div className="catalog-empty">
                <p>Loading catalog offerings…</p>
              </div>
            ) : items.length === 0 ? (
              <div className="catalog-empty">
                <span className="catalog-empty-mark">
                  <LayersIcon size={18} />
                </span>
                <p>No offerings yet. Add your first project or service.</p>
              </div>
            ) : (
              items.map((item) => (
                <div
                  key={item.id}
                  className={`catalog-row${editingItem?.id === item.id ? ' is-editing' : ''}`}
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
                    onClick={() => handleEdit(item)}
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
    </div>
  );
};
