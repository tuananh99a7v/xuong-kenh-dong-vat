import { boundaryXs, retentionChart, viewsChart, worstDrop } from './metrics-chart';
import { MetricPoint, RetentionPoint, SceneBoundary } from './models';

const point = (p: Partial<MetricPoint>): MetricPoint => ({
  capturedAt: '2027-01-01T00:00:00Z',
  ageHours: null,
  views: null,
  engagedViews: null,
  likes: null,
  comments: null,
  shares: null,
  averageViewPercentage: null,
  averageViewSeconds: null,
  newFollowers: null,
  isManual: false,
  ...p,
});

describe('viewsChart', () => {
  it('không có điểm nào có views thì trả path rỗng', () => {
    expect(viewsChart([point({ views: null })], 100, 50).path).toBe('');
  });

  it('hai điểm cách đều thời gian ra đúng toạ độ hai đầu', () => {
    const points = [
      point({ capturedAt: '2027-01-01T00:00:00Z', views: 0 }),
      point({ capturedAt: '2027-01-02T00:00:00Z', views: 100 }),
    ];
    const { path, maxViews } = viewsChart(points, 100, 50, 0);
    expect(maxViews).toBe(100);
    expect(path).toBe('M0.00,50.00 L100.00,0.00');
  });
});

describe('retentionChart', () => {
  it('không có điểm nào thì trả path rỗng và maxWatching mặc định', () => {
    expect(retentionChart([], 100, 50)).toEqual({ path: '', maxWatching: 1 });
  });

  it('watching bằng 1 (trung bình) nằm ở nửa dưới vì maxWatching tối thiểu là 2', () => {
    const { path } = retentionChart([{ ratio: 0, watching: 1 }], 100, 50, 0);
    expect(path).toBe('M0.00,25.00');
  });
});

describe('boundaryXs', () => {
  it('bỏ ranh giới cuối (end=1), chỉ còn vạch chia giữa các cảnh', () => {
    const boundaries: SceneBoundary[] = [
      { sceneId: 'a', start: 0, end: 0.25 },
      { sceneId: 'b', start: 0.25, end: 0.75 },
      { sceneId: 'c', start: 0.75, end: 1 },
    ];
    expect(boundaryXs(boundaries, 100, 0)).toEqual([25, 75]);
  });
});

describe('worstDrop', () => {
  it('tìm đúng cảnh có mức xem tụt nhiều nhất giữa đầu và cuối cảnh', () => {
    const retention: RetentionPoint[] = [
      { ratio: 0, watching: 1.2 },
      { ratio: 0.25, watching: 1.1 },
      { ratio: 0.75, watching: 0.5 },
      { ratio: 1, watching: 0.45 },
    ];
    const boundaries: SceneBoundary[] = [
      { sceneId: 'a', start: 0, end: 0.25 },
      { sceneId: 'b', start: 0.25, end: 0.75 },
      { sceneId: 'c', start: 0.75, end: 1 },
    ];
    const worst = worstDrop(retention, boundaries);
    expect(worst?.sceneId).toBe('b');
    expect(worst?.dropPercent).toBeCloseTo(60, 5);
  });

  it('không có số liệu giữ chân thì trả null', () => {
    expect(worstDrop([], [{ sceneId: 'a', start: 0, end: 1 }])).toBeNull();
  });
});
