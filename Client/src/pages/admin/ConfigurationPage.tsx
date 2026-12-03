import React, { useEffect, useMemo, useState } from 'react';
import { configurationApi } from '../../api/configurationApi';
import { Alert } from '../../components/common/Alert';
import { Button } from '../../components/common/Button';
import { Select } from '../../components/common/Select';
import { CalendarIcon, ShieldIcon } from '../../components/icons/Icons';
import type { SystemConfiguration } from '../../types';

const MIN_TARGET = 1;
const MAX_TARGET = 10;

const BASE_HOURS = Array.from({ length: 13 }, (_, index) => index + 6); // 06:00 - 18:00
const BASE_NOTICE_DAYS = [0, 7, 14, 30, 45, 60, 90, 180];

interface ToggleRowProps {
  id: string;
  label: string;
  description: string;
  checked: boolean;
  disabled?: boolean;
  onChange: (checked: boolean) => void;
}

const ToggleRow: React.FC<ToggleRowProps> = ({
  id,
  label,
  description,
  checked,
  disabled,
  onChange,
}) => (
  <div className="config-toggle-row">
    <div className="config-toggle-text">
      <span className="config-toggle-label" id={`${id}-label`}>
        {label}
      </span>
      <span className="config-toggle-desc">{description}</span>
    </div>
    <label className="config-switch">
      <input
        type="checkbox"
        checked={checked}
        disabled={disabled}
        aria-labelledby={`${id}-label`}
        onChange={(event) => onChange(event.target.checked)}
      />
      <span className="config-switch-track" aria-hidden="true" />
      <span className="config-switch-thumb" aria-hidden="true" />
    </label>
  </div>
);

