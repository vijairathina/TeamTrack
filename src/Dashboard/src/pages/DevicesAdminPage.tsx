import { useEffect, useState } from 'react';
import { MapPin, Pause, Play, ShieldAlert, Star, UserPlus } from 'lucide-react';
import { api } from '../api/client';
import { StatusBadge } from '../components/StatusBadge';
import type { DeviceItem, DeviceRegistration, Employee, Team } from '../types/api';

export function DevicesAdminPage() {
  const [pending, setPending] = useState<DeviceRegistration[]>([]);
  const [devices, setDevices] = useState<DeviceItem[]>([]);
  const [employees, setEmployees] = useState<Employee[]>([]);
  const [teams, setTeams] = useState<Team[]>([]);
  const [selectedEmp, setSelectedEmp] = useState<Record<string, string>>({});

  // Map Employee ID & Name form
  const [empCode, setEmpCode] = useState('');
  const [empName, setEmpName] = useState('');
  const [empEmail, setEmpEmail] = useState('');
  const [empTeamId, setEmpTeamId] = useState('');
  const [mapError, setMapError] = useState('');
  const [mapSuccess, setMapSuccess] = useState('');

  // Revoke confirmation modal state
  const [revokeTarget, setRevokeTarget] = useState<DeviceItem | null>(null);

  const load = () => {
    api.getPendingRegistrations().then(setPending).catch(() => {});
    api.getDevices().then(setDevices).catch(() => {});
    api.getEmployees().then(setEmployees).catch(() => {});
    api.getTeams().then(setTeams).catch(() => {});
  };

  useEffect(load, []);

  const handleMapEmployee = async (e: React.FormEvent) => {
    e.preventDefault();
    setMapError('');
    setMapSuccess('');
    try {
      const code = empCode.trim().toUpperCase();
      const existing = employees.find((x) => x.employeeCode.toUpperCase() === code);
      if (existing) {
        await api.updateEmployee(existing.id, {
          fullName: empName.trim(),
          department: existing.department || 'General',
          jobTitle: existing.jobTitle || 'Employee',
          teamId: empTeamId || existing.teamId,
          isActive: true,
          timezone: existing.timezone || 'UTC'
        });
        setMapSuccess(`Updated mapping for ${code} → ${empName.trim()}`);
      } else {
        await api.createEmployee({
          employeeCode: code,
          fullName: empName.trim(),
          email: empEmail.trim() || `${code.toLowerCase()}@teamtrack.local`,
          department: 'General',
          jobTitle: 'Employee',
          teamId: empTeamId || undefined
        });
        setMapSuccess(`Mapped ${code} → ${empName.trim()}`);
      }
      setEmpCode('');
      setEmpName('');
      setEmpEmail('');
      load();
    } catch (err) {
      setMapError(err instanceof Error ? err.message : 'Failed to map employee');
    }
  };

  const handleApprove = async (reg: DeviceRegistration) => {
    const empId = selectedEmp[reg.id] || reg.employeeId;
    if (!empId) return;
    await api.approveRegistration(reg.id, empId, 'Approved via Admin Dashboard');
    load();
  };

  const confirmRevoke = async () => {
    if (!revokeTarget) return;
    await api.revokeDevice(revokeTarget.id);
    setRevokeTarget(null);
    load();
  };

  const handleStop = async (deviceId: string) => {
    await api.stopDevice(deviceId);
    load();
  };

  const handleStart = async (deviceId: string) => {
    await api.startDevice(deviceId);
    load();
  };

  const handleToggleStar = async (deviceId: string) => {
    await api.toggleStarDevice(deviceId);
    load();
  };

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold tracking-tight">Device Authorization &amp; Fleet</h1>
        <p className="text-sm text-slate-500 dark:text-slate-400">
          Map Employee IDs to names, approve company workstations, monitor last sync, and manage device states.
        </p>
      </div>

      {/* Map Employee ID and Employee Name */}
      <div className="glass-panel p-6">
        <h2 className="text-base font-semibold mb-3 flex items-center gap-2">
          <UserPlus className="h-4 w-4 text-sky-500" />
          Map Employee ID &amp; Employee Name
        </h2>
        <form onSubmit={handleMapEmployee} className="grid grid-cols-1 sm:grid-cols-5 gap-3">
          <input
            type="text"
            placeholder="Employee ID (e.g. EMP-002)"
            value={empCode}
            onChange={(e) => setEmpCode(e.target.value)}
            className="glass-input"
            required
          />
          <input
            type="text"
            placeholder="Employee Name"
            value={empName}
            onChange={(e) => setEmpName(e.target.value)}
            className="glass-input"
            required
          />
          <input
            type="email"
            placeholder="Email (optional for new)"
            value={empEmail}
            onChange={(e) => setEmpEmail(e.target.value)}
            className="glass-input"
          />
          <select value={empTeamId} onChange={(e) => setEmpTeamId(e.target.value)} className="glass-input">
            <option value="">Default Team</option>
            {teams.map((t) => (
              <option key={t.id} value={t.id}>{t.name}</option>
            ))}
          </select>
          <button
            type="submit"
            className="rounded-xl bg-sky-600 px-4 py-2 text-xs font-semibold text-white hover:bg-sky-700"
          >
            Save ID Mapping
          </button>
        </form>
        {mapError && <div className="mt-2 text-xs text-rose-500">{mapError}</div>}
        {mapSuccess && <div className="mt-2 text-xs text-emerald-500">{mapSuccess}</div>}
      </div>

      {/* Pending Device Registrations */}
      <div className="glass-panel p-6">
        <h2 className="text-base font-semibold mb-4">Pending Device Registrations ({pending.length})</h2>
        <div className="space-y-3">
          {pending.length === 0 && <div className="text-sm text-slate-500">No pending registration requests.</div>}
          {pending.map((reg) => (
            <div
              key={reg.id}
              className="flex flex-wrap items-center justify-between gap-4 border border-slate-200 dark:border-slate-800 rounded-xl p-4"
            >
              <div>
                <div className="font-semibold">
                  {reg.deviceName} <span className="font-mono text-xs text-slate-500">({reg.machineId})</span>
                </div>
                <div className="text-xs text-slate-500 space-x-2">
                  <span>ID/Email: {reg.requestedByEmail}</span>
                  {reg.windowsUsername && <span>· User: {reg.windowsUsername}</span>}
                  {reg.macAddress && <span>· MAC: {reg.macAddress}</span>}
                  {reg.location && <span>· Loc: {reg.location}</span>}
                </div>
              </div>
              <div className="flex items-center gap-3">
                <select
                  value={selectedEmp[reg.id] || reg.employeeId || ''}
                  onChange={(e) => setSelectedEmp((prev) => ({ ...prev, [reg.id]: e.target.value }))}
                  className="glass-input"
                >
                  <option value="">Assign Employee...</option>
                  {employees.map((e) => (
                    <option key={e.id} value={e.id}>
                      {e.employeeCode} – {e.fullName}
                    </option>
                  ))}
                </select>
                <button
                  onClick={() => handleApprove(reg)}
                  className="rounded-xl bg-emerald-600 px-4 py-2 text-xs font-semibold text-white hover:bg-emerald-700"
                >
                  Approve
                </button>
              </div>
            </div>
          ))}
        </div>
      </div>

      {/* Registered Devices */}
      <div className="glass-panel p-6 overflow-x-auto">
        <h2 className="text-base font-semibold mb-4">Registered Devices ({devices.length})</h2>
        <table className="w-full text-sm text-left">
          <thead className="border-b border-slate-200 dark:border-slate-800 text-xs uppercase text-slate-500">
            <tr>
              <th className="py-2.5 pr-3">Star</th>
              <th className="py-2.5">Device / MAC</th>
              <th className="py-2.5">Employee (ID &amp; Name)</th>
              <th className="py-2.5">Win User</th>
              <th className="py-2.5">Location</th>
              <th className="py-2.5">Live Status</th>
              <th className="py-2.5">Auth State</th>
              <th className="py-2.5">Last Sync</th>
              <th className="py-2.5 text-right">Actions</th>
            </tr>
          </thead>
          <tbody className="divide-y divide-slate-200/60 dark:divide-slate-800/60">
            {devices.map((d) => (
              <tr key={d.id} className="hover:bg-slate-100/40 dark:hover:bg-slate-800/30">
                <td className="py-2.5 pr-3">
                  <button
                    onClick={() => handleToggleStar(d.id)}
                    title={d.isStarred ? 'Unstar device' : 'Star device'}
                    className="p-1 rounded-lg hover:bg-amber-500/10"
                  >
                    <Star
                      className={`h-4 w-4 ${
                        d.isStarred ? 'fill-amber-400 text-amber-400' : 'text-slate-400'
                      }`}
                    />
                  </button>
                </td>
                <td className="py-2.5">
                  <div className="font-medium">{d.deviceName}</div>
                  <div className="font-mono text-[11px] text-slate-500">{d.macAddress ?? d.machineId}</div>
                </td>
                <td className="py-2.5">
                  <span className="font-semibold">{d.employeeName}</span>{' '}
                  <span className="text-xs text-slate-500">({d.employeeCode})</span>
                </td>
                <td className="py-2.5 text-xs font-mono text-slate-500">{d.windowsUsername ?? '—'}</td>
                <td className="py-2.5 text-xs">
                  {d.location ? (
                    <span className="inline-flex items-center gap-1">
                      <MapPin className="h-3 w-3 text-sky-500" />
                      {d.location}
                    </span>
                  ) : (
                    '—'
                  )}
                </td>
                <td className="py-2.5">
                  <StatusBadge status={d.liveStatus} />
                </td>
                <td className="py-2.5 text-xs">
                  {d.status === 1
                    ? 'Approved'
                    : d.status === 2
                    ? 'Revoked'
                    : d.status === 3
                    ? 'Stopped'
                    : 'Pending'}
                </td>
                <td className="py-2.5 text-xs text-slate-500">
                  {d.lastSeenAt ? new Date(d.lastSeenAt).toLocaleString() : 'Never'}
                </td>
                <td className="py-2.5 text-right space-x-2 whitespace-nowrap">
                  {d.status === 1 && (
                    <button
                      onClick={() => handleStop(d.id)}
                      className="inline-flex items-center gap-1 text-xs font-semibold text-amber-500 hover:underline"
                    >
                      <Pause className="h-3 w-3" /> Stop
                    </button>
                  )}
                  {d.status === 3 && (
                    <button
                      onClick={() => handleStart(d.id)}
                      className="inline-flex items-center gap-1 text-xs font-semibold text-emerald-500 hover:underline"
                    >
                      <Play className="h-3 w-3" /> Start
                    </button>
                  )}
                  {d.status !== 2 && (
                    <button
                      onClick={() => setRevokeTarget(d)}
                      className="text-xs font-semibold text-rose-500 hover:underline"
                    >
                      Revoke
                    </button>
                  )}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>

      {/* Revoke Confirmation Popup */}
      {revokeTarget && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-950/70 backdrop-blur-sm p-4">
          <div className="glass-panel max-w-md w-full p-6 space-y-4">
            <div className="flex items-center gap-3 text-rose-500">
              <ShieldAlert className="h-6 w-6" />
              <h3 className="text-lg font-bold">Confirm Device Revocation</h3>
            </div>
            <p className="text-sm text-slate-600 dark:text-slate-300">
              Are you sure you want to revoke <span className="font-semibold">{revokeTarget.deviceName}</span> (
              {revokeTarget.employeeName} · {revokeTarget.employeeCode})? The agent will stop syncing and its Server /
              Employee ID fields will be unlocked for re-registration.
            </p>
            <div className="flex justify-end gap-3 pt-2">
              <button
                onClick={() => setRevokeTarget(null)}
                className="rounded-xl px-4 py-2 text-xs font-semibold bg-slate-200 dark:bg-slate-800 hover:opacity-90"
              >
                Cancel
              </button>
              <button
                onClick={confirmRevoke}
                className="rounded-xl bg-rose-600 px-4 py-2 text-xs font-semibold text-white hover:bg-rose-700"
              >
                Yes, Revoke Device
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
