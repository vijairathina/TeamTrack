import { useEffect, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { ArrowLeft } from 'lucide-react';
import { Bar, BarChart, CartesianGrid, Legend, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts';
import { api, formatDuration, formatLocalTime } from '../api/client';
import { APP_CATEGORY_LABELS, type EmployeeDetail } from '../types/api';

const EVENT_NAMES: Record<number, string> = {
  0: 'Login',
  1: 'Logout',
  2: 'Lock',
  3: 'Unlock',
  4: 'Sleep',
  5: 'Resume'
};

export function EmployeeDetailPage() {
  const { id } = useParams<{ id: string }>();
  const [detail, setDetail] = useState<EmployeeDetail | null>(null);

  useEffect(() => {
    if (!id) return;
    const today = new Date().toISOString().slice(0, 10);
    const twoWeeksAgo = new Date(Date.now() - 14 * 86400000).toISOString().slice(0, 10);
    api.getEmployeeDetail(id, twoWeeksAgo, today).then(setDetail).catch(() => {});
  }, [id]);

  if (!detail) {
    return <div className="glass-panel p-6">Loading employee profile...</div>;
  }

  const trendData = detail.dailyTrends.map((t) => ({
    date: t.date,
    Active: Number((t.activeSeconds / 3600).toFixed(2)),
    Idle: Number((t.idleSeconds / 3600).toFixed(2))
  }));

  return (
    <div className="space-y-6">
      <div className="flex items-center gap-3">
        <Link to="/live" className="p-2 rounded-xl glass-panel hover:opacity-80">
          <ArrowLeft className="h-4 w-4" />
        </Link>
        <div>
          <h1 className="text-2xl font-bold">{detail.employee.fullName}</h1>
          <p className="text-sm text-slate-500">
            {detail.employee.employeeCode} · {detail.employee.jobTitle} · {detail.employee.teamName ?? detail.employee.department}
          </p>
        </div>
      </div>

      <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
        <div className="glass-panel p-6">
          <h2 className="text-base font-semibold mb-4">Active vs Idle Timeline (14 Days)</h2>
          <div className="h-64">
            <ResponsiveContainer width="100%" height="100%">
              <BarChart data={trendData}>
                <CartesianGrid strokeDasharray="3 3" strokeOpacity={0.15} />
                <XAxis dataKey="date" tick={{ fontSize: 11 }} />
                <YAxis tick={{ fontSize: 11 }} />
                <Tooltip />
                <Legend />
                <Bar dataKey="Active" fill="#10b981" radius={[4, 4, 0, 0]} />
                <Bar dataKey="Idle" fill="#f59e0b" radius={[4, 4, 0, 0]} />
              </BarChart>
            </ResponsiveContainer>
          </div>
        </div>

        <div className="glass-panel p-6">
          <h2 className="text-base font-semibold mb-4">Application Usage Breakdown</h2>
          <div className="space-y-2.5 max-h-64 overflow-y-auto">
            {detail.applicationBreakdown.map((app) => (
              <div key={app.processName} className="flex items-center justify-between text-sm">
                <div>
                  <span className="font-medium">{app.displayName}</span>
                  <span className="ml-2 text-xs text-slate-500">{APP_CATEGORY_LABELS[app.category]}</span>
                </div>
                <span className="font-semibold">{formatDuration(app.totalFocusedSeconds)}</span>
              </div>
            ))}
          </div>
        </div>
      </div>

      <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
        <div className="glass-panel p-6">
          <h2 className="text-base font-semibold mb-4">Attendance History</h2>
          <div className="space-y-2 text-sm">
            {detail.attendanceHistory.map((a) => (
              <div key={a.sessionId} className="flex justify-between border-b border-slate-200/50 dark:border-slate-800/50 pb-2">
                <span>
                  {a.workDate} ({formatLocalTime(a.firstLoginUtc)} – {a.lastLogoutUtc ? formatLocalTime(a.lastLogoutUtc) : 'Active'})
                </span>
                <span className="font-medium text-emerald-500">{formatDuration(a.totalActiveSeconds)} active</span>
              </div>
            ))}
          </div>
        </div>

        <div className="glass-panel p-6">
          <h2 className="text-base font-semibold mb-4">Login / Lock / Sleep Timeline</h2>
          <div className="space-y-2 text-sm max-h-64 overflow-y-auto">
            {detail.timeline.map((t) => (
              <div key={t.eventId} className="flex justify-between border-b border-slate-200/50 dark:border-slate-800/50 pb-1.5">
                <span className="font-medium">{EVENT_NAMES[t.eventType] ?? 'Event'}</span>
                <span className="text-slate-500">
                  {new Date(t.occurredAtUtc).toLocaleString()} · {t.deviceName}
                </span>
              </div>
            ))}
          </div>
        </div>
      </div>
    </div>
  );
}
