import * as signalR from '@microsoft/signalr';
import type {
  AppCategory,
  ApplicationCategoryConfig,
  ApplicationUsage,
  AttendanceRecord,
  CategoryBreakdown,
  DailyUsageTrend,
  DeviceItem,
  DeviceRegistration,
  Employee,
  EmployeeDetail,
  LiveEmployee,
  LoginResponse,
  OverviewStats,
  ReportRow,
  Team,
  UserProfile
} from '../types/api';

const API_BASE = import.meta.env.VITE_API_BASE_URL || 'http://localhost:5050';

export function getToken(): string | null {
  return localStorage.getItem('tt_token');
}

export function setAuthSession(resp: LoginResponse) {
  localStorage.setItem('tt_token', resp.token);
  localStorage.setItem('tt_user', JSON.stringify(resp.user));
}

export function clearAuthSession() {
  localStorage.removeItem('tt_token');
  localStorage.removeItem('tt_user');
}

export function getStoredUser(): UserProfile | null {
  const raw = localStorage.getItem('tt_user');
  if (!raw) return null;
  try {
    return JSON.parse(raw) as UserProfile;
  } catch {
    return null;
  }
}

async function apiFetch<T>(path: string, init?: RequestInit): Promise<T> {
  const token = getToken();
  const headers: Record<string, string> = {
    'Content-Type': 'application/json',
    ...(init?.headers as Record<string, string> | undefined)
  };
  if (token) {
    headers.Authorization = `Bearer ${token}`;
  }

  const resp = await fetch(`${API_BASE}${path}`, { ...init, headers });
  if (resp.status === 401) {
    clearAuthSession();
    window.location.href = '/login';
    throw new Error('Session expired');
  }
  if (!resp.ok) {
    const errBody = await resp.json().catch(() => ({}));
    throw new Error(errBody.error || `Request failed (${resp.status})`);
  }
  if (resp.status === 204) {
    return undefined as T;
  }
  return resp.json() as Promise<T>;
}

