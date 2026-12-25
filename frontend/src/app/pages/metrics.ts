import { Component, computed, effect, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { Api } from '../core/api';
import { PLATFORMS } from '../core/catalog';
import { Jobs } from '../core/jobs';
import { boundaryXs, retentionChart, viewsChart, worstDrop } from '../core/metrics-chart';
import { Platform, PlatformMetrics } from '../core/models';
import { Store } from '../core/store';
import { Toast } from '../core/toast';

const CHART_W = 600;
const CHART_H = 160;

/** 'YYYY-MM-DDTHH:mm' cho ô datetime-local, giờ máy (một mình ở Việt Nam nên không lệch múi giờ). */
function toLocalInput(iso: string | null): string {
  if (!iso) return '';
  const d = new Date(iso);
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`;
}

@Component({
  selector: 'app-metrics',
  imports: [RouterLink],
  templateUrl: './metrics.html',
})
export class MetricsPage {
  protected readonly store = inject(Store);
  protected readonly jobs = inject(Jobs);
  private readonly api = inject(Api);
  private readonly toast = inject(Toast);

  readonly id = input.required<string>();
  protected readonly video = computed(() => this.store.video(this.id()));
  protected readonly platformName = PLATFORMS;

  protected readonly metrics = signal<PlatformMetrics[]>([]);
  protected readonly syncJobId = signal<string | null>(null);
  protected readonly syncJob = computed(() => this.jobs.list().find((x) => x.id === this.syncJobId()));

  constructor() {
    effect(() => void this.load(this.id()));
    effect(() => {
      const job = this.syncJob();
      if (!job || job.status === 'queued' || job.status === 'running') return;
      this.syncJobId.set(null);
      void this.load(this.id());
      this.toast.show(job.status === 'done' ? 'Đã lấy số liệu mới' : 'Lấy số liệu lỗi, bạn thử lại nhé');
    });
  }

  private async load(videoId: string) {
    try {
      this.metrics.set(await firstValueFrom(this.api.metrics(videoId)));
    } catch {
      this.toast.show('Chưa lấy được số liệu');
    }
  }

  protected async syncNow() {
    try {
      const job = await firstValueFrom(this.api.syncMetrics());
      this.syncJobId.set(job.id);
      this.toast.show('Đang lấy số liệu YouTube...');
    } catch {
      this.toast.show('Chưa gọi được, bạn thử lại nhé');
    }
  }

  protected forPlatform(platform: Platform): PlatformMetrics | undefined {
    return this.metrics().find((x) => x.platform === platform);
  }

  protected viewsChart(platform: Platform) {
    const m = this.forPlatform(platform);
    return m ? viewsChart(m.points, CHART_W, CHART_H) : { path: '', maxViews: 0 };
  }

  protected retentionChart(platform: Platform) {
    const m = this.forPlatform(platform);
    return m ? retentionChart(m.retention, CHART_W, CHART_H) : { path: '', maxWatching: 1 };
  }

  protected boundaryXs(platform: Platform): number[] {
    const m = this.forPlatform(platform);
    return m ? boundaryXs(m.sceneBoundaries, CHART_W) : [];
  }

  protected worstScene(platform: Platform) {
    const m = this.forPlatform(platform);
    return m ? worstDrop(m.retention, m.sceneBoundaries) : null;
  }

  protected sceneText(sceneId: string): string {
    const scene = this.video()?.scenes.find((x) => x.id === sceneId);
    return scene ? scene.narration.slice(0, 40) : 'cảnh đã đổi sau khi đăng';
  }

  protected chartWidth = CHART_W;
  protected chartHeight = CHART_H;

  /* ---------- publishedAt sửa tay ---------- */

  protected publishedAtInput(platform: Platform): string {
    return toLocalInput(this.forPlatform(platform)?.publishedAt ?? null);
  }

  protected savePublishedAt(platform: Platform, value: string) {
    const video = this.video();
    if (!video) return;
    const post = video.posts.find((x) => x.platform === platform);
    if (!post) return;
    const publishedAt = value ? new Date(value).toISOString() : null;
    const others = video.posts.filter((x) => x.platform !== platform);
    this.store.edit(video.id, { posts: [...others, { ...post, publishedAt }] });
  }

  /* ---------- nhập tay TikTok (prompt 19 mục 5) ---------- */

  protected readonly manualViews = signal('');
  protected readonly manualRetention = signal('');
  protected readonly manualLikes = signal('');
  protected readonly manualNewFollowers = signal('');

  protected async saveManual(platform: Platform) {
    const toNum = (s: string) => (s.trim() === '' ? null : Number(s));
    try {
      await firstValueFrom(
        this.api.addMetric(this.id(), {
          platform,
          views: toNum(this.manualViews()),
          retention: toNum(this.manualRetention()),
          likes: toNum(this.manualLikes()),
          newFollowers: toNum(this.manualNewFollowers()),
        }),
      );
      this.manualViews.set('');
      this.manualRetention.set('');
      this.manualLikes.set('');
      this.manualNewFollowers.set('');
      await this.load(this.id());
      this.toast.show('Đã ghi số liệu');
    } catch {
      this.toast.show('Chưa ghi được, bạn kiểm tra lại số nhé');
    }
  }
}
