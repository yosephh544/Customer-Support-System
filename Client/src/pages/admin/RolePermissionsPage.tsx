import React from 'react';
import { Badge } from '../../components/common/Badge';
import { CheckIcon, CloseIcon, ShieldIcon } from '../../components/icons/Icons';
import { UserRole, UserRoleLabels } from '../../types';

interface MatrixRow {
  name: string;
  id: string;
  granted: UserRole[];
}

interface MatrixSection {
  category: string;
  permissions: MatrixRow[];
}

const roleColumns: { role: UserRole; variant: 'danger' | 'primary' | 'success' | 'purple' }[] = [
  { role: UserRole.Admin, variant: 'danger' },
  { role: UserRole.Director, variant: 'purple' },
  { role: UserRole.MarketingHead, variant: 'purple' },
  { role: UserRole.Sales, variant: 'primary' },
  { role: UserRole.SocialMedia, variant: 'primary' },
  { role: UserRole.CustomerRelations, variant: 'primary' },
  { role: UserRole.SupportHead, variant: 'primary' },
  { role: UserRole.SupportAgent, variant: 'success' },
  { role: UserRole.Customer, variant: 'primary' },
];

const matrixData: MatrixSection[] = [
  {
    category: 'Identity & Access Administration',
    permissions: [
      { name: 'View Users', id: 'Users.View', granted: [UserRole.Admin, UserRole.Director, UserRole.MarketingHead, UserRole.SupportHead] },
      { name: 'Create & Edit Users', id: 'Users.Create / Edit', granted: [UserRole.Admin] },
      { name: 'Delete / Deactivate Users', id: 'Users.Delete', granted: [UserRole.Admin] },
      { name: 'Manage User Roles & Permissions', id: 'Users.ManageRoles / ManagePermissions', granted: [UserRole.Admin] },
      { name: 'View Roles', id: 'Roles.View', granted: [UserRole.Admin, UserRole.Director] },
      { name: 'Manage Role Permissions', id: 'Roles.Manage', granted: [UserRole.Admin] },
    ],
  },
  {
    category: 'Organizations',
    permissions: [
      { name: 'View Organizations', id: 'Organizations.View', granted: [UserRole.Admin, UserRole.Director, UserRole.MarketingHead, UserRole.Sales, UserRole.CustomerRelations, UserRole.SupportHead, UserRole.SupportAgent] },
      { name: 'Create Customer Organizations', id: 'Organizations.Create', granted: [UserRole.Admin] },
      { name: 'Edit & Delete Organizations', id: 'Organizations.Edit / Delete', granted: [UserRole.Admin] },
    ],
  },
  {
    category: 'Service Catalog',
    permissions: [
      { name: 'View Service Catalog', id: 'ServiceCatalog.View', granted: [UserRole.Admin, UserRole.Director, UserRole.MarketingHead, UserRole.Sales, UserRole.SocialMedia, UserRole.CustomerRelations] },
      { name: 'Manage Service Catalog', id: 'ServiceCatalog.Manage', granted: [UserRole.Admin, UserRole.MarketingHead] },
    ],
  },
  {
    category: 'Projects & Modules',
    permissions: [
      { name: 'View Projects & Modules', id: 'Projects.View / Modules.View', granted: [UserRole.Admin, UserRole.Director, UserRole.MarketingHead, UserRole.Sales, UserRole.CustomerRelations, UserRole.SupportHead, UserRole.SupportAgent] },
      { name: 'Create & Edit Projects', id: 'Projects.Create / Edit', granted: [UserRole.Admin] },
      { name: 'Create, Edit & Assign Modules', id: 'Modules.Create / Edit', granted: [UserRole.Admin] },
      { name: 'Archive / Delete Projects', id: 'Projects.Delete', granted: [UserRole.Admin] },
    ],
  },
  {
    category: 'Assignments & Scheduling',
    permissions: [
      { name: 'View Team Assignments', id: 'Assignments.View', granted: [UserRole.Admin, UserRole.Director, UserRole.SupportHead, UserRole.SupportAgent] },
      { name: 'Assign & Reassign Team Members', id: 'Assignments.Manage', granted: [UserRole.Admin, UserRole.SupportHead] },
      { name: 'Create & Plan Weekly Schedules', id: 'Schedules.Create / Assign', granted: [UserRole.SupportHead] },
      { name: 'Execute Customer Touchpoints', id: 'Schedules.Execute', granted: [UserRole.SupportHead, UserRole.SupportAgent] },
    ],
  },
  {
    category: 'Support Desk',
    permissions: [
      { name: 'View Support Tickets', id: 'Tickets.View', granted: [UserRole.Admin, UserRole.Director, UserRole.SupportHead, UserRole.SupportAgent] },
      { name: 'Create Support Tickets', id: 'Tickets.Create', granted: [UserRole.Admin, UserRole.SupportHead, UserRole.SupportAgent] },
      { name: 'Edit Support Tickets', id: 'Tickets.Edit', granted: [UserRole.Admin, UserRole.Director, UserRole.SupportHead, UserRole.SupportAgent] },
      { name: 'Assign Tickets', id: 'Tickets.Assign', granted: [UserRole.Admin, UserRole.SupportHead] },
      { name: 'Resolve Tickets', id: 'Tickets.Resolve', granted: [UserRole.Admin, UserRole.SupportHead, UserRole.SupportAgent] },
    ],
  },
  {
    category: 'Feedback & Executive Insights',
    permissions: [
      { name: 'View Feedback & CSAT Ratings', id: 'Feedbacks.View', granted: [UserRole.Director, UserRole.SupportHead, UserRole.SupportAgent] },
      { name: 'Record Feedback', id: 'Feedbacks.Create', granted: [UserRole.SupportHead, UserRole.SupportAgent] },
      { name: 'Update Feedback Resolution', id: 'Feedbacks.Edit', granted: [UserRole.Director, UserRole.SupportHead, UserRole.SupportAgent] },
      { name: 'View Reports', id: 'Reports.View', granted: [UserRole.Admin, UserRole.Director, UserRole.MarketingHead, UserRole.SupportHead] },
      { name: 'Export Reports & Audit Logs', id: 'Reports.Export', granted: [UserRole.Admin, UserRole.Director] },
    ],
  },
  {
    category: 'Marketing & Commercial',
    permissions: [
      { name: 'View Commercial Suite', id: 'Commercial.View', granted: [UserRole.Admin, UserRole.Director, UserRole.MarketingHead, UserRole.Sales, UserRole.SocialMedia, UserRole.CustomerRelations] },
      { name: 'Update Campaigns & Assigned Leads', id: 'Commercial.Manage', granted: [UserRole.Admin, UserRole.Director, UserRole.MarketingHead, UserRole.Sales, UserRole.SocialMedia, UserRole.CustomerRelations] },
      { name: 'Convert Won Opportunities', id: 'Commercial.Convert', granted: [UserRole.Admin, UserRole.Director, UserRole.MarketingHead, UserRole.Sales, UserRole.CustomerRelations] },
    ],
  },
  {
    category: 'Customer Portal',
    permissions: [
      { name: 'Access Customer Portal', id: 'Portal.Access', granted: [UserRole.Customer] },
      { name: 'View Own Organization Tickets', id: 'Portal.Tickets.View', granted: [UserRole.Customer] },
      { name: 'Submit Support Tickets', id: 'Portal.Tickets.Create', granted: [UserRole.Customer] },
      { name: 'Request Service Expansion', id: 'Portal.Requests.Create', granted: [UserRole.Customer] },
    ],
  },
  {
    category: 'System Configuration',
    permissions: [
      { name: 'View System Configuration', id: 'Configuration.View', granted: [UserRole.Admin] },
      { name: 'Manage System Configuration', id: 'Configuration.Manage', granted: [UserRole.Admin] },
    ],
  },
];

export const RolePermissionsPage: React.FC = () => {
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
                <th style={{ width: '28%' }}>CAPABILITY / PERMISSION</th>
                {roleColumns.map(({ role, variant }) => (
                  <th key={role} style={{ textAlign: 'center' }}>
                    <Badge variant={variant} size="sm">{UserRoleLabels[role]}</Badge>
                  </th>
                ))}
              </tr>
            </thead>
            <tbody>
              {matrixData.map((section) => (
                <React.Fragment key={section.category}>
                  <tr className="matrix-category-row">
                    <td colSpan={roleColumns.length + 1} className="font-bold text-dark text-xs uppercase tracking-wider">
                      {section.category}
                    </td>
                  </tr>
                  {section.permissions.map((permission) => (
                    <tr key={permission.id}>
                      <td>
                        <div className="font-medium text-dark text-sm">{permission.name}</div>
                        <div className="text-xs text-muted">{permission.id}</div>
                      </td>
                      {roleColumns.map(({ role }) => (
                        <td key={role} style={{ textAlign: 'center' }}>
                          {permission.granted.includes(role) ? (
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
