import React, { useState } from 'react';
import { useAuth } from '../../context/AuthContext';
import { UserRole, toUserRole, getRoleLabel, isMarketingRole } from '../../types';
import {
  LogoPulse,
  DashboardIcon,
  UsersIcon,
  BuildingIcon,
  ProjectIcon,
  CalendarIcon,
  TrendingUpIcon,
  ShieldIcon,
  SettingsIcon,
  LogoutIcon,
  ChevronLeftIcon,
  ChevronRightIcon,
  StarIcon,
  BarChartIcon,
} from '../icons/Icons';

export interface NavGroup {
  groupName: string;
  items: {
    id: string;
    label: string;
    icon: React.ReactNode;
    badge?: string;
  }[];
}

export interface SidebarProps {
  activeTab: string;
  onTabChange: (tabId: string) => void;
}

export const Sidebar: React.FC<SidebarProps> = ({ activeTab, onTabChange }) => {
  const { user, role, logout } = useAuth();
  const [isCollapsed, setIsCollapsed] = useState(false);

  // Grouped Navigation per role
  const getNavGroups = (): NavGroup[] => {
    if (isMarketingRole(role)) {
      return [
        {
          groupName: 'Marketing',
          items: [
            { id: 'commercial-pipeline', label: 'Commercial & Leads', icon: <TrendingUpIcon size={17} /> },
          ],
        },
        ...(role === UserRole.MarketingHead
          ? [
              {
                groupName: 'Team',
                items: [
                  { id: 'team-directory', label: 'Marketing Team', icon: <UsersIcon size={17} /> },
                ],
              },
            ]
          : []),
      ];
    }

    switch (role) {
      case UserRole.Admin:
        return [
          {
            groupName: 'Administration',
            items: [
              { id: 'admin-dashboard', label: 'Admin Dashboard', icon: <DashboardIcon size={17} /> },
              { id: 'organizations', label: 'Organizations', icon: <BuildingIcon size={17} /> },
              { id: 'projects', label: 'Projects & Modules', icon: <ProjectIcon size={17} /> },
              { id: 'assignments', label: 'Team assignments', icon: <UsersIcon size={17} /> },
              { id: 'users', label: 'User accounts', icon: <UsersIcon size={17} /> },
              { id: 'permissions', label: 'Security matrix', icon: <ShieldIcon size={17} /> },
              { id: 'configuration', label: 'Configuration', icon: <SettingsIcon size={17} /> },
              { id: 'commercial-pipeline', label: 'Commercial & Leads', icon: <TrendingUpIcon size={17} /> },
              { id: 'ticket-desk', label: 'Ticket Desk & SLA', icon: <StarIcon size={17} /> },
            ],
          },
        ];

      case UserRole.SupportHead:
        return [
          {
            groupName: 'Support Operations',
            items: [
              { id: 'team-operations', label: 'Operations Dashboard', icon: <DashboardIcon size={17} /> },
              { id: 'ticket-desk', label: 'Ticket Desk & SLA', icon: <TrendingUpIcon size={17} /> },
              { id: 'schedule-planner', label: 'Schedule planner', icon: <CalendarIcon size={17} /> },
              { id: 'teamlead-reports', label: 'Operational Reports', icon: <BarChartIcon size={17} /> },
            ],
          },
          {
            groupName: 'Team Management',
            items: [
              { id: 'projects', label: 'Projects & Modules', icon: <ProjectIcon size={17} /> },
              { id: 'assignments', label: 'Team assignments', icon: <UsersIcon size={17} /> },
            ],
          },
        ];

      case UserRole.SupportAgent:
        return [
          {
            groupName: 'Operations',
            items: [
              { id: 'agent-workspace', label: 'Specialist Dashboard', icon: <DashboardIcon size={17} /> },
              { id: 'ticket-desk', label: 'Reactive Tickets', icon: <TrendingUpIcon size={17} /> },
              { id: 'my-touchpoints', label: 'My touchpoints', icon: <CalendarIcon size={17} /> },
            ],
          },
          {
            groupName: 'Portfolio',
            items: [
              { id: 'agent-projects', label: 'Assigned tasks', icon: <ProjectIcon size={17} /> },
            ],
          },
        ];

      case UserRole.Director:
        return [
          {
            groupName: 'Intelligence',
            items: [
              { id: 'executive-insights', label: 'Executive Dashboard', icon: <TrendingUpIcon size={17} /> },
              { id: 'commercial-pipeline', label: 'Commercial & Leads', icon: <TrendingUpIcon size={17} /> },
              { id: 'ticket-desk', label: 'Ticket Desk & SLA', icon: <TrendingUpIcon size={17} /> },
              { id: 'director-reports', label: 'Executive Reports', icon: <BarChartIcon size={17} /> },
            ],
          },
          {
            groupName: 'Operations Oversight',
            items: [
              { id: 'schedules-view', label: 'Schedules & Delivery', icon: <CalendarIcon size={17} /> },
              { id: 'assignments-view', label: 'Resource Allocation', icon: <UsersIcon size={17} /> },
              { id: 'team-directory', label: 'Team Directory', icon: <ShieldIcon size={17} /> },
            ],
          },
        ];

      case UserRole.Customer:
        return [
          {
            groupName: 'Self-Service Support',
            items: [
              { id: 'portal-dashboard', label: 'Support Dashboard', icon: <DashboardIcon size={17} /> },
              { id: 'portal-tickets', label: 'My Support Tickets', icon: <TrendingUpIcon size={17} /> },
              { id: 'portal-services', label: 'Agreements & Add-ons', icon: <StarIcon size={17} /> },
            ],
          },
        ];

      default:
        return [];
    }
  };

  const navGroups = getNavGroups();

  return (
    <aside className={`app-sidebar ${isCollapsed ? 'collapsed' : ''}`}>
      {/* Brand Header */}
      <div className="sidebar-brand">
        <div className="brand-left">
          <div className="brand-logo-container">
            <LogoPulse size={18} className="brand-logo-icon" />
          </div>
          {!isCollapsed && (
            <div className="brand-text-block">
              <span className="brand-name">DAF SUPPORT</span>
              <span className="brand-subtitle">Operations Portal</span>
            </div>
          )}
        </div>
        <button
          type="button"
          className="btn-sidebar-toggle"
          onClick={() => setIsCollapsed(!isCollapsed)}
          title={isCollapsed ? 'Expand sidebar' : 'Collapse sidebar'}
          aria-label={isCollapsed ? 'Expand sidebar' : 'Collapse sidebar'}
        >
          {isCollapsed ? <ChevronRightIcon size={15} /> : <ChevronLeftIcon size={15} />}
        </button>
      </div>

      {/* Navigation Groups */}
      <nav className="sidebar-nav">
        {navGroups.map((group) => (
          <div key={group.groupName} className="nav-group mb-2">
            {!isCollapsed && (
              <span className="nav-group-header">{group.groupName}</span>
            )}
            <ul className="nav-list">
              {group.items.map((item) => {
                const isActive = activeTab === item.id;
                return (
                  <li key={item.id} className="nav-item">
                    <button
                      type="button"
                      className={`nav-button ${isActive ? 'active' : ''}`}
                      onClick={() => onTabChange(item.id)}
                      title={isCollapsed ? item.label : undefined}
                    >
                      <span className="nav-icon">{item.icon}</span>
                      {!isCollapsed && <span className="nav-label">{item.label}</span>}
                      {!isCollapsed && item.badge && (
                        <span className="nav-badge">{item.badge}</span>
                      )}
                    </button>
                  </li>
                );
              })}
            </ul>
          </div>
        ))}
      </nav>

      {/* User Profile & Sign Out Footer */}
      <div className="sidebar-footer">
        <div className="user-profile-card">
          <div className="user-avatar-wrap">
            <div className="user-avatar">
              {user?.fullName?.charAt(0).toUpperCase() || 'U'}
            </div>
            <span className="user-status-dot" title="Active Specialist" />
          </div>

          {!isCollapsed && (
            <div className="user-info">
              <span className="user-name" title={user?.fullName || 'User'}>
                {user?.fullName || 'User'}
              </span>
              <span className="user-role-text">
                {role === UserRole.SupportAgent ? 'Specialist' : getRoleLabel(role)}
              </span>
            </div>
          )}

          <button
            type="button"
            className="btn-logout"
            onClick={logout}
            title="Sign out of workspace"
            aria-label="Sign out"
          >
            <LogoutIcon size={16} />
          </button>
        </div>
      </div>
    </aside>
  );
};
