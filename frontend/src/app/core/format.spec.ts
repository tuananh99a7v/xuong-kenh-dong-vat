import { formatBytes } from './format';

describe('formatBytes', () => {
  it('đổi đúng đơn vị, làm tròn 1 số lẻ từ KB trở lên', () => {
    expect(formatBytes(0)).toBe('0 B');
    expect(formatBytes(512)).toBe('512 B');
    expect(formatBytes(1536)).toBe('1.5 KB');
    expect(formatBytes(5 * 1024 * 1024 * 1024)).toBe('5.0 GB');
    expect(formatBytes(-1)).toBe('?');
  });
});
