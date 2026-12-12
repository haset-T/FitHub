export interface ExpiringSoonSample {
  id: number;
  customerName: string;
  phone: string;
  packageName: string;
  daysLeft: number;
}

export const MOCK_CHECKINS_TODAY = 24;

export const MOCK_EXPIRING_SOON: ExpiringSoonSample[] = [
  {
    id: 1,
    customerName: 'Abebe Bikila',
    phone: '+251911223344',
    packageName: 'Monthly Standard',
    daysLeft: 2
  },
  {
    id: 2,
    customerName: 'Sara Tesfaye',
    phone: '+251922334455',
    packageName: 'Quarterly Pro',
    daysLeft: 4
  },
  {
    id: 3,
    customerName: 'Dawit Mekonnen',
    phone: '+251933445566',
    packageName: 'Monthly Standard',
    daysLeft: 6
  }
];
