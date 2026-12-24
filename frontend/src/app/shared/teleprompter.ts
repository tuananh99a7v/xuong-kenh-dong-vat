import {
  Component,
  computed,
  ElementRef,
  inject,
  input,
  OnDestroy,
  OnInit,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { Scene } from '../core/models';
import { countSyllables } from '../core/script-text';
import { Store } from '../core/store';
import { Toast } from '../core/toast';

const SIZE_KEY = 'xuong-kenh-co-chu';
const MIN_PACE = 1.5;
const MAX_PACE = 7;

/** Máy nhắc chữ: chữ tự cuộn theo tốc độ đọc, đọc xong thì đo lại tốc độ thật. */
@Component({
  selector: 'app-teleprompter',
  host: { '(document:keydown)': 'onKey($event)' },
  template: `
    <div class="tele" role="dialog" aria-modal="true" aria-label="Máy nhắc chữ">
      <div #box class="txt" tabindex="0" [style.font-size.px]="size()" (click)="toggle()">
        @for (line of lines(); track $index) {
          <p>{{ line }}</p>
        }
      </div>
      <div class="ctl">
        <button type="button" class="pri" (click)="toggle()">
          {{ running() ? 'Tạm dừng' : 'Chạy' }}
        </button>
        <output>{{ clock() }}</output>
        <button type="button" (click)="changePace(-0.3)">Chậm hơn</button>
        <button type="button" (click)="changePace(0.3)">Nhanh hơn</button>
        <button type="button" aria-label="Chữ nhỏ hơn" (click)="changeSize(-4)">A-</button>
        <button type="button" aria-label="Chữ to hơn" (click)="changeSize(4)">A+</button>
        <button type="button" (click)="finish()">Đọc xong</button>
        <button type="button" (click)="closed.emit()">Đóng</button>
      </div>
    </div>
  `,
})
export class Teleprompter implements OnInit, OnDestroy {
  private readonly store = inject(Store);
  private readonly toast = inject(Toast);
  private readonly box = viewChild.required<ElementRef<HTMLElement>>('box');

  readonly scenes = input.required<Scene[]>();
  readonly closed = output();

  protected readonly lines = computed(() =>
    this.scenes()
      .map((x) => x.narration)
      .filter(Boolean),
  );
  private readonly syllables = computed(() => countSyllables(this.lines().join(' ')));
  protected readonly running = signal(false);
  protected readonly size = signal(savedSize());
  private readonly elapsed = signal(0);
  protected readonly clock = computed(() => {
    const s = Math.floor(this.elapsed());
    return `${Math.floor(s / 60)}:${String(s % 60).padStart(2, '0')}`;
  });

  private pace = this.store.settings().pace;
  private position = 0;
  private last = 0;
  private frame = 0;

  ngOnInit() {
    document.body.style.overflow = 'hidden';
  }

  ngOnDestroy() {
    cancelAnimationFrame(this.frame);
    document.body.style.overflow = '';
  }

  protected onKey(event: KeyboardEvent) {
    if (event.key === 'Escape') this.closed.emit();
    if (event.key === ' ' && !(event.target as HTMLElement).closest?.('button')) {
      event.preventDefault();
      this.toggle();
    }
  }

  protected toggle() {
    this.running.update((x) => !x);
    this.last = 0;
    this.position = this.box().nativeElement.scrollTop;
    if (this.running()) this.frame = requestAnimationFrame(this.tick);
  }

  protected changePace(step: number) {
    this.pace = Math.min(MAX_PACE, Math.max(MIN_PACE, this.pace + step));
  }

  protected changeSize(step: number) {
    this.size.update((x) => Math.min(64, Math.max(20, x + step)));
    try {
      localStorage.setItem(SIZE_KEY, String(this.size()));
    } catch {
      // Không nhớ được cỡ chữ thì lần sau dùng cỡ mặc định.
    }
  }

  protected finish() {
    const seconds = this.elapsed();
    const pace = Math.round((this.syllables() / seconds) * 10) / 10;
    this.closed.emit();
    if (seconds < 5 || pace < MIN_PACE || pace > MAX_PACE)
      return this.toast.show('Bấm Chạy, đọc hết bài rồi bấm Đọc xong để đo giờ');
    this.toast.show(`Bạn đọc hết ${Math.round(seconds)} giây`, 'Dùng tốc độ này', () =>
      this.store.editSettings({ pace }),
    );
  }

  private readonly tick = (now: number) => {
    if (!this.running()) return;
    // Chuyển sang app khác rồi quay lại thì không nhảy một đoạn dài.
    const seconds = this.last ? Math.min(0.2, (now - this.last) / 1000) : 0;
    this.last = now;
    this.elapsed.update((x) => x + seconds);
    this.position += (this.textHeight() / (this.syllables() / this.pace)) * seconds;
    this.box().nativeElement.scrollTop = this.position;
    this.frame = requestAnimationFrame(this.tick);
  };

  private textHeight() {
    const lines = this.box().nativeElement.querySelectorAll('p');
    const end = lines[lines.length - 1];
    return end.offsetTop + end.offsetHeight - lines[0].offsetTop;
  }
}

function savedSize(): number {
  try {
    return Number(localStorage.getItem(SIZE_KEY)) || 30;
  } catch {
    return 30;
  }
}
