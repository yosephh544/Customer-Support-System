import React from 'react';
import { isMarketingRole, UserRole } from '../types';
import {
  BarChartIcon,
  BuildingIcon,
  DashboardIcon,
  LayersIcon,
  ProjectIcon,
  SettingsIcon,
  ShieldIcon,
  StarIcon,
  TrendingUpIcon,
  UsersIcon,
} from '../components/icons/Icons';

export interface NavLeaf {
  id: string;
  label: string;
}

export interface NavItem {
  id: string;
  label: string;
  icon: React.ReactNode;
  children?: NavLeaf[];
}

export interface NavGroup {
  groupName: string;
  items: NavItem[];
}

export interface NavContext {
  group: NavGroup;
  item: NavItem;
  leaf: NavLeaf;
}

export function getDefaultTab(role: UserRole | null | undefined): string {
  if (role === UserRole.CustomerRelations) return 'client-accounts';
  if (isMarketingRole(role)) return 'commercial-pipeline';
  switch (role) {
    case UserRole.Admin:
      return 'admin-dashboard';
    case UserRole.SupportHead:
      return 'team-operations';
    case UserRole.SupportAgent:
      return 'agent-workspace';
    case UserRole.Director:
      return 'executive-insights';
    case UserRole.Customer:
      return 'portal-dashboard';
    default:
      return 'team-operations';
  }
}

