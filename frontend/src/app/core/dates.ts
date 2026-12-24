const WEEKDAYS = ['CN', 'T2', 'T3', 'T4', 'T5', 'T6', 'T7'];

export const weekdayName = (day: number) => WEEKDAYS[day];

/** Ngày theo giờ của máy đang dùng, không đổi sang UTC. */
export const isoDate = (d: Date) =>
  `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;

export const today = () => isoDate(new Date());

const parse = (iso: string) => {
  const [y, m, d] = iso.split('-').map(Number);
  return new Date(y, m - 1, d);
};

export function addDays(iso: string, days: number): string {
  const d = parse(iso);
  d.setDate(d.getDate() + days);
  return isoDate(d);
}

export const daysFromToday = (iso: string) =>
  Math.round((parse(iso).getTime() - parse(today()).getTime()) / 864e5);

export function dayText(iso: string | null): string {
  if (!iso) return 'Chưa có ngày';
  const d = parse(iso);
  const text = `${WEEKDAYS[d.getDay()]} ${d.getDate()}/${d.getMonth() + 1}`;
  const gap = daysFromToday(iso);
  return gap === 0 ? `Hôm nay, ${text}` : gap === 1 ? `Ngày mai, ${text}` : text;
}
