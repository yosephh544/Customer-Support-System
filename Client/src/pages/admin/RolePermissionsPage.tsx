import React from 'react';
import { Badge } from '../../components/common/Badge';
import { CheckIcon, CloseIcon, ShieldIcon } from '../../components/icons/Icons';
import { UserRole, UserRoleLabels } from '../../types';

export const RolePermissionsPage: React.FC = () => {
  const matrixData = [
    {
      category: 'User Management',
      permissions: [
        { name: 'View Users', id: 'Users.View', admin: true, teamLead: true, director: true, agent: false, marketing: false, social: false, sales: false, relations: false },
        { name: 'Create & Edit Users', id: 'Users.Create / Edit', admin: true, teamLead: false, director: false, agent: false, marketing: false, social: false, sales: false, relations: false },
        { name: 'Delete / Deactivate Users', id: 'Users.Delete', admin: true, teamLead: false, director: false, agent: false, marketing: false, social: false, sales: false, relations: false },
        { name: 'Manage User Roles', id: 'Users.ManageRoles', admin: true, teamLead: false, director: false, agent: false, marketing: false, social: false, sales: false, relations: false },
      ],
    },
    {
      category: 'Organizations',
      permissions: [
        { name: 'View Organizations', id: 'Organizations.View', admin: true, teamLead: true, director: true, agent: true, marketing: true, social: false, sales: true, relations: true },
        { name: 'Create Customer Organizations', id: 'Organizations.Create', admin: true, teamLead: false, director: false, agent: false, marketing: false, social: false, sales: false, relations: false },
        { name: 'Edit & Delete Organizations', id: 'Organizations.Edit / Delete', admin: true, teamLead: false, director: false, agent: false, marketing: false, social: false, sales: false, relations: false },
      ],
    },
    {
      category: 'Projects & Modules',
      permissions: [
        { name: 'View Projects & Modules', id: 'Projects.View / Modules.View', admin: false, teamLead: true, director: true, agent: true, marketing: true, social: false, sales: true, relations: true },
        { name: 'Create & Edit Projects', id: 'Projects.Create / Edit', admin: false, teamLead: true, director: false, agent: false, marketing: false, social: false, sales: false, relations: false },
        { name: 'Assign Modules to Projects', id: 'Modules.Create / Edit', admin: false, teamLead: true, director: false, agent: false, marketing: false, social: false, sales: false, relations: false },
        { name: 'Archive / Delete Projects', id: 'Projects.Delete', admin: false, teamLead: true, director: false, agent: false, marketing: false, social: false, sales: false, relations: false },
      ],
    },
    {
      category: 'Assignments & Scheduling',
      permissions: [
        { name: 'View Team Assignments', id: 'Assignments.View', admin: false, teamLead: true, director: true, agent: true, marketing: false, social: false, sales: false, relations: false },
        { name: 'Assign Agents to Projects/Modules', id: 'Assignments.Manage', admin: false, teamLead: true, director: false, agent: false, marketing: false, social: false, sales: false, relations: false },
        { name: 'Create & Plan Weekly Schedules', id: 'Schedules.Create / Assign', admin: false, teamLead: true, director: false, agent: false, marketing: false, social: false, sales: false, relations: false },
        { name: 'Execute Touchpoints (Conduct & Complete)', id: 'Schedules.Execute', admin: false, teamLead: true, director: false, agent: true, marketing: false, social: false, sales: false, relations: false },
      ],
    },
    {
      category: 'Feedback & Executive Insights',
      permissions: [
        { name: 'View Feedback & CSAT Ratings', id: 'Feedbacks.View', admin: false, teamLead: true, director: true, agent: true, marketing: false, social: false, sales: false, relations: true },
        { name: 'Record Touchpoint Feedback', id: 'Feedbacks.Create / Edit', admin: false, teamLead: true, director: false, agent: true, marketing: false, social: false, sales: false, relations: true },
        { name: 'Export Executive & Audit Reports', id: 'Reports.Export', admin: false, teamLead: false, director: true, agent: false, marketing: false, social: false, sales: false, relations: false },
      ],
    },
    {
      category: 'System Configuration',
      permissions: [
        { name: 'View System Configuration', id: 'Configuration.View', admin: true, teamLead: false, director: false, agent: false, marketing: false, social: false, sales: false, relations: false },
        { name: 'Manage System Configuration', id: 'Configuration.Manage', admin: true, teamLead: false, director: false, agent: false, marketing: false, social: false, sales: false, relations: false },
      ],
    },
    {
      category: 'Commercial & Marketing',
      permissions: [
        { name: 'View Commercial Suite', id: 'Commercial.View', admin: true, teamLead: false, director: true, agent: false, marketing: true, social: true, sales: true, relations: false },
        { name: 'Manage Campaigns & Leads', id: 'Commercial.Manage', admin: true, teamLead: false, director: true, agent: false, marketing: true, social: true, sales: true, relations: false },
        { name: 'Convert Won Opportunities', id: 'Commercial.Convert', admin: true, teamLead: false, director: true, agent: false, marketing: true, social: false, sales: true, relations: false },
      ],
    },
  ];

  return (
    <div className="role-permissions-page">
      <div className="page-header-row mb-3 flex items-center justify-between">
        <div>
          <h2 className="main-page-title">Role Permission Matrix</h2>
        </div>
        <div className="security-policy-pill">
          <ShieldIcon size={14} />
          <span>Role-Based Access Policy</span>
        </div>
      </div>

      <div className="content-card overflow-hidden">
        <div className="table-responsive">
          <table className="matrix-table">
            <thead>
              <tr>
                <th style={{ width: '40%' }}>CAPABILITY / PERMISSION</th>
                <th style={{ textAlign: 'center' }}>
                  <Badge variant="danger" size="sm">{UserRoleLabels[UserRole.Admin]}</Badge>
                </th>
                <th style={{ textAlign: 'center' }}>
                  <Badge variant="primary" size="sm">{UserRoleLabels[UserRole.TeamLead]}</Badge>
                </th>
                <th style={{ textAlign: 'center' }}>
                  <Badge variant="success" size="sm">{UserRoleLabels[UserRole.SupportAgent]}</Badge>
                </th>
                <th style={{ textAlign: 'center' }}>
                  <Badge variant="purple" size="sm">{UserRoleLabels[UserRole.Director]}</Badge>
                </th>
                <th style={{ textAlign: 'center' }}>
                  <Badge variant="purple" size="sm">{UserRoleLabels[UserRole.MarketingLead]}</Badge>
                </th>
                <th style={{ textAlign: 'center' }}>
                  <Badge variant="primary" size="sm">{UserRoleLabels[UserRole.SocialMedia]}</Badge>
                </th>
                <th style={{ textAlign: 'center' }}>
                  <Badge variant="primary" size="sm">{UserRoleLabels[UserRole.Sales]}</Badge>
                </th>
                <th style={{ textAlign: 'center' }}>
                  <Badge variant="primary" size="sm">{UserRoleLabels[UserRole.CustomerRelations]}</Badge>
                </th>
              </tr>
            </thead>
            <tbody>
              {matrixData.map((section) => (
                <React.Fragment key={section.category}>
                  <tr className="matrix-category-row">
                    <td colSpan={9} className="font-bold text-dark text-xs uppercase tracking-wider">
                      {section.category}
                    </td>
                  </tr>
                  {section.permissions.map((p) => (
                    <tr key={p.id}>
                      <td>
                        <div className="font-medium text-dark text-sm">{p.name}</div>
                        <div className="text-xs text-muted">{p.id}</div>
                      </td>
                      <td style={{ textAlign: 'center' }}>
                        {p.admin ? (
                          <span className="matrix-check"><CheckIcon size={16} /></span>
                        ) : (
                          <span className="matrix-cross"><CloseIcon size={14} /></span>
                        )}
                      </td>
                      <td style={{ textAlign: 'center' }}>
                        {p.teamLead ? (
                          <span className="matrix-check"><CheckIcon size={16} /></span>
                        ) : (
                          <span className="matrix-cross"><CloseIcon size={14} /></span>
                        )}
                      </td>
                      <td style={{ textAlign: 'center' }}>
                        {p.agent ? (
                          <span className="matrix-check"><CheckIcon size={16} /></span>
                        ) : (
                          <span className="matrix-cross"><CloseIcon size={14} /></span>
                        )}
                      </td>
                      <td style={{ textAlign: 'center' }}>
                        {p.director ? (
                          <span className="matrix-check"><CheckIcon size={16} /></span>
                        ) : (
                          <span className="matrix-cross"><CloseIcon size={14} /></span>
                        )}
                      </td>
                      {[
                        { role: 'marketing', granted: p.marketing },
                        { role: 'social', granted: p.social },
                        { role: 'sales', granted: p.sales },
                        { role: 'relations', granted: p.relations },
                      ].map(({ role, granted }) => (
                        <td key={role} style={{ textAlign: 'center' }}>
                          {granted ? (
                            <span className="matrix-check"><CheckIcon size={16} /></span>
                          ) : (
                            <span className="matrix-cross"><CloseIcon size={14} /></span>
                          )}
                        </td>
                      ))}
                    </tr>
                  ))}
                </React.Fragment>
              ))}
            </tbody>
          </table>
        </div>
      </div>
    </div>
  );
};