export function getNavGroups(role: UserRole | null | undefined): NavGroup[] {
  if (role === UserRole.CustomerRelations) {
    return [
      {
        groupName: 'Customer Relations',
        items: [
          {
            id: 'client-accounts',
            label: 'My Customers',
            icon: (<BuildingIcon size={17} />),
          },
        ],
      },
    ];
  }

  if (isMarketingRole(role)) {
    return [
      {
        groupName: 'Marketing',
        items: [
          {
            id: 'commercial-pipeline',
            label: 'Commercial & Leads',
            icon: (<TrendingUpIcon size={17} />),
          },
          ...(role === UserRole.MarketingHead
            ? [
                {
                  id: 'client-accounts',
                  label: 'Customer Relations',
                  icon: (<BuildingIcon size={17} />),
                },
              ]
            : []),
          ...(role === UserRole.MarketingHead || role === UserRole.SocialMedia
            ? [
                {
                  id: 'showcases',
                  label: 'Showcases',
                  icon: (<StarIcon size={17} />),
                },
              ]
            : []),
          ...(role === UserRole.MarketingHead
            ? [
                {
                  id: 'service-catalog',
                  label: 'Service Catalog',
                  icon: (<LayersIcon size={17} />),
                },
              ]
            : []),
        ],
      },
      ...(role === UserRole.MarketingHead
        ? [
            {
              groupName: 'Team',
              items: [
                {
                  id: 'team-directory',
                  label: 'Marketing Team',
                  icon: (<UsersIcon size={17} />),
                },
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
          groupName: 'Overview',
          items: [
            {
              id: 'admin-dashboard',
              label: 'Admin Dashboard',
              icon: (<DashboardIcon size={17} />),
            },
          ],
        },
        {
          groupName: 'Customers & Projects',
          items: [
            {
              id: 'organizations',
              label: 'Organizations',
              icon: (<BuildingIcon size={17} />),
              children: [
                { id: 'organizations', label: 'Organizations' },
                { id: 'projects', label: 'Projects & Modules' },
                { id: 'assignments', label: 'Team assignments' },
              ],
            },
          ],
        },
        {
          groupName: 'People & Access',
          items: [
            {
              id: 'users',
              label: 'User accounts',
              icon: (<UsersIcon size={17} />),
              children: [
                { id: 'users', label: 'User accounts' },
                { id: 'permissions', label: 'Security matrix' },
              ],
            },
          ],
        },
        {
          groupName: 'Commercial & Support',
          items: [
            {
              id: 'commercial-pipeline',
              label: 'Commercial & Leads',
              icon: (<TrendingUpIcon size={17} />),
              children: [
                { id: 'commercial-pipeline', label: 'Commercial & Leads' },
                { id: 'client-accounts', label: 'Customer Relations' },
                { id: 'showcases', label: 'Showcases' },
                { id: 'ticket-desk', label: 'Ticket Desk & SLA' },
              ],
            },
          ],
        },
        {
          groupName: 'System',
          items: [
            {
              id: 'configuration',
              label: 'Configuration',
              icon: (<SettingsIcon size={17} />),
            },
          ],
        },
      ];

    case UserRole.SupportHead:
      return [
        {
          groupName: 'Support Operations',
          items: [
            {
              id: 'team-operations',
              label: 'Operations Dashboard',
              icon: (<DashboardIcon size={17} />),
              children: [
                { id: 'team-operations', label: 'Dashboard' },
                { id: 'ticket-desk', label: 'Ticket Desk & SLA' },
                { id: 'schedule-planner', label: 'Schedule planner' },
                { id: 'teamlead-reports', label: 'Reports' },
              ],
            },
          ],
        },
        {
          groupName: 'Team Management',
          items: [
            {
              id: 'team-directory',
              label: 'Support Team',
              icon: (<UsersIcon size={17} />),
            },
            {
              id: 'projects',
              label: 'Projects & Modules',
              icon: (<ProjectIcon size={17} />),
              children: [
                { id: 'projects', label: 'Projects & Modules' },
                { id: 'assignments', label: 'Team assignments' },
              ],
            },
          ],
        },
      ];

    case UserRole.SupportAgent:
      return [
        {
          groupName: 'Operations',
          items: [
            {
              id: 'agent-workspace',
              label: 'Specialist Dashboard',
              icon: (<DashboardIcon size={17} />),
              children: [
                { id: 'agent-workspace', label: 'Dashboard' },
                { id: 'ticket-desk', label: 'Reactive Tickets' },
                { id: 'my-touchpoints', label: 'Customer touchpoints' },
              ],
            },
          ],
        },
        {
          groupName: 'Portfolio',
          items: [
            {
              id: 'agent-projects',
              label: 'Assigned tasks',
              icon: (<ProjectIcon size={17} />),
            },
          ],
        },
      ];

    case UserRole.Director:
      return [
        {
          groupName: 'Intelligence',
          items: [
            {
              id: 'executive-insights',
              label: 'Executive Dashboard',
              icon: (<BarChartIcon size={17} />),
              children: [
                { id: 'executive-insights', label: 'Dashboard' },
                { id: 'director-reports', label: 'Reports' },
              ],
            },
          ],
        },
        {
          groupName: 'Business',
          items: [
            {
              id: 'commercial-pipeline',
              label: 'Commercial & Leads',
              icon: (<TrendingUpIcon size={17} />),
              children: [
                { id: 'commercial-pipeline', label: 'Commercial & Leads' },
                { id: 'client-accounts', label: 'Customer Relations' },
                { id: 'showcases', label: 'Showcases' },
              ],
            },
          ],
        },
        {
          groupName: 'Operations Oversight',
          items: [
            {
              id: 'ticket-desk',
              label: 'Ticket Desk & SLA',
              icon: (<ShieldIcon size={17} />),
              children: [
                { id: 'ticket-desk', label: 'Ticket Desk & SLA' },
                { id: 'schedules-view', label: 'Schedules & Delivery' },
                { id: 'assignments-view', label: 'Resource Allocation' },
                { id: 'team-directory', label: 'Team Directory' },
              ],
            },
          ],
        },
      ];

    case UserRole.Customer:
      return [
        {
          groupName: 'Overview',
          items: [
            {
              id: 'portal-dashboard',
              label: 'Support Dashboard',
              icon: (<DashboardIcon size={17} />),
            },
          ],
        },
        {
          groupName: 'Support & Services',
          items: [
            {
              id: 'portal-tickets',
              label: 'My Support Tickets',
              icon: (<StarIcon size={17} />),
              children: [
                { id: 'portal-tickets', label: 'My Support Tickets' },
                { id: 'portal-services', label: 'Agreements & Add-ons' },
              ],
            },
          ],
        },
      ];

    default:
      return [];
  }
}

export function getNavContext(
  role: UserRole | null | undefined,
  tabId: string
): NavContext | null {
  for (const group of getNavGroups(role)) {
    for (const item of group.items) {
      if (item.children) {
        const leaf = item.children.find((child) => child.id === tabId);
        if (leaf) return { group, item, leaf };
      } else if (item.id === tabId) {
        return { group, item, leaf: { id: item.id, label: item.label } };
      }
    }
  }
  return null;
}
