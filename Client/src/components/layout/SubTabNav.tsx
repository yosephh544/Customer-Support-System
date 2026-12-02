import React from 'react';
import type { NavLeaf } from '../../config/navigation';

export interface SubTabNavProps {
  sectionLabel: string;
  items: NavLeaf[];
  activeTab: string;
  onChange: (tabId: string) => void;
}

export const SubTabNav: React.FC<SubTabNavProps> = ({
  sectionLabel,
  items,
  activeTab,
  onChange,
}) => (
  <div className="subtab-bar">
    <span className="subtab-eyebrow">{sectionLabel}</span>
    <nav className="subtab-list" aria-label={`${sectionLabel} sections`}>
      {items.map((item) => {
        const isActive = item.id === activeTab;
        return (
          <button
            key={item.id}
            type="button"
            className={`subtab ${isActive ? 'active' : ''}`}
            onClick={() => onChange(item.id)}
            aria-current={isActive ? 'page' : undefined}
          >
            {item.label}
          </button>
        );
      })}
    </nav>
  </div>
);
