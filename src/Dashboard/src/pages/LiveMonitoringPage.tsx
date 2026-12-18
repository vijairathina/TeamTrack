import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { Monitor, Radio } from 'lucide-react';
import { api, createMonitoringHubConnection, formatDuration, formatLocalTime } from '../api/client';
import { StatusBadge } from '../components/StatusBadge';
import type { LiveEmployee, Team } from '../types/api';

export function LiveMonitoringPage() {
  const [employees, setEmployees] = useState<LiveEmployee[]>([]);
  const [teams, setTeams] = useState<Team[]>([]);
  const [teamId, setTeamId] = useState('');
  const [search, setSearch] = useState('');
  const [connected, setConnected] = useState(false);

  useEffect(() => {
    api.getTeams().then(setTeams).catch(() => {});
  }, []);

  useEffect(() => {
    api.getLiveEmployees(teamId || undefined).then(setEmployees).catch(() => {});
  }, [teamId]);

  useEffect(() => {
    const conn = createMonitoringHubConnection();
    conn.on('EmployeeStatusUpdated', (updated: LiveEmployee) => {
      setEmployees((prev) => {
        const idx = prev.findIndex((e) => e.deviceId === updated.deviceId);
        if (idx === -1) return [updated, ...prev];
        const copy = [...prev];
        copy[idx] = updated;
        return copy;
      });
    });

    conn
      .start()
      .then(() => setConnected(true))
      .catch(() => setConnected(false));

    return () => {
      conn.stop();
    };
  }, []);

  const filtered = employees.filter(
    (e) =>
      e.employeeName.toLowerCase().includes(search.toLowerCase()) ||
      e.employeeCode.toLowerCase().includes(search.toLowerCase()) ||
      (e.currentApplication ?? '').toLowerCase().includes(search.toLowerCase())
  );

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold tracking-tight flex items-center gap-2.5">
            Live Employee Monitoring
            <span
              className={`inline-flex items-center gap-1 text-xs font-medium px-2.5 py-0.5 rounded-full ${
                connected ? 'bg-emerald-500/15 text-emerald-500' : 'bg-slate-500/15 text-slate-400'
              }`}
            >
              <Radio className="h-3 w-3" /> {connected ? 'SignalR Live' : 'Polling'}
            </span>
          </h1>
          <p className="text-sm text-slate-500 dark:text-slate-400">
            Real-time workstation status, active foreground application, and session timestamps.
          </p>
        </div>

        <div className="flex gap-3">
          <input
            type="text"
            placeholder="Search employee or app..."
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            className="glass-input w-56"
          />
          <select value={teamId} onChange={(e) => setTeamId(e.target.value)} className="glass-input">
            <option value="">All Teams</option>
            {teams.map((t) => (
              <option key={t.id} value={t.id}>
                {t.name}
              </option>
            ))}
          </select>
        </div>
      </div>

      <div className="glass-panel overflow-x-auto">
        <table className="w-full text-sm text-left">
          <thead className="border-b border-slate-200 dark:border-slate-800 text-xs uppercase text-slate-500">
            <tr>
              <th className="px-5 py-3.5">Employee</th>
              <th className="px-5 py-3.5">Device</th>
              <th className="px-5 py-3.5">Status</th>
              <th className="px-5 py-3.5">Login Time</th>
              <th className="px-5 py-3.5">Focused App</th>
              <th className="px-5 py-3.5">App Duration</th>
              <th className="px-5 py-3.5">Last Activity</th>
            </tr>
          </thead>
          <tbody className="divide-y divide-slate-200/60 dark:divide-slate-800/60">
            {filtered.map((emp) => (
              <tr key={emp.deviceId} className="hover:bg-slate-100/50 dark:hover:bg-slate-800/40">
                <td className="px-5 py-3.5">
                  <Link to={`/employees/${emp.employeeId}`} className="font-semibold text-sky-600 dark:text-sky-400 hover:underline">
                    {emp.employeeName}
                  </Link>
                  <div className="text-xs text-slate-500">
                    {emp.employeeCode} · {emp.teamName ?? emp.department}
                  </div>
                </td>
                <td className="px-5 py-3.5 text-slate-600 dark:text-slate-300">
                  <span className="inline-flex items-center gap-1.5">
                    <Monitor className="h-3.5 w-3.5 text-slate-400" />
                    {emp.deviceName}
                  </span>
                </td>
                <td className="px-5 py-3.5">
                  <StatusBadge status={emp.status} />
                </td>
                <td className="px-5 py-3.5">{formatLocalTime(emp.loginTimeUtc)}</td>
                <td className="px-5 py-3.5 font-mono text-xs">{emp.currentApplication ?? '—'}</td>
                <td className="px-5 py-3.5">{emp.currentApplication ? formatDuration(emp.currentAppDurationSeconds) : '—'}</td>
                <td className="px-5 py-3.5 text-slate-500">{formatLocalTime(emp.lastActivityUtc)}</td>
              </tr>
            ))}
            {filtered.length === 0 && (
              <tr>
                <td colSpan={7} className="px-5 py-8 text-center text-slate-500">
                  No matching authorized devices found.
                </td>
              </tr>
            )}
          </tbody>
        </table>
      </div>
    </div>
  );
}
