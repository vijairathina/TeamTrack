import { useEffect, useState } from 'react';
import { Activity, Clock, Coffee, Users, Wifi, WifiOff } from 'lucide-react';
import { Bar, BarChart, CartesianGrid, Legend, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts';
import { api, formatDuration } from '../api/client';
import type { ApplicationUsage, DailyUsageTrend, OverviewStats } from '../types/api';

export function OverviewPage() {
  const [stats, setStats] = useState<OverviewStats | null>(null);
  const [trends, setTrends] = useState<DailyUsageTrend[]>([]);
  const [apps, setApps] = useState<ApplicationUsage[]>([]);
  const [error, setError] = useState('');

  useEffect(() => {
    const today = new Date().toISOString().slice(0, 10);
    const weekAgo = new Date(Date.now() - 6 * 86400000).toISOString().slice(0, 10);

    Promise.all([
      api.getOverview(),
      api.getTrends({ fromDate: weekAgo, toDate: today }),
      api.getApplications({ fromDate: weekAgo, toDate: today })
    ])
      .then(([ov, tr, ap]) => {
        setStats(ov);
        setTrends(tr);
        setApps(ap.slice(0, 6));
      })
      .catch((e) => setError(e.message));
  }, []);

  if (error) {
    return <div className="glass-panel p-6 text-rose-500">{error}</div>;
  }

  const cards = stats
    ? [
        { label: 'Total Employees', value: stats.totalEmployees, icon: Users, accent: 'text-sky-500' },
        { label: 'Currently Online', value: stats.currentlyOnline, icon: Wifi, accent: 'text-emerald-500' },
        { label: 'Currently Idle', value: stats.currentlyIdle, icon: Coffee, accent: 'text-amber-500' },
        { label: 'Currently Offline', value: stats.currentlyOffline, icon: WifiOff, accent: 'text-slate-400' },
        { label: 'Working Today', value: stats.workingToday, icon: Activity, accent: 'text-indigo-500' },
        { label: 'Active Hours Today', value: `${stats.totalActiveHoursToday}h`, icon: Clock, accent: 'text-emerald-500' },
        { label: 'Idle Hours Today', value: `${stats.totalIdleHoursToday}h`, icon: Clock, accent: 'text-amber-500' }
      ]
    : [];

  const trendChartData = trends.map((t) => ({
    date: t.date,
    Active: Number((t.activeSeconds / 3600).toFixed(2)),
    Idle: Number((t.idleSeconds / 3600).toFixed(2))
  }));

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold tracking-tight">Overview Dashboard</h1>
        <p className="text-sm text-slate-500 dark:text-slate-400">
          Real-time workforce attendance, active hours, and application focus summary.
        </p>
      </div>

      <div className="grid grid-cols-2 md:grid-cols-4 xl:grid-cols-7 gap-4">
        {cards.map(({ label, value, icon: Icon, accent }) => (
          <div key={label} className="glass-panel p-4">
            <div className="flex items-center justify-between mb-2">
              <span className="text-xs font-medium text-slate-500 dark:text-slate-400">{label}</span>
              <Icon className={`h-4 w-4 ${accent}`} />
            </div>
            <div className="text-2xl font-bold">{value}</div>
          </div>
        ))}
      </div>

      <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
        <div className="glass-panel p-6">
          <h2 className="text-base font-semibold mb-4">7-Day Active vs Idle Hours</h2>
          <div className="h-72">
            <ResponsiveContainer width="100%" height="100%">
              <BarChart data={trendChartData}>
                <CartesianGrid strokeDasharray="3 3" strokeOpacity={0.15} />
                <XAxis dataKey="date" tick={{ fontSize: 12 }} />
                <YAxis tick={{ fontSize: 12 }} />
                <Tooltip />
                <Legend />
                <Bar dataKey="Active" fill="#10b981" radius={[6, 6, 0, 0]} />
                <Bar dataKey="Idle" fill="#f59e0b" radius={[6, 6, 0, 0]} />
              </BarChart>
            </ResponsiveContainer>
          </div>
        </div>

        <div className="glass-panel p-6">
          <h2 className="text-base font-semibold mb-4">Top Focused Applications (7 Days)</h2>
          <div className="space-y-3">
            {apps.length === 0 && <div className="text-sm text-slate-500">No application activity recorded yet.</div>}
            {apps.map((app) => {
              const maxSec = apps[0]?.totalFocusedSeconds || 1;
              const pct = Math.round((app.totalFocusedSeconds / maxSec) * 100);
              return (
                <div key={app.processName} className="space-y-1">
                  <div className="flex justify-between text-sm">
                    <span className="font-medium">{app.displayName}</span>
                    <span className="text-slate-500 dark:text-slate-400">{formatDuration(app.totalFocusedSeconds)}</span>
                  </div>
                  <div className="h-2 rounded-full bg-slate-200 dark:bg-slate-800 overflow-hidden">
                    <div
                      className="h-full rounded-full bg-gradient-to-r from-sky-500 to-indigo-500"
                      style={{ width: `${pct}%` }}
                    />
                  </div>
                </div>
              );
            })}
          </div>
        </div>
      </div>
    </div>
  );
}
