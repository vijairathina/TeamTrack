export type EmployeeLiveStatus = 0 | 1 | 2 | 3; // 0=Offline, 1=Online, 2=Idle, 3=Locked
export type AttendanceStatus = 0 | 1 | 2; // 0=Active, 1=Completed, 2=ClosedByTimeout
export type AppCategory = 0 | 1 | 2 | 3 | 4 | 5; // 0=Other, 1=Development, 2=Communication, 3=OfficeAndAdmin, 4=Design, 5=Browser

export const APP_CATEGORY_LABELS: Record<AppCategory, string> = {
  0: 'Other',
  1: 'Development',
  2: 'Communication',
  3: 'Office & Administration',
  4: 'Design',
  5: 'Browser'
};

export interface UserProfile {
  id: string;
  email: string;
  fullName: string;
  role: string;
}

export interface LoginResponse {
  token: string;
  expiresAt: string;
  user: UserProfile;
}

export interface OverviewStats {
  totalEmployees: number;
  currentlyOnline: number;
  currentlyOffline: number;
  currentlyIdle: number;
  currentlyLocked: number;
  workingToday: number;
  totalActiveHoursToday: number;
  totalIdleHoursToday: number;
}

export interface LiveEmployee {
  employeeId: string;
  employeeCode: string;
  employeeName: string;
  department: string;
  teamName?: string;
  deviceId: string;
  deviceName: string;
  status: EmployeeLiveStatus;
  loginTimeUtc?: string;
  currentApplication?: string;
  currentAppDurationSeconds: number;
  lastActivityUtc?: string;
}

export interface AttendanceRecord {
  sessionId: string;
  employeeId: string;
  employeeCode: string;
  employeeName: string;
  teamName?: string;
  deviceName: string;
  workDate: string;
  firstLoginUtc: string;
  lastLogoutUtc?: string;
  totalSessionSeconds: number;
  totalActiveSeconds: number;
  totalIdleSeconds: number;
  totalLockedSeconds: number;
  breakSeconds: number;
  status: AttendanceStatus;
}

export interface ApplicationUsage {
  processName: string;
  displayName: string;
  category: AppCategory;
  totalFocusedSeconds: number;
  sessionCount: number;
  distinctEmployees: number;
}

export interface CategoryBreakdown {
  category: AppCategory;
  categoryName: string;
  totalSeconds: number;
  percentage: number;
}

export interface DailyUsageTrend {
  date: string;
  activeSeconds: number;
  idleSeconds: number;
  lockedSeconds: number;
}

export interface ApplicationCategoryConfig {
  id: string;
  processName: string;
  displayName: string;
  category: AppCategory;
  updatedAt: string;
}

export interface Team {
  id: string;
  name: string;
  description: string;
  memberCount: number;
}

export interface Employee {
  id: string;
  employeeCode: string;
  fullName: string;
  email: string;
  department: string;
  jobTitle: string;
  teamId?: string;
  teamName?: string;
  isActive: boolean;
  timezone: string;
}

export interface EmployeeDetail {
  employee: Employee;
  attendanceHistory: AttendanceRecord[];
  applicationBreakdown: ApplicationUsage[];
  timeline: {
    eventId: string;
    eventType: number;
    occurredAtUtc: string;
    deviceName: string;
  }[];
  dailyTrends: DailyUsageTrend[];
}

export interface ReportRow {
  workDate: string;
  employeeCode: string;
  employeeName: string;
  teamName: string;
  firstLoginUtc?: string;
  lastLogoutUtc?: string;
  totalLoggedInSeconds: number;
  totalActiveSeconds: number;
  totalIdleSeconds: number;
  totalLockedSeconds: number;
  topApplication?: string;
}

export interface DeviceRegistration {
  id: string;
  machineId: string;
  deviceName: string;
  macAddress?: string;
  windowsUsername?: string;
  location?: string;
  osVersion: string;
  requestedByEmail: string;
  employeeId?: string;
  employeeName?: string;
  status: number;
  createdAt: string;
}

export interface DeviceItem {
  id: string;
  machineId: string;
  deviceName: string;
  macAddress?: string;
  windowsUsername?: string;
  location?: string;
  osVersion: string;
  employeeId: string;
  employeeName: string;
  employeeCode: string;
  status: number; // 0=Pending, 1=Approved, 2=Revoked, 3=Stopped
  isStarred: boolean;
  liveStatus: EmployeeLiveStatus;
  currentApplication?: string;
  lastSeenAt?: string;
}
