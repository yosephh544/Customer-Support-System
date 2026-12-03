import React, { createContext, useCallback, useContext, useEffect, useState } from 'react';
import { authApi } from '../api/authApi';
import { UserRole, toUserRole } from '../types';
import type { AuthResponse, UserProfile } from '../types';

const INACTIVITY_TIMEOUT_MS = 15 * 60 * 1000;

export interface AuthContextType {
  user: UserProfile | null;
  role: UserRole | null;
  permissions: string[];
  isAuthenticated: boolean;
  isLoading: boolean;
  login: (usernameOrEmail: string, password: string) => Promise<void>;
  logout: () => void;
  hasPermission: (permission: string) => boolean;
  hasRole: (role: UserRole | UserRole[] | string | string[]) => boolean;
  updateCurrentUser: (updated: Partial<UserProfile>) => void;
}

const AuthContext = createContext<AuthContextType | undefined>(undefined);

export const AuthProvider: React.FC<{ children: React.ReactNode }> = ({ children }) => {
  const [user, setUser] = useState<UserProfile | null>(null);
  const [token, setToken] = useState<string | null>(null);
  const [permissions, setPermissions] = useState<string[]>([]);
  const isLoading = false;

  const role: UserRole | null =
    user?.role !== undefined && user?.role !== null ? toUserRole(user.role) : null;

  const logout = useCallback(() => {
    setToken(null);
    setUser(null);
    setPermissions([]);
    sessionStorage.removeItem('auth_token');
    localStorage.removeItem('auth_token');
    localStorage.removeItem('auth_user');
    localStorage.removeItem('auth_permissions');
    localStorage.removeItem('active_tab');
  }, []);

  useEffect(() => {
    sessionStorage.removeItem('auth_token');
    localStorage.removeItem('auth_token');
    localStorage.removeItem('auth_user');
    localStorage.removeItem('auth_permissions');
    const handleUnauthorized = () => {
      logout();
    };
    window.addEventListener('auth_unauthorized', handleUnauthorized);
    return () => window.removeEventListener('auth_unauthorized', handleUnauthorized);
  }, [logout]);

  useEffect(() => {
    if (!token || !user) return;

    let lastActivityAt = Date.now();
    let timeoutId: number;

    const checkInactivity = () => {
      const remaining = INACTIVITY_TIMEOUT_MS - (Date.now() - lastActivityAt);
      if (remaining <= 0) {
        logout();
        return;
      }
      timeoutId = window.setTimeout(checkInactivity, remaining);
    };

    const recordActivity = (event?: Event) => {
      const now = Date.now();
      if (now - lastActivityAt >= INACTIVITY_TIMEOUT_MS) {
        logout();
        return;
      }
      if (event?.type === 'mousemove' && now - lastActivityAt < 1000) return;

      lastActivityAt = now;
      window.clearTimeout(timeoutId);
      timeoutId = window.setTimeout(checkInactivity, INACTIVITY_TIMEOUT_MS);
    };

    const activityEvents = ['pointerdown', 'keydown', 'scroll', 'wheel', 'touchstart', 'mousemove'] as const;
    activityEvents.forEach((eventName) =>
      document.addEventListener(eventName, recordActivity, { passive: true, capture: true })
    );
    const handleVisibilityChange = () => {
      if (document.visibilityState === 'visible') recordActivity();
    };
    document.addEventListener('visibilitychange', handleVisibilityChange);
    timeoutId = window.setTimeout(checkInactivity, INACTIVITY_TIMEOUT_MS);

    return () => {
      window.clearTimeout(timeoutId);
      activityEvents.forEach((eventName) =>
        document.removeEventListener(eventName, recordActivity, true)
      );
      document.removeEventListener('visibilitychange', handleVisibilityChange);
    };
  }, [token, user, logout]);

  const login = async (usernameOrEmail: string, password: string) => {
    // Keep login loading local to LoginPage so failed attempts preserve its error state.
    const authData: AuthResponse = await authApi.login({ usernameOrEmail, password });
    const jwtToken = authData.tokenData?.token || authData.token;
    if (!jwtToken) {
      throw new Error('Authentication failed: No token received.');
    }

    setToken(jwtToken);
    sessionStorage.setItem('auth_token', jwtToken);

    const userId = authData.user?.id || authData.userId || 'me';
    const userFullName = authData.user?.fullName || authData.fullName || usernameOrEmail;
    const userEmail = authData.user?.email || authData.email || '';
    const rawRole = authData.user?.role ?? authData.role;
    const normalizedRole = toUserRole(rawRole);

    let userProfile: UserProfile = {
      id: userId,
      userName: usernameOrEmail,
      fullName: userFullName,
      email: userEmail,
      role: normalizedRole,
      isActive: true,
      createdAt: new Date().toISOString(),
      effectivePermissions: authData.permissions || [],
    };

    try {
      const profile = await authApi.getCurrentUser();
      if (profile && profile.role !== undefined) {
        userProfile = {
          ...userProfile,
          ...profile,
          role: toUserRole(profile.role),
        };
      }
    } catch {
      // If /users/me is not ready or fails, fallback to userProfile built from token response
    }

    setUser(userProfile);
    setPermissions(userProfile.effectivePermissions || []);
  };

  const hasPermission = (permission: string): boolean => {
    if (!permissions || permissions.length === 0) return false;
    if (permissions.includes('*')) return true;
    return permissions.includes(permission);
  };

  const hasRole = (targetRole: UserRole | UserRole[] | string | string[]): boolean => {
    if (role === null || role === undefined) return false;
    if (Array.isArray(targetRole)) {
      return targetRole.some((r) => toUserRole(r) === role);
    }
    return toUserRole(targetRole) === role;
  };

  const updateCurrentUser = (updated: Partial<UserProfile>) => {
    setUser((prev) => {
      if (!prev) return null;
      const nextUser: UserProfile = {
        ...prev,
        ...updated,
        role: updated.role !== undefined && updated.role !== null ? toUserRole(updated.role) : prev.role,
      };
      return nextUser;
    });
  };

  return (
    <AuthContext.Provider
      value={{
        user,
        role,
        permissions,
        isAuthenticated: !!token && !!user,
        isLoading,
        login,
        logout,
        hasPermission,
        hasRole,
        updateCurrentUser,
      }}
    >
      {children}
    </AuthContext.Provider>
  );
};

export const useAuth = () => {
  const context = useContext(AuthContext);
  if (!context) {
    throw new Error('useAuth must be used within an AuthProvider');
  }
  return context;
};
