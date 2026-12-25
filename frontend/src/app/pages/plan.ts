import { Component, computed, ElementRef, inject, signal, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Assistant } from '../core/assistant';
import { STAGES, stageIndex } from '../core/catalog';
import { Clipboard } from '../core/clipboard';
import { addDays, dayText, today, weekdayName } from '../core/dates';
import { NameSuggestion, Script } from '../core/models';
import { captionOf, narrationOf, readingSeconds } from '../core/script-text';
import { Store } from '../core/store';
import { Toast } from '../core/toast';
import { VideoActions } from '../core/video-actions';
import { AnimalIcon } from '../shared/animal-icon';
import { HeroArt } from '../shared/hero-art';
import { VideoCard } from '../shared/video-card';

@Component({
  selector: 'app-plan',
  imports: [RouterLink, AnimalIcon, HeroArt, VideoCard],
  templateUrl: './plan.html',
})
export class Plan {
  protected readonly store = inject(Store);
  protected readonly actions = inject(VideoActions);
  private readonly toast = inject(Toast);
  private readonly clipboard = inject(Clipboard);
  private readonly assistant = inject(Assistant);
  private readonly autoBox = viewChild<ElementRef<HTMLDetailsElement>>('auto');

  protected readonly byStage = signal(false);
  protected readonly from = signal(addDays(today(), 1));
  protected readonly withScripts = signal(true);
  protected readonly names = signal<NameSuggestion[]>([]);

  /** Lọc kế hoạch theo loạt (prompt 21 mục 7), '' là xem tất cả. */
  protected readonly seriesFilter = signal('');
  protected readonly newVideoSeriesId = signal('');

  protected readonly today = today();
  protected readonly weekdays = [1, 2, 3, 4, 5, 6, 0].map((day) => ({
    day,
    name: weekdayName(day),
  }));

  protected readonly filteredVideos = computed(() => {
    const seriesId = this.seriesFilter();
    const videos = this.store.videos();
    return seriesId ? videos.filter((x) => x.seriesId === seriesId) : videos;
  });
  /** "Làm tiếp" luôn theo TOÀN BỘ kế hoạch, không theo bộ lọc loạt bên dưới. */
  private readonly allTodo = computed(() => this.store.videos().filter((x) => x.stage !== 'posted'));
  protected readonly todo = computed(() => this.filteredVideos().filter((x) => x.stage !== 'posted'));
  protected readonly next = computed(() => {
    const video = this.allTodo()[0];
    if (!video) return null;
    const n = stageIndex(video.stage);
    return {
      video,
      day: dayText(video.publishDate),
      todo: STAGES[n].todo,
      stage: STAGES[n + 1].id,
    };
  });
  protected readonly inDateOrder = computed(() => [
    ...this.todo(),
    ...this.filteredVideos()
      .filter((x) => x.stage === 'posted')
      .reverse(),
  ]);
  protected readonly columns = computed(() =>
    STAGES.map((stage) => ({
      ...stage,
      videos: this.filteredVideos().filter((x) => x.stage === stage.id),
    })),
  );

  protected seconds = (script: Script) =>
    readingSeconds(narrationOf(script.scenes), this.store.channel().pace);

  protected openAuto() {
    const box = this.autoBox()?.nativeElement;
    if (!box) return;
    box.open = true;
    box.scrollIntoView({ block: 'center' });
  }

  protected toggleDay(day: number) {
    const days = this.store.channel().postDays;
    this.store.editChannel({
      postDays: days.includes(day) ? days.filter((x) => x !== day) : [...days, day],
    });
  }

  protected async schedule() {
    if (!this.store.channel().postDays.length)
      return this.toast.show('Chọn ít nhất một thứ trong tuần');
    const result = await this.store.schedule(this.from() || this.today, this.withScripts());
    if (!result) return;
    const count = result.created.length + result.scheduled.length;
    if (!count) return this.toast.show('Không còn video nào chờ xếp ngày');
    window.scrollTo({ top: 0 });
    this.toast.show(`Đã xếp ngày cho ${count} video`, 'Hoàn tác', () =>
      this.store.undoSchedule(result),
    );
  }

  protected async addScript(ideaId: string) {
    const video = await this.store.createVideo(ideaId);
    if (video)
      this.toast.show('Đã thêm vào kế hoạch', 'Mở video', () => this.actions.open(video.id));
  }

  protected setPace(input: HTMLInputElement) {
    const pace = input.valueAsNumber;
    if (pace >= 1.5 && pace <= 7) this.store.editChannel({ pace });
  }

  protected copyPlan() {
    const text = this.store
      .videos()
      .map((v) => {
        const head = `${v.title} | ${dayText(v.publishDate)} | ${STAGES[stageIndex(v.stage)].name}`;
        return `${head}\n${narrationOf(v.scenes)}\n\n${captionOf(v)}`;
      })
      .join('\n\n==========\n\n');
    return this.clipboard.copy(text, 'toàn bộ kế hoạch');
  }

  protected async suggestNames() {
    const result = await this.assistant.ask({ task: 'names' }, 'Claude đang nghĩ tên kênh…');
    if (result?.names) this.names.set(result.names);
  }

  protected useName(name: string) {
    this.store.editChannel({ name });
    this.toast.show('Đã đặt tên kênh');
  }
}