export const api = {
  login: (email: string, password: string) =>
    apiFetch<LoginResponse>('/api/auth/login', {
      method: 'POST',
      body: JSON.stringify({ email, password })
    }),

  getOverview: (date?: string) =>
    apiFetch<OverviewStats>(`/api/dashboard/overview${date ? `?date=${date}` : ''}`),

  getLiveEmployees: (teamId?: string) =>
    apiFetch<LiveEmployee[]>(`/api/dashboard/live${teamId ? `?teamId=${teamId}` : ''}`),

  getAttendance: (params: { fromDate: string; toDate: string; employeeId?: string; teamId?: string }) => {
    const qs = new URLSearchParams({ fromDate: params.fromDate, toDate: params.toDate });
    if (params.employeeId) qs.set('employeeId', params.employeeId);
    if (params.teamId) qs.set('teamId', params.teamId);
    return apiFetch<AttendanceRecord[]>(`/api/dashboard/attendance?${qs.toString()}`);
  },

  getApplications: (params: { fromDate: string; toDate: string; employeeId?: string; teamId?: string }) => {
    const qs = new URLSearchParams({ fromDate: params.fromDate, toDate: params.toDate });
    if (params.employeeId) qs.set('employeeId', params.employeeId);
    if (params.teamId) qs.set('teamId', params.teamId);
    return apiFetch<ApplicationUsage[]>(`/api/dashboard/applications?${qs.toString()}`);
  },

  getCategoryBreakdown: (params: { fromDate: string; toDate: string; employeeId?: string; teamId?: string }) => {
    const qs = new URLSearchParams({ fromDate: params.fromDate, toDate: params.toDate });
    if (params.employeeId) qs.set('employeeId', params.employeeId);
    if (params.teamId) qs.set('teamId', params.teamId);
    return apiFetch<CategoryBreakdown[]>(`/api/dashboard/categories/breakdown?${qs.toString()}`);
  },

  getTrends: (params: { fromDate: string; toDate: string; employeeId?: string; teamId?: string }) => {
    const qs = new URLSearchParams({ fromDate: params.fromDate, toDate: params.toDate });
    if (params.employeeId) qs.set('employeeId', params.employeeId);
    if (params.teamId) qs.set('teamId', params.teamId);
    return apiFetch<DailyUsageTrend[]>(`/api/dashboard/trends?${qs.toString()}`);
  },

  getAppCategories: () => apiFetch<ApplicationCategoryConfig[]>('/api/dashboard/categories'),

  upsertAppCategory: (payload: { processName: string; displayName: string; category: AppCategory }) =>
    apiFetch<ApplicationCategoryConfig>('/api/dashboard/categories', {
      method: 'PUT',
      body: JSON.stringify(payload)
    }),

  getEmployeeDetail: (employeeId: string, fromDate: string, toDate: string) =>
    apiFetch<EmployeeDetail>(`/api/dashboard/employees/${employeeId}?fromDate=${fromDate}&toDate=${toDate}`),

  getTeams: () => apiFetch<Team[]>('/api/teams'),
  getEmployees: () => apiFetch<Employee[]>('/api/employees'),
  createEmployee: (payload: {
    employeeCode: string;
    fullName: string;
    email: string;
    department: string;
    jobTitle: string;
    teamId?: string;
  }) => apiFetch<Employee>('/api/employees', { method: 'POST', body: JSON.stringify(payload) }),
  updateEmployee: (
    id: string,
    payload: {
      fullName: string;
      department: string;
      jobTitle: string;
      teamId?: string;
      isActive: boolean;
      timezone: string;
    }
  ) => apiFetch<Employee>(`/api/employees/${id}`, { method: 'PUT', body: JSON.stringify(payload) }),

  getPendingRegistrations: () => apiFetch<DeviceRegistration[]>('/api/devices/registrations/pending'),
  getDevices: () => apiFetch<DeviceItem[]>('/api/devices'),
  approveRegistration: (id: string, employeeId?: string, notes?: string) =>
    apiFetch('/api/devices/registrations/' + id + '/approve', {
      method: 'POST',
      body: JSON.stringify({ employeeId, notes })
    }),
  revokeDevice: (id: string) => apiFetch('/api/devices/' + id + '/revoke', { method: 'POST' }),
  stopDevice: (id: string) => apiFetch('/api/devices/' + id + '/stop', { method: 'POST' }),
  startDevice: (id: string) => apiFetch('/api/devices/' + id + '/start', { method: 'POST' }),
  toggleStarDevice: (id: string) => apiFetch<{ isStarred: boolean }>('/api/devices/' + id + '/star', { method: 'POST' }),

  getReports: (params: { fromDate: string; toDate: string; employeeId?: string; teamId?: string; processName?: string }) => {
    const qs = new URLSearchParams({ fromDate: params.fromDate, toDate: params.toDate });
    if (params.employeeId) qs.set('employeeId', params.employeeId);
    if (params.teamId) qs.set('teamId', params.teamId);
    if (params.processName) qs.set('processName', params.processName);
    return apiFetch<ReportRow[]>(`/api/reports?${qs.toString()}`);
  },

  downloadReport: async (
    format: 'csv' | 'excel',
    params: { fromDate: string; toDate: string; employeeId?: string; teamId?: string; processName?: string }
  ) => {
    const qs = new URLSearchParams({ fromDate: params.fromDate, toDate: params.toDate });
    if (params.employeeId) qs.set('employeeId', params.employeeId);
    if (params.teamId) qs.set('teamId', params.teamId);
    if (params.processName) qs.set('processName', params.processName);
    const token = getToken();
    const resp = await fetch(`${API_BASE}/api/reports/export/${format}?${qs.toString()}`, {
      headers: token ? { Authorization: `Bearer ${token}` } : {}
    });
    if (!resp.ok) throw new Error('Export failed');
    const blob = await resp.blob();
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `teamtrack-report-${params.fromDate}-${params.toDate}.${format === 'csv' ? 'csv' : 'xlsx'}`;
    a.click();
    URL.revokeObjectURL(url);
  }
};

export function createMonitoringHubConnection(): signalR.HubConnection {
  return new signalR.HubConnectionBuilder()
    .withUrl(`${API_BASE}/hubs/monitoring`, {
      accessTokenFactory: () => getToken() || ''
    })
    .withAutomaticReconnect()
    .build();
}

export function formatDuration(totalSeconds: number): string {
  const s = Math.max(0, Math.floor(totalSeconds));
  const h = Math.floor(s / 3600);
  const m = Math.floor((s % 3600) / 60);
  if (h > 0) return `${h}h ${m}m`;
  if (m > 0) return `${m}m`;
  return `${s}s`;
}

export function formatLocalTime(utcIso?: string): string {
  if (!utcIso) return '—';
  return new Date(utcIso).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' });
}