export const ConfigurationPage: React.FC = () => {
  const [configuration, setConfiguration] = useState<SystemConfiguration | null>(null);
  const [defaultTarget, setDefaultTarget] = useState('1');
  const [maxTarget, setMaxTarget] = useState('10');
  const [startHour, setStartHour] = useState('9');
  const [contractRenewalNoticeDays, setContractRenewalNoticeDays] = useState('30');
  const [renewalRemindersEnabled, setRenewalRemindersEnabled] = useState(true);
  const [notifyAdmins, setNotifyAdmins] = useState(false);
  const [scheduleTimeZone, setScheduleTimeZone] = useState('Africa/Addis_Ababa');
  const [isLoading, setIsLoading] = useState(true);
  const [isSaving, setIsSaving] = useState(false);
  const [pageError, setPageError] = useState<{ message: string; details?: string[] } | null>(null);
  const [successMessage, setSuccessMessage] = useState<string | null>(null);

  const applyConfiguration = (config: SystemConfiguration) => {
    setConfiguration(config);
    setDefaultTarget(String(config.defaultDailyTouchpointTarget ?? MIN_TARGET));
    setMaxTarget(String(config.maxDailyTouchpointTarget ?? MAX_TARGET));
    setStartHour(String(config.touchpointStartHour ?? 9));
    setContractRenewalNoticeDays(String(config.contractRenewalNoticeDays ?? 30));
    setRenewalRemindersEnabled(config.renewalRemindersEnabled ?? true);
    setNotifyAdmins(config.notifyAdminsOnContractEvents ?? false);
    setScheduleTimeZone(config.scheduleTimeZone || 'Africa/Addis_Ababa');
  };

  const loadConfiguration = async () => {
    setIsLoading(true);
    setPageError(null);
    try {
      const config = await configurationApi.getConfiguration();
      applyConfiguration(config);
    } catch (err: any) {
      setPageError({
        message: err.message || 'Failed to load system configuration.',
        details: err.errors,
      });
    } finally {
      setIsLoading(false);
    }
  };

  useEffect(() => {
    loadConfiguration();
  }, []);

  const timeZoneOptions = useMemo(() => {
    const zones = ['Africa/Addis_Ababa', 'Africa/Nairobi', 'Africa/Cairo', 'Africa/Lagos', 'Europe/London', 'UTC'];
    if (scheduleTimeZone && !zones.includes(scheduleTimeZone)) zones.unshift(scheduleTimeZone);
    return zones.map((zone) => ({ value: zone, label: zone.replace('_', ' ') }));
  }, [scheduleTimeZone]);

  const hourOptions = useMemo(() => {
    const current = parseInt(startHour, 10);
    const hours = [...BASE_HOURS];
    if (!isNaN(current) && !hours.includes(current)) {
      hours.push(current);
      hours.sort((a, b) => a - b);
    }
    return hours.map((hour) => ({
      value: String(hour),
      label: `${String(hour).padStart(2, '0')}:00`,
    }));
  }, [startHour]);

  const targetOptions = useMemo(
    () =>
      Array.from({ length: MAX_TARGET - MIN_TARGET + 1 }, (_, index) => {
        const value = MIN_TARGET + index;
        return { value: String(value), label: String(value) };
      }),
    []
  );

  const noticeOptions = useMemo(() => {
    const current = parseInt(contractRenewalNoticeDays, 10);
    const days = [...BASE_NOTICE_DAYS];
    if (!isNaN(current) && !days.includes(current)) {
      days.push(current);
      days.sort((a, b) => a - b);
    }
    return days.map((day) => ({
      value: String(day),
      label: day === 0 ? 'On the end date' : `${day} days before`,
    }));
  }, [contractRenewalNoticeDays]);

  const handleSave = async (event: React.FormEvent) => {
    event.preventDefault();
    setPageError(null);
    setSuccessMessage(null);

    const defaultCount = parseInt(defaultTarget, 10);
    const maxCount = parseInt(maxTarget, 10);

    if (defaultCount > maxCount) {
      setPageError({ message: 'Default touchpoints cannot be higher than the maximum.' });
      return;
    }

    setIsSaving(true);
    try {
      const updated = await configurationApi.updateConfiguration({
        defaultDailyTouchpointTarget: defaultCount,
        maxDailyTouchpointTarget: maxCount,
        touchpointStartHour: parseInt(startHour, 10),
        contractRenewalNoticeDays: parseInt(contractRenewalNoticeDays, 10),
        renewalRemindersEnabled,
        notifyAdminsOnContractEvents: notifyAdmins,
        scheduleTimeZone,
      });
      setConfiguration(updated);
      setSuccessMessage('Settings saved.');
    } catch (err: any) {
      setPageError({
        message: err.message || 'Failed to save system configuration.',
        details: err.errors,
      });
    } finally {
      setIsSaving(false);
    }
  };

  const lastUpdatedLabel = configuration?.updatedAt
    ? `Updated ${new Date(configuration.updatedAt).toLocaleDateString()}${
        configuration.updatedByName ? ` by ${configuration.updatedByName}` : ''
      }`
    : 'Using system defaults';

  return (
    <div className="configuration-page">
      <div className="view-headline-row flex-wrap">
        <div>
          <h2 className="main-page-title">Configuration</h2>
          <p className="main-page-subtitle">
            Simple platform settings for scheduling and contract renewals.
          </p>
        </div>
      </div>

      {successMessage && (
        <Alert variant="success" message={successMessage} onClose={() => setSuccessMessage(null)} />
      )}

      {pageError && (
        <Alert
          variant="error"
          message={pageError.message}
          details={pageError.details}
          onClose={() => setPageError(null)}
          action={
            <Button size="sm" variant="outline" onClick={loadConfiguration}>
              Retry
            </Button>
          }
        />
      )}

      <form onSubmit={handleSave}>
        <div className="config-layout">
          <section className="content-card config-card" aria-labelledby="config-schedule-title">
            <div className="config-card-head">
              <div className="config-section-icon">
                <CalendarIcon size={16} />
              </div>
              <div>
                <h3 className="config-section-title" id="config-schedule-title">
                  Support schedule
                </h3>
                <p className="config-card-sub">Daily touchpoint generation.</p>
              </div>
            </div>

            <div className="config-fields">
              <Select
                label="Start time"
                options={hourOptions}
                value={startHour}
                onChange={(event) => setStartHour(event.target.value)}
                helperText="First visit of the day."
                disabled={isLoading || isSaving}
              />
              <Select
                label="Time zone"
                options={timeZoneOptions}
                value={scheduleTimeZone}
                onChange={(event) => setScheduleTimeZone(event.target.value)}
                helperText="Touchpoint times and missed checks follow this zone."
                disabled={isLoading || isSaving}
              />
              <div className="config-grid">
                <Select
                  label="Default per agent"
                  options={targetOptions}
                  value={defaultTarget}
                  onChange={(event) => setDefaultTarget(event.target.value)}
                  helperText="Used when none is set."
                  disabled={isLoading || isSaving}
                />
                <Select
                  label="Maximum per agent"
                  options={targetOptions}
                  value={maxTarget}
                  onChange={(event) => setMaxTarget(event.target.value)}
                  helperText="Hard daily cap."
                  disabled={isLoading || isSaving}
                />
              </div>
            </div>
          </section>

          <section className="content-card config-card" aria-labelledby="config-contracts-title">
            <div className="config-card-head">
              <div className="config-section-icon">
                <ShieldIcon size={16} />
              </div>
              <div>
                <h3 className="config-section-title" id="config-contracts-title">
                  Contract renewals
                </h3>
                <p className="config-card-sub">Expiry reminders for customer contracts.</p>
              </div>
            </div>

            <div className="config-fields">
              <Select
                label="Reminder lead time"
                options={noticeOptions}
                value={contractRenewalNoticeDays}
                onChange={(event) => setContractRenewalNoticeDays(event.target.value)}
                helperText="When the team is reminded."
                disabled={isLoading || isSaving}
              />
              <div className="config-toggle-list">
                <ToggleRow
                  id="renewal-reminders"
                  label="Send renewal reminders"
                  description="Notify support and marketing heads before expiry."
                  checked={renewalRemindersEnabled}
                  disabled={isLoading || isSaving}
                  onChange={setRenewalRemindersEnabled}
                />
                <ToggleRow
                  id="notify-admins"
                  label="Also notify admins"
                  description="Copies admins on contract alerts."
                  checked={notifyAdmins}
                  disabled={isLoading || isSaving}
                  onChange={setNotifyAdmins}
                />
              </div>
            </div>
          </section>
        </div>

        <div className="content-card config-save-bar">
          <span className="config-last-updated">
            {isLoading ? 'Loading configuration…' : lastUpdatedLabel}
          </span>
          <Button type="submit" variant="primary" size="sm" isLoading={isSaving} disabled={isLoading}>
            Save changes
          </Button>
        </div>
      </form>
    </div>
  );
};
