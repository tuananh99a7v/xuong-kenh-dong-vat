import { addDays, dayText, today } from './dates';

describe('dates', () => {
  beforeEach(() => {
    vi.useFakeTimers();
    // 0 giờ 30 sáng thứ Năm theo giờ máy
    vi.setSystemTime(new Date(2026, 11, 24, 0, 30));
  });
  afterEach(() => vi.useRealTimers());

  it('lấy ngày theo giờ máy, không lệch sang hôm trước', () => {
    expect(today()).toBe('2026-12-24');
    expect(addDays('2026-12-31', 1)).toBe('2027-01-01');
  });

  it('gọi tên ngày gần', () => {
    expect(dayText('2026-12-24')).toBe('Hôm nay, T5 24/12');
    expect(dayText('2026-12-25')).toBe('Ngày mai, T6 25/12');
    expect(dayText('2026-12-27')).toBe('CN 27/12');
    expect(dayText(null)).toBe('Chưa có ngày');
  });
});
