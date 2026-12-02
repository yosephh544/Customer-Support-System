import React from 'react';
import { Sidebar } from './Sidebar';
import { Header } from './Header';
import { SubTabNav } from './SubTabNav';
import type { NavLeaf } from '../../config/navigation';

export interface SubNavConfig {
  sectionLabel: string;
  items: NavLeaf[];
  activeTab: string;
  onChange: (tabId: string) => void;
}

export interface AppLayoutProps {
  activeTab: string;
  onTabChange: (tabId: string) => void;
  currentViewLabel?: string;
  rightActions?: React.ReactNode;
  onPlanWeek?: () => void;
  onReviewEscalations?: () => void;
  subNav?: SubNavConfig;
  children: React.ReactNode;
}

export const AppLayout: React.FC<AppLayoutProps> = ({
  activeTab,
  onTabChange,
  currentViewLabel,
  rightActions,
  onPlanWeek,
  onReviewEscalations,
  subNav,
  children,
}) => {
  return (
    <div className="app-shell">
      <Sidebar activeTab={activeTab} onTabChange={onTabChange} />
      <div className="app-main-content">
        <Header
          currentViewLabel={currentViewLabel}
          rightActions={rightActions}
          onPlanWeek={onPlanWeek}
          onReviewEscalations={onReviewEscalations}
        />
        <main className="content-container">
          {subNav && <SubTabNav {...subNav} />}
          {children}
        </main>
      </div>
    </div>
  );
};
