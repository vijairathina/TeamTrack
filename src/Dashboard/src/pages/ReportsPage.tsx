import { useEffect, useState } from 'react';
import { Download } from 'lucide-react';
import { api, formatDuration, formatLocalTime } from '../api/client';
import type { Employee, ReportRow, Team } from '../types/api';

export function ReportsPage() {
  const today = new Date().toISOString().slice(0, 10);
  const weekAgo = new Date(Date.now() - 7 * 86400000).toISOString().slice(0, 10);

  const [fromDate, setFromDate] = useState(weekAgo);
  const [toDate, setToDate] = useState(today);
  const [teamId, setTeamId] = useState('');
  const [employeeId, setEmployeeId] = useState('');
  const [processName, setProcessName] = useState('');
  const [teams, setTeams] = useState<Team[]>([]);
  const [employees, setEmployees] = useState<Employee[]>([]);
  const [rows, setRows] = useState<ReportRow[]>([]);

  useEffect(() => {
    api.getTeams().then(setTeams).catch(() => {});
    api.getEmployees().then(setEmployees).catch(() => {});
  }, []);

  const queryParams = {
    fromDate,
    toDate,
    teamId: teamId || undefined,
    employeeId: employeeId || undefined,
    processName: processName.trim() || undefined
  };

  useEffect(() => {
    api.getReports(queryParams).then(setRows).catch(() => {});
  }, [fromDate, toDate, teamId, employeeId, processName]);

  const setPreset = (days: number) => {
    setToDate(today);
    setFromDate(new Date(Date.now() - (days - 1) * 86400000).toISOString().slice(0, 10));
  };

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold tracking-tight">Reports &amp; Export</h1>
          <p className="text-sm text-slate-500 dark:text-slate-400">
            Generate daily, weekly, monthly, employee-wise, and team-wise activity reports.
          </p>
        </div>

        <div className="flex gap-2">
          <button
            onClick={() => api.downloadReport('csv', queryParams)}
            className="inline-flex items-center gap-2 rounded-xl glass-panel px-4 py-2 text-xs font-semibold hover:opacity-90"
          >
            <Download className="h-3.5 w-3.5" /> Export CSV
          </button>
          <button
            onClick={() => api.downloadReport('excel', queryParams)}
            className="inline-flex items-center gap-2 rounded-xl bg-emerald-600 px-4 py-2 text-xs font-semibold text-white hover:bg-emerald-700"
          >
            <Download className="h-3.5 w-3.5" /> Export Excel
          </button>
        </div>
      </div>

      <div className="glass-panel p-4 flex flex-wrap gap-3 items-center">
        <button onClick={() => setPreset(1)} className="px-3 py-1.5 rounded-lg text-xs bg-slate-200/70 dark:bg-slate-800">
          Daily
        </button>
        <button onClick={() => setPreset(7)} className="px-3 py-1.5 rounded-lg text-xs bg-slate-200/70 dark:bg-slate-800">
          Weekly
        </button>
        <button onClick={() => setPreset(30)} className="px-3 py-1.5 rounded-lg text-xs bg-slate-200/70 dark:bg-slate-800">
          Monthly
        </button>
        <input type="date" value={fromDate} onChange={(e) => setFromDate(e.target.value)} className="glass-input" />
        <input type="date" value={toDate} onChange={(e) => setToDate(e.target.value)} className="glass-input" />
        <select value={teamId} onChange={(e) => setTeamId(e.target.value)} className="glass-input">
          <option value="">All Teams</option>
          {teams.map((t) => (
            <option key={t.id} value={t.id}>{t.name}</option>
          ))}
        </select>
        <select value={employeeId} onChange={(e) => setEmployeeId(e.target.value)} className="glass-input">
          <option value="">All Employees</option>
          {employees.map((e) => (
            <option key={e.id} value={e.id}>{e.fullName}</option>
          ))}
        </select>
        <input
          type="text"
          placeholder="Filter by app (e.g. code)"
          value={processName}
          onChange={(e) => setProcessName(e.target.value)}
          className="glass-input w-48"
        />
      </div>

      <div className="glass-panel overflow-x-auto">
        <table className="w-full text-sm text-left">
          <thead className="border-b border-slate-200 dark:border-slate-800 text-xs uppercase text-slate-500">
            <tr>
              <th className="px-4 py-3">Date</th>
              <th className="px-4 py-3">Employee</th>
              <th className="px-4 py-3">Team</th>
              <th className="px-4 py-3">First Login</th>
              <th className="px-4 py-3">Last Logout</th>
              <th className="px-4 py-3">Logged In</th>
              <th className="px-4 py-3">Active</th>
              <th className="px-4 py-3">Idle</th>
              <th className="px-4 py-3">Top App</th>
            </tr>
          </thead>
          <tbody className="divide-y divide-slate-200/60 dark:divide-slate-800/60">
            {rows.map((r, i) => (
              <tr key={`${r.workDate}-${r.employeeCode}-${i}`}>
                <td className="px-4 py-3">{r.workDate}</td>
                <td className="px-4 py-3 font-medium">{r.employeeName} ({r.employeeCode})</td>
                <td className="px-4 py-3 text-slate-500">{r.teamName}</td>
                <td className="px-4 py-3">{formatLocalTime(r.firstLoginUtc)}</td>
                <td className="px-4 py-3">{r.lastLogoutUtc ? formatLocalTime(r.lastLogoutUtc) : 'Active'}</td>
                <td className="px-4 py-3">{formatDuration(r.totalLoggedInSeconds)}</td>
                <td className="px-4 py-3 font-semibold text-emerald-500">{formatDuration(r.totalActiveSeconds)}</td>
                <td className="px-4 py-3 text-amber-500">{formatDuration(r.totalIdleSeconds)}</td>
                <td className="px-4 py-3 font-mono text-xs">{r.topApplication ?? '—'}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}
