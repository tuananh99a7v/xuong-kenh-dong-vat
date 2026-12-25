import { MetricPoint, RetentionPoint, SceneBoundary } from './models';

/** Không thêm thư viện vẽ biểu đồ (docs/19 mục 7) — tự tính toạ độ SVG từ số liệu thô. */

function linePath(xs: number[], ys: number[]): string {
  if (xs.length === 0) return '';
  return xs.map((x, i) => `${i === 0 ? 'M' : 'L'}${x.toFixed(2)},${ys[i].toFixed(2)}`).join(' ');
}

export interface ViewsChart {
  path: string;
  maxViews: number;
}

/** Trục x theo đúng thời gian thật (không chia đều theo số điểm) vì khoảng cách giữa các lần lấy số liệu
 * không đều nhau. */
export function viewsChart(points: MetricPoint[], width: number, height: number, padding = 8): ViewsChart {
  const withViews = points.filter((p): p is MetricPoint & { views: number } => p.views !== null);
  if (withViews.length === 0) return { path: '', maxViews: 0 };

  const times = withViews.map((p) => new Date(p.capturedAt).getTime());
  const tMin = Math.min(...times);
  const tMax = Math.max(...times);
  const maxViews = Math.max(...withViews.map((p) => p.views), 1);

  const xs = times.map((t) => (tMax === tMin ? width / 2 : padding + ((t - tMin) / (tMax - tMin)) * (width - 2 * padding)));
  const ys = withViews.map((p) => height - padding - (p.views / maxViews) * (height - 2 * padding));
  return { path: linePath(xs, ys), maxViews };
}

export interface RetentionChart {
  path: string;
  maxWatching: number;
}

/** maxWatching tối thiểu 2 để đường "bằng trung bình" (watching = 1) luôn nằm ở nửa dưới biểu đồ, dễ đọc. */
export function retentionChart(retention: RetentionPoint[], width: number, height: number, padding = 8): RetentionChart {
  if (retention.length === 0) return { path: '', maxWatching: 1 };
  const sorted = [...retention].sort((a, b) => a.ratio - b.ratio);
  const maxWatching = Math.max(2, ...sorted.map((p) => p.watching));

  const xs = sorted.map((p) => padding + p.ratio * (width - 2 * padding));
  const ys = sorted.map((p) => height - padding - (p.watching / maxWatching) * (height - 2 * padding));
  return { path: linePath(xs, ys), maxWatching };
}

/** Vạch chia giữa các cảnh — bỏ ranh giới cuối cùng (end = 1) vì đó là hết video, không phải chỗ chia cảnh. */
export function boundaryXs(boundaries: SceneBoundary[], width: number, padding = 8): number[] {
  return boundaries.slice(0, -1).map((b) => padding + b.end * (width - 2 * padding));
}

function watchingAt(retention: RetentionPoint[], ratio: number): number | null {
  if (retention.length === 0) return null;
  let best = retention[0];
  for (const p of retention) if (Math.abs(p.ratio - ratio) < Math.abs(best.ratio - ratio)) best = p;
  return best.watching;
}

export interface WorstScene {
  sceneId: string;
  dropPercent: number;
}

/** Cảnh tụt nhiều nhất: so mức xem (so với trung bình) ở đầu và cuối mỗi cảnh, lấy cảnh tụt nhiều nhất. */
export function worstDrop(retention: RetentionPoint[], boundaries: SceneBoundary[]): WorstScene | null {
  let worst: WorstScene | null = null;
  for (const b of boundaries) {
    const wStart = watchingAt(retention, b.start);
    const wEnd = watchingAt(retention, b.end);
    if (wStart === null || wEnd === null) continue;
    const dropPercent = (wStart - wEnd) * 100;
    if (!worst || dropPercent > worst.dropPercent) worst = { sceneId: b.sceneId, dropPercent };
  }
  return worst;
}
