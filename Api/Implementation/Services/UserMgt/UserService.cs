using System.ComponentModel.DataAnnotations;
using Implementation.Datas;
using Implementation.DTO.Common;
using Implementation.DTO.UserMgt;
using Implementation.Exceptions;
using Implementation.Helpers;
using Implementation.Interfaces.Authorization;
using Implementation.Interfaces.UserMgt;
using Infrustructure.Enums;
using Infrustructure.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Implementation.Services.UserMgt;

public class UserService : IUserService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ApplicationDbContext _dbContext;
    private readonly IPermissionService _permissionService;
    private readonly ILogger<UserService> _logger;

    public UserService(
        UserManager<ApplicationUser> userManager,
        ApplicationDbContext dbContext,
        IPermissionService permissionService,
        ILogger<UserService> logger)
    {
        _userManager = userManager;
        _dbContext = dbContext;
        _permissionService = permissionService;
        _logger = logger;
    }

    public async Task<PagedResult<UserSummaryDto>> GetUsersAsync(UserFilterRequest filter)
    {
        IQueryable<ApplicationUser> query = _userManager.Users
            .AsNoTracking()
            .Include(user => user.Organization);

        // Search Term Filter
        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var search = filter.SearchTerm.Trim().ToLower();
            query = query.Where(u => u.FullName.ToLower().Contains(search) ||
                                     (u.Email != null && u.Email.ToLower().Contains(search)) ||
                                     (u.PhoneNumber != null && u.PhoneNumber.Contains(search)));
        }

        // Active Status Filter
        if (filter.IsActive.HasValue)
        {
            query = query.Where(u => u.IsActive == filter.IsActive.Value);
        }

        // Role Filter (pure SQL enum/column filter)
        if (!string.IsNullOrWhiteSpace(filter.Role))
        {
            if (Enum.TryParse<UserRole>(filter.Role.Trim(), true, out var filterRole))
            {
                query = query.Where(u => u.Role == filterRole);
            }
            else
            {
                // Invalid role specified in filter returns empty result
                query = query.Where(u => false);
            }
        }

        // Multi-role scope filter (used to restrict module heads to their own module)
        if (filter.Roles is { Count: > 0 })
        {
            var scopedRoles = filter.Roles
                .Select(roleName => Enum.TryParse<UserRole>(roleName, true, out var parsed) ? parsed : (UserRole?)null)
                .Where(parsed => parsed.HasValue)
                .Select(parsed => parsed!.Value)
                .Distinct()
                .ToList();

            query = query.Where(u => scopedRoles.Contains(u.Role));
        }

        // Sorting
        query = filter.SortBy?.ToLower() switch
        {
            "fullname" => filter.IsDescending ? query.OrderByDescending(u => u.FullName) : query.OrderBy(u => u.FullName),
            "email" => filter.IsDescending ? query.OrderByDescending(u => u.Email) : query.OrderBy(u => u.Email),
            "createdat" => filter.IsDescending ? query.OrderByDescending(u => u.CreatedAt) : query.OrderBy(u => u.CreatedAt),
            "role" => filter.IsDescending ? query.OrderByDescending(u => u.Role) : query.OrderBy(u => u.Role),
            _ => query.OrderByDescending(u => u.CreatedAt)
        };

        // Paging
        var safePageNumber = filter.PageNumber < 1 ? 1 : filter.PageNumber;
        var safePageSize = filter.PageSize < 1 ? 10 : (filter.PageSize > 100 ? 100 : filter.PageSize);

        var totalCount = await query.CountAsync();
        var pagedUsers = await query
            .Skip((safePageNumber - 1) * safePageSize)
            .Take(safePageSize)
            .ToListAsync();

        var summaries = pagedUsers.Select(user => new UserSummaryDto
        {
            Id = user.Id,
            UserName = user.UserName ?? string.Empty,
            FullName = user.FullName,
            Email = user.Email ?? string.Empty,
            PhoneNumber = user.PhoneNumber,
            IsActive = user.IsActive,
            CreatedAt = user.CreatedAt,
            Role = user.Role.ToString(),
            OrganizationId = user.OrganizationId,
            OrganizationName = user.Organization?.Name
        }).ToList();

        return new PagedResult<UserSummaryDto>(summaries, totalCount, safePageNumber, safePageSize);
    }

    public async Task<UserDetailsDto> GetUserByIdAsync(string id)
    {
        var user = await _userManager.Users
            .AsNoTracking()
            .Include(candidate => candidate.Organization)
            .FirstOrDefaultAsync(candidate => candidate.Id == id)
            ?? throw new NotFoundException(nameof(ApplicationUser), id);

        var permissions = await _permissionService.GetUserPermissionsAsync(id);

        return new UserDetailsDto
        {
            Id = user.Id,
            UserName = user.UserName ?? string.Empty,
            FullName = user.FullName,
            Email = user.Email ?? string.Empty,
            PhoneNumber = user.PhoneNumber,
            IsActive = user.IsActive,
            CreatedAt = user.CreatedAt,
            Role = user.Role.ToString(),
            OrganizationId = user.OrganizationId,
            OrganizationName = user.Organization?.Name,
            DirectPermissions = SecurityHelper.EncryptList(permissions.DirectPermissions),
            EffectivePermissions = SecurityHelper.EncryptList(permissions.EffectivePermissions)
        };
    }

    public async Task<UserDetailsDto> CreateUserAsync(CreateUserDto request)
    {
        var username = request.UserName?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(username))
        {
            throw new BadRequestException("Username is required.");
        }

        // Include soft-deleted users so retained records keep their unique username/email.
        var existingUsername = await _userManager.Users
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(user => user.NormalizedUserName == username.ToUpperInvariant());
        if (existingUsername != null)
        {
            throw new BadRequestException($"A user with username '{username}' already exists.");
        }

        string email = string.Empty;
        if (!string.IsNullOrWhiteSpace(request.Email))
        {
            email = request.Email.Trim();
            if (!new EmailAddressAttribute().IsValid(email))
            {
                throw new BadRequestException("Invalid email address format.");
            }

            var existingUser = await _userManager.Users
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(user => user.Email == email);
            if (existingUser != null)
            {
                throw new BadRequestException("A user with this email address already exists.");
            }
        }
        else
        {
            email = $"{username.ToLowerInvariant()}@local";
        }

        string? phoneNumber = null;
        if (!string.IsNullOrWhiteSpace(request.PhoneNumber))
        {
            phoneNumber = request.PhoneNumber.Trim();
            var digitsOnly = new string(phoneNumber.Where(char.IsDigit).ToArray());
            if (digitsOnly.Length < 7)
            {
                throw new BadRequestException("Invalid phone number format. Phone number must contain at least 7 digits.");
            }
            if (digitsOnly.StartsWith("09") && digitsOnly.Length > 10)
            {
                throw new BadRequestException("Phone number starting with 09 cannot exceed 10 digits.");
            }
            if (digitsOnly.StartsWith("251") && digitsOnly.Length > 12)
            {
                throw new BadRequestException("Phone number starting with 251 cannot exceed 12 digits.");
            }

            var existingPhoneUser = await _userManager.Users.FirstOrDefaultAsync(u => u.PhoneNumber == phoneNumber);
            if (existingPhoneUser != null)
            {
                throw new BadRequestException("A user with this phone number already exists.");
            }
        }

        // Validate & parse role
        var assignedRole = request.Role;
        if (request.Roles != null && request.Roles.Count > 0)
        {
            var roleStr = request.Roles.First();
            if (!Enum.TryParse<UserRole>(roleStr, true, out assignedRole))
            {
                throw new BadRequestException($"Role '{roleStr}' is invalid. Allowed roles: {string.Join(", ", AppRoles.All)}.");
            }
        }

        if (!Enum.IsDefined(typeof(UserRole), assignedRole))
        {
            throw new BadRequestException($"Invalid role specified. Allowed roles: {string.Join(", ", AppRoles.All)}.");
        }

        await ValidateOrganizationAssignmentAsync(request.OrganizationId, assignedRole);

        var user = new ApplicationUser
        {
            UserName = username,
            Email = email,
            FullName = SecurityHelper.SanitizeText(request.FullName) ?? request.FullName,
            PhoneNumber = phoneNumber,
            Role = assignedRole,
            OrganizationId = request.OrganizationId,
            CreatedAt = DateTime.UtcNow,
            IsActive = true
        };

        // Decrypt password if encrypted
        var decryptedPassword = request.GetDecryptedPassword();
        var result = await _userManager.CreateAsync(user, decryptedPassword);
        if (!result.Succeeded)
        {
            var errors = result.Errors.Select(e => e.Description);
            throw new BadRequestException("Failed to create user.", errors);
        }

        // Decrypt direct permissions if encrypted
        var decryptedPermissions = request.GetDecryptedDirectPermissions();
        if (decryptedPermissions.Count > 0)
        {
            await _permissionService.SetUserDirectPermissionsAsync(user.Id, decryptedPermissions);
        }

        if (user.Role == UserRole.Customer)
        {
            await NotifyCustomerOfContractAsync(user);
        }

        _logger.LogInformation("User '{Email}' ({UserId}) created successfully with role: {Role}.", user.Email, user.Id, user.Role);

        return await GetUserByIdAsync(user.Id);
    }

    public async Task<UserDetailsDto> UpdateUserAsync(string id, UpdateUserDto request)
    {
        var user = await _userManager.FindByIdAsync(id)
            ?? throw new NotFoundException(nameof(ApplicationUser), id);
        var originalRole = user.Role;
        var originalOrganizationId = user.OrganizationId;

        if (request.Role.HasValue && !Enum.IsDefined(typeof(UserRole), request.Role.Value))
        {
            throw new BadRequestException($"Invalid role specified. Allowed roles: {string.Join(", ", AppRoles.All)}.");
        }

        var assignedRole = request.Role ?? user.Role;
        var organizationId = request.OrganizationIdSpecified ? request.OrganizationId : user.OrganizationId;
        if (assignedRole == UserRole.Customer && !organizationId.HasValue)
        {
            throw new BadRequestException("Customer users must be assigned to an organization.");
        }
        if (request.OrganizationIdSpecified &&
            organizationId.HasValue &&
            organizationId != user.OrganizationId)
        {
            await ValidateOrganizationAsync(organizationId.Value);
        }
        else if (request.Role.HasValue &&
                 assignedRole == UserRole.Customer &&
                 user.Role != UserRole.Customer)
        {
            await ValidateOrganizationAsync(organizationId!.Value);
        }

        if (!string.IsNullOrWhiteSpace(request.Email))
        {
            var emailClean = request.Email.Trim();
            if (!new EmailAddressAttribute().IsValid(emailClean))
            {
                throw new BadRequestException("Invalid email address format.");
            }
            var emailOwner = await _userManager.Users
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(owner => owner.Email == emailClean);
            if (emailOwner != null && emailOwner.Id != id)
            {
                throw new BadRequestException("This email address is already in use by another user.");
            }
            user.Email = emailClean;
        }

        if (!string.IsNullOrWhiteSpace(request.UserName))
        {
            var usernameClean = request.UserName.Trim();
            var usernameOwner = await _userManager.Users
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(owner => owner.NormalizedUserName == usernameClean.ToUpperInvariant());
            if (usernameOwner != null && usernameOwner.Id != id)
            {
                throw new BadRequestException("This username is already in use by another user.");
            }
            user.UserName = usernameClean;
        }

        if (!string.IsNullOrWhiteSpace(request.PhoneNumber))
        {
            var phoneClean = request.PhoneNumber.Trim();
            var digitsOnly = new string(phoneClean.Where(char.IsDigit).ToArray());
            if (digitsOnly.Length < 7)
            {
                throw new BadRequestException("Invalid phone number format. Phone number must contain at least 7 digits.");
            }
            if (digitsOnly.StartsWith("09") && digitsOnly.Length > 10)
            {
                throw new BadRequestException("Phone number starting with 09 cannot exceed 10 digits.");
            }
            if (digitsOnly.StartsWith("251") && digitsOnly.Length > 12)
            {
                throw new BadRequestException("Phone number starting with 251 cannot exceed 12 digits.");
            }

            var phoneOwner = await _userManager.Users.FirstOrDefaultAsync(u => u.PhoneNumber == phoneClean && u.Id != id);
            if (phoneOwner != null)
            {
                throw new BadRequestException("This phone number is already in use by another user.");
            }
            user.PhoneNumber = phoneClean;
        }
        else if (request.PhoneNumber != null && string.IsNullOrWhiteSpace(request.PhoneNumber))
        {
            user.PhoneNumber = null;
        }

        user.FullName = SecurityHelper.SanitizeText(request.FullName) ?? request.FullName;
        user.IsActive = request.IsActive;

        if (request.Role.HasValue)
        {
            user.Role = request.Role.Value;
        }
        if (request.OrganizationIdSpecified)
        {
            user.OrganizationId = request.OrganizationId;
        }

        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            var errors = result.Errors.Select(e => e.Description);
            throw new BadRequestException("Failed to update user profile.", errors);
        }

        // If password is provided, reset it
        if (!string.IsNullOrWhiteSpace(request.Password))
        {
            var decryptedPassword = request.GetDecryptedPassword();
            if (decryptedPassword.Length < 6)
            {
                throw new BadRequestException("Password must be at least 6 characters long.");
            }

            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var resetResult = await _userManager.ResetPasswordAsync(user, token, decryptedPassword);
            if (!resetResult.Succeeded)
            {
                var errors = resetResult.Errors.Select(e => e.Description);
                throw new BadRequestException("Failed to update user password.", errors);
            }
        }

        if (user.Role == UserRole.Customer &&
            (originalRole != user.Role || originalOrganizationId != user.OrganizationId))
        {
            await NotifyCustomerOfContractAsync(user);
        }

        _logger.LogInformation("User '{UserId}' profile updated successfully.", user.Id);

        return await GetUserByIdAsync(user.Id);
    }

    public async Task<bool> ChangePasswordAsync(string id, ChangePasswordDto request)
    {
        var user = await _userManager.FindByIdAsync(id)
            ?? throw new NotFoundException(nameof(ApplicationUser), id);

        var decryptedPassword = request.GetDecryptedPassword();
        if (string.IsNullOrWhiteSpace(decryptedPassword) || decryptedPassword.Length < 6)
        {
            throw new BadRequestException("Password must be at least 6 characters long.");
        }

        var token = await _userManager.GeneratePasswordResetTokenAsync(user);
        var resetResult = await _userManager.ResetPasswordAsync(user, token, decryptedPassword);
        if (!resetResult.Succeeded)
        {
            var errors = resetResult.Errors.Select(e => e.Description);
            throw new BadRequestException("Failed to change password.", errors);
        }

        _logger.LogInformation("Password for user '{UserId}' was changed successfully.", user.Id);
        return true;
    }

    public async Task<bool> ToggleUserStatusAsync(string id, bool isActive)
    {
        // Ignore query filters so a soft-deleted user can be reactivated.
        var user = await _userManager.Users
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(candidate => candidate.Id == id)
            ?? throw new NotFoundException(nameof(ApplicationUser), id);

        user.IsActive = isActive;
        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            var errors = result.Errors.Select(e => e.Description);
            throw new BadRequestException("Failed to update user status.", errors);
        }

        _logger.LogInformation("User '{UserId}' active status set to {Status}.", user.Id, isActive);
        return true;
    }

    public async Task<UserDetailsDto> UpdateUserRolesAsync(string id, UpdateUserRolesDto request)
    {
        var user = await _userManager.FindByIdAsync(id)
            ?? throw new NotFoundException(nameof(ApplicationUser), id);

        var roleName = request.Roles?.FirstOrDefault() ?? request.Role?.ToString();
        if (string.IsNullOrWhiteSpace(roleName) ||
            !Enum.TryParse<UserRole>(roleName, true, out var newRole) ||
            !Enum.IsDefined(typeof(UserRole), newRole))
        {
            throw new BadRequestException($"Invalid role specified. Allowed roles: {string.Join(", ", AppRoles.All)}.");
        }

        if (newRole == UserRole.Customer)
        {
            if (!user.OrganizationId.HasValue)
            {
                throw new BadRequestException("Customer users must be assigned to an organization.");
            }
            await ValidateOrganizationAsync(user.OrganizationId.Value);
        }

        user.Role = newRole;
        var updateResult = await _userManager.UpdateAsync(user);
        if (!updateResult.Succeeded)
        {
            var errors = updateResult.Errors.Select(e => e.Description);
            throw new BadRequestException("Failed to update user role.", errors);
        }

        _logger.LogInformation("User '{UserId}' role updated to: {Role}.", user.Id, user.Role);

        return await GetUserByIdAsync(user.Id);
    }

    private async Task ValidateOrganizationAssignmentAsync(Guid? organizationId, UserRole role)
    {
        if (role == UserRole.Customer && !organizationId.HasValue)
        {
            throw new BadRequestException("Customer users must be assigned to an organization.");
        }

        if (organizationId.HasValue)
        {
            await ValidateOrganizationAsync(organizationId.Value);
        }
    }

    private async Task ValidateOrganizationAsync(Guid organizationId)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var organization = await _dbContext.Organizations
            .AsNoTracking()
            .Where(candidate => candidate.Id == organizationId)
            .Select(candidate => new
            {
                candidate.IsActive,
                ContractCount = candidate.Contracts.Count,
                ActiveContractCount = candidate.Contracts.Count(contract =>
                    contract.StartDate <= today &&
                    contract.EndDate >= today &&
                    contract.Status == OrganizationContractStatus.Current)
            })
            .FirstOrDefaultAsync();

        if (organization == null)
        {
            throw new BadRequestException("The selected organization does not exist.");
        }
        if (!organization.IsActive)
        {
            throw new BadRequestException("Users cannot be assigned to an inactive organization.");
        }

        if (organization.ContractCount > 0 && organization.ActiveContractCount == 0)
        {
            throw new BadRequestException("Client users can only be assigned to organizations with active contract dates.");
        }
    }

    private async Task NotifyCustomerOfContractAsync(ApplicationUser user)
    {
        if (!user.OrganizationId.HasValue)
        {
            return;
        }

        var contract = await _dbContext.OrganizationContracts
            .AsNoTracking()
            .Where(candidate =>
                candidate.OrganizationId == user.OrganizationId.Value &&
                candidate.Status == OrganizationContractStatus.Current)
            .OrderBy(candidate => candidate.EndDate)
            .Select(candidate => new { candidate.StartDate, candidate.EndDate })
            .FirstOrDefaultAsync()
            ?? await _dbContext.OrganizationContracts
                .AsNoTracking()
                .Where(candidate => candidate.OrganizationId == user.OrganizationId.Value)
                .OrderByDescending(candidate => candidate.CreatedAt)
                .Select(candidate => new { candidate.StartDate, candidate.EndDate })
                .FirstOrDefaultAsync();

        var message = contract == null
            ? "Your client portal account is linked to your organization. Contact support for current contract details."
            : $"Your organization's support coverage is from {contract.StartDate:yyyy-MM-dd} to {contract.EndDate:yyyy-MM-dd}.";

        _dbContext.Notifications.Add(new Notification
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Title = "Client Portal Account Linked",
            Message = message,
            Type = "OrganizationLinked",
            RelatedEntityId = user.OrganizationId.Value.ToString(),
            IsRead = false,
            CreatedAt = DateTime.UtcNow
        });

        await _dbContext.SaveChangesAsync();
    }

    public async Task DeleteUserAsync(string id)
    {
        var user = await _userManager.FindByIdAsync(id)
            ?? throw new NotFoundException(nameof(ApplicationUser), id);

        // Soft delete: Deactivate user
        user.IsActive = false;
        await _userManager.UpdateAsync(user);

        _logger.LogInformation("User '{UserId}' deactivated (soft-deleted).", user.Id);
    }

    public async Task EnsureAdminUserAsync()
    {
        const string adminEmail = "joz@gmail.com";
        const string adminUsername = "jo";
        const string adminPassword = "P@ssw0rd";

        // Ignore query filters so a deactivated admin is recovered instead of duplicated.
        var admin = await _dbContext.Users
                         .IgnoreQueryFilters()
                         .FirstOrDefaultAsync(user => user.Email == adminEmail)
                     ?? await _dbContext.Users
                         .IgnoreQueryFilters()
                         .FirstOrDefaultAsync(user => user.NormalizedUserName == adminUsername.ToUpperInvariant());

        if (admin == null)
        {
            admin = new ApplicationUser
            {
                UserName = adminUsername,
                Email = adminEmail,
                EmailConfirmed = true,
                FullName = "System Admin",
                Role = UserRole.Admin,
                CreatedAt = DateTime.UtcNow,
                IsActive = true
            };

            var createResult = await _userManager.CreateAsync(admin, adminPassword);
            if (!createResult.Succeeded)
            {
                var errors = string.Join(", ", createResult.Errors.Select(e => e.Description));
                _logger.LogError("Failed to seed admin user: {Errors}", errors);
                return;
            }

            _logger.LogInformation("Seeded default admin user '{Username}' ({Email}) successfully.", adminUsername, adminEmail);
        }
        else
        {
            // Ensure properties are properly set
            bool modified = false;
            if (admin.Role != UserRole.Admin)
            {
                admin.Role = UserRole.Admin;
                modified = true;
            }
            if (!admin.IsActive)
            {
                admin.IsActive = true;
                modified = true;
            }
            if (admin.UserName != adminUsername)
            {
                admin.UserName = adminUsername;
                modified = true;
            }
            if (modified)
            {
                await _userManager.UpdateAsync(admin);
            }

            // Ensure password matches
            if (!await _userManager.CheckPasswordAsync(admin, adminPassword))
            {
                var token = await _userManager.GeneratePasswordResetTokenAsync(admin);
                await _userManager.ResetPasswordAsync(admin, token, adminPassword);
                _logger.LogInformation("Reset admin password for '{Username}'.", adminUsername);
            }
        }

        // Admin permissions are governed strictly by the Admin role in permissions.json (Users and Organizations management only; no scheduling or assignments)
        var existingClaims = await _userManager.GetClaimsAsync(admin);
        var permClaims = existingClaims.Where(c => c.Type == "Permission").ToList();
        if (permClaims.Any())
        {
            await _userManager.RemoveClaimsAsync(admin, permClaims);
            _logger.LogInformation("Cleared legacy direct claims for admin user '{Username}' to enforce role-based permissions.", adminUsername);
        }
    }
}

