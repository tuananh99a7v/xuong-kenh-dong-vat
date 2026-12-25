import { DatePipe, DecimalPipe, PercentPipe } from '@angular/common';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { Api } from '../core/api';
import { PLATFORMS, REPORT_DIMENSION_NAMES } from '../core/catalog';
import { ReportDimension, ReportSummary, Video } from '../core/models';
import { Reports } from '../core/reports';
import { Store } from '../core/store';
import { AnimalIcon } from '../shared/animal-icon';

const AGE_CHOICES = [
  { hours: 24, label: '1 ngày' },
  { hours: 72, label: '3 ngày' },
  { hours: 168, label: '7 ngày' },
  { hours: 720, label: '30 ngày' },
];

const number = (n: number) => Math.round(n).toLocaleString('vi-VN');
const viewsOf = (v: Video) => v.posts.reduce((sum, p) => sum + (p.views ?? 0), 0);

@Component({
  selector: 'app-results',
  imports: [RouterLink, AnimalIcon, DatePipe, DecimalPipe, PercentPipe],
  templateUrl: './results.html',
})
export class Results implements OnInit {
  private readonly api = inject(Api);
  protected readonly store = inject(Store);
  protected readonly reports = inject(Reports);

  protected readonly ageChoices = AGE_CHOICES;
  protected readonly ageHours = signal(168);
  protected readonly summary = signal<ReportSummary | null>(null);
  protected readonly failed = signal(false);
  protected readonly number = number;
  protected readonly dimensionNames = REPORT_DIMENSION_NAMES;

  protected readonly tables = computed(() => {
    const s = this.summary();
    if (!s) return [];
    return s.dimensions.map((d) => ({
      key: d.dimension,
      title: this.dimensionNames[d.dimension]?.title ?? d.dimension,
      youTube: this.rows(d, 'youTube'),
      tikTok: this.rows(d, 'tikTok'),
    }));
  });

  protected readonly posted = computed(() =>
    this.store
      .videos()
      .filter((v) => v.stage === 'posted' || viewsOf(v) > 0)
      .reverse()
      .map((v) => ({
        id: v.id,
        title: v.title,
        group: v.group,
        hasViews: viewsOf(v) > 0,
        meta: viewsOf(v)
          ? v.posts
              .filter((p) => p.views)
              .map(
                (p) =>
                  `${PLATFORMS[p.platform]} ${number(p.views!)} lượt${p.retention != null ? `, ${p.retention.toLocaleString('vi-VN')}% ở lại` : ''}`,
              )
              .join(' · ')
          : 'Chưa có số liệu',
      })),
  );

  private rows(d: ReportDimension, platform: 'youTube' | 'tikTok') {
    const names = this.dimensionNames[d.dimension]?.names ?? {};
    const rows = d[platform];
    const topMedian = Math.max(1, ...rows.filter((r) => r.ranked).map((r) => r.medianViews ?? 0));
    return rows.map((r) => ({
      name: names[r.groupKey] ?? r.groupKey,
      videos: r.videoCount,
      ranked: r.ranked,
      medianText: r.medianViews == null ? 'Chưa đủ để kết luận' : `${number(r.medianViews)} lượt (trung vị)`,
      width: r.ranked && r.medianViews != null ? Math.max(2, (r.medianViews / topMedian) * 70) : 0,
    }));
  }

  async ngOnInit() {
    await this.store.flushAll();
    const channelId = this.store.channel().id;
    await this.loadSummary(channelId, this.ageHours());
    await this.reports.load(channelId);
  }

  protected async changeAge(hours: number) {
    this.ageHours.set(hours);
    await this.loadSummary(this.store.channel().id, hours);
  }

  private async loadSummary(channelId: string, ageHours: number) {
    try {
      this.summary.set(await firstValueFrom(this.api.reportSummary(channelId, ageHours)));
      this.failed.set(false);
    } catch {
      this.failed.set(true);
    }
  }

  protected async askForLessons(reportId: string) {
    await this.reports.askForLessons(reportId);
  }
}
