import { Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { STAGES, stageIndex } from '../core/catalog';
import { dayText, daysFromToday } from '../core/dates';
import { Video } from '../core/models';
import { Store } from '../core/store';
import { VideoActions } from '../core/video-actions';
import { AnimalIcon } from './animal-icon';

@Component({
  selector: 'app-video-card',
  imports: [RouterLink, AnimalIcon],
  template: `
    <article class="card vid">
      <app-animal-icon [group]="video().group" />
      <a [routerLink]="['/video', video().id]">{{ video().title || 'Chưa đặt tên' }}</a>
      @if (seriesLabel(); as label) {
        <div class="meta small">{{ label }}</div>
      }
      <div class="meta">{{ meta() }}</div>
      @if (next(); as n) {
        <button
          type="button"
          class="do ghost"
          [attr.aria-label]="'Xong khâu ' + stage().name + ', chuyển sang ' + n.name"
          (click)="actions.setStage(video(), n.id)"
        >
          Xong
        </button>
      } @else {
        <a class="btn do ghost" [routerLink]="['/video', video().id]">Số liệu</a>
      }
    </article>
  `,
})
export class VideoCard {
  protected readonly actions = inject(VideoActions);
  private readonly store = inject(Store);
  readonly video = input.required<Video>();
  protected readonly stage = computed(() => STAGES[stageIndex(this.video().stage)]);
  protected readonly next = computed(() => STAGES[stageIndex(this.video().stage) + 1]);
  protected readonly meta = computed(() => {
    const v = this.video();
    const late = v.stage !== 'posted' && v.publishDate && daysFromToday(v.publishDate) < 0;
    return `${dayText(v.publishDate)}${late ? ', đã qua ngày' : ''} · ${this.stage().name}`;
  });
  /** "Hiểu lầm thường gặp, tập 3" (prompt 21 mục 7). */
  protected readonly seriesLabel = computed(() => {
    const v = this.video();
    if (!v.seriesId) return null;
    const series = this.store.series().find((x) => x.id === v.seriesId);
    return series ? `${series.name}, tập ${v.episodeNo}` : null;
  });
}
