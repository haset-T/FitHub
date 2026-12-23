export function localTodayIso(): string {
  const now = new Date();
  const y = now.getFullYear();
  const m = String(now.getMonth() + 1).padStart(2, '0');
  const d = String(now.getDate()).padStart(2, '0');
  return `${y}-${m}-${d}`;
}

export function computeTrainerPeriodEndDate(startDateIso: string): string {
  const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(startDateIso);
  if (!match) return '';
  const year = Number(match[1]);
  const month = Number(match[2]);
  const day = Number(match[3]);
  const date = new Date(year, month - 1, day + 29);
  if (Number.isNaN(date.getTime())) return '';
  const y = date.getFullYear();
  const m = String(date.getMonth() + 1).padStart(2, '0');
  const d = String(date.getDate()).padStart(2, '0');
  return `${y}-${m}-${d}`;
}

export function isMembershipEndsBeforePeriodError(status: number, detail: string): boolean {
  return status === 409 && detail.includes('before the trainer subscription ends');
}

export function formatAssignmentPeriod(startDate: string, periodEndDate?: string | null): string {
  return periodEndDate ? ` (${startDate} to ${periodEndDate})` : '';
}
