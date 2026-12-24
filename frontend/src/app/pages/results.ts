import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { Api } from '../core/api';
import { FORMATS, GROUPS, PLATFORMS } from '../core/catalog';
import { Stats, StatRow, Video } from '../core/models';
import { Store } from '../core/store';
import { AnimalIcon } from '../shared/animal-icon';

const number = (n: number) => Math.round(n).toLocaleString('vi-VN');
const viewsOf = (v: Video) => v.posts.reduce((sum, p) => sum + (p.views ?? 0), 0);

@Component({
  selector: 'app-results',
  imports: [RouterLink, AnimalIcon],
  templateUrl: './results.html',
})
export class Results implements OnInit {
  private readonly api = inject(Api);
  protected readonly store = inject(Store);
  protected readonly stats = signal<Stats | null>(null);
  protected readonly failed = signal(false);
  protected readonly number = number;

  protected readonly charts = computed(() => {
    const s = this.stats();
    if (!s?.videosWithViews) return [];
    return [
      { title: 'Lượt xem trung bình theo nhóm', rows: bars(s.byGroup, GROUPS) },
      { title: 'Theo kiểu video', rows: bars(s.byFormat, FORMATS) },
      { title: 'Theo nền tảng', rows: bars(s.byPlatform, PLATFORMS) },
    ];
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

  async ngOnInit() {
    try {
      await this.store.flushAll();
      this.stats.set(await firstValueFrom(this.api.stats()));
    } catch {
      this.failed.set(true);
    }
  }
}

function bars(rows: StatRow[], names: Record<string, string>) {
  const top = rows[0]?.averageViews || 1;
  return rows.map((r) => ({
    name: names[r.key] ?? 'Khác',
    videos: r.videos,
    value: number(r.averageViews),
    width: Math.max(2, (r.averageViews / top) * 70),
  }));
}
