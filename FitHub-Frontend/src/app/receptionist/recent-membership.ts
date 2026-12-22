export interface RecentMembership {
  id: number;
  customerRecordId: number;
  customerFullName: string;
  customerPhone: string;
  packageName: string;
  startDate: string;
  endDate: string;
  status: number;
  isFrozen?: boolean;
}
