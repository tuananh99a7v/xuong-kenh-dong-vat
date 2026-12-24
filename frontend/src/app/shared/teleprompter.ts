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
import { VoiceTakes } from '../core/voice-takes';
import { VoiceRecorder } from './voice-recorder';

const SIZE_KEY = 'xuong-kenh-co-chu';
const MIN_PACE = 1.5;
const MAX_PACE = 7;
const COUNTDOWN_SECONDS = 3;

type RecordPhase = 'countdown' | 'recording' | 'review';

/** Máy nhắc chữ: đọc liên tục tự cuộn, hoặc thu giọng từng cảnh (mode="record"). */
@Component({
  selector: 'app-teleprompter',
  host: { '(document:keydown)': 'onKey($event)' },
  templateUrl: './teleprompter.html',
})
export class Teleprompter implements OnInit, OnDestroy {
  private readonly store = inject(Store);
  private readonly toast = inject(Toast);
  private readonly box = viewChild<ElementRef<HTMLElement>>('box');
  protected readonly recorder = inject(VoiceRecorder);
  private readonly voiceTakes = inject(VoiceTakes);

  readonly scenes = input.required<Scene[]>();
  readonly mode = input<'read' | 'record'>('read');
  readonly videoId = input<string>();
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

  private pace = this.store.channel().pace;
  private position = 0;
  private last = 0;
  private frame = 0;
  private wakeLock: { release: () => Promise<void> } | null = null;

  /* ---------- chế độ thu ---------- */

  protected readonly toRecord = computed(() => this.scenes().filter((x) => x.narration.trim().length > 0));
  protected readonly sceneIndex = signal(0);
  protected readonly currentScene = computed(() => this.toRecord()[this.sceneIndex()] as Scene | undefined);
  protected readonly phase = signal<RecordPhase>('countdown');
  protected readonly countdown = signal(COUNTDOWN_SECONDS);
  protected readonly sending = signal(false);
  private recordedBlob?: Blob;
  protected readonly recordedUrl = signal<string | null>(null);
  private countdownTimer?: ReturnType<typeof setTimeout>;

  ngOnInit() {
    document.body.style.overflow = 'hidden';
    if (this.mode() === 'record') this.startScene();
    void (navigator as { wakeLock?: { request: (t: 'screen') => Promise<{ release: () => Promise<void> }> } }).wakeLock
      ?.request('screen')
      .then((lock) => (this.wakeLock = lock))
      .catch(() => {});
  }

  ngOnDestroy() {
    cancelAnimationFrame(this.frame);
    clearTimeout(this.countdownTimer);
    document.body.style.overflow = '';
    this.recorder.cancel();
    if (this.recordedUrl()) URL.revokeObjectURL(this.recordedUrl()!);
    void this.wakeLock?.release();
  }

  protected onKey(event: KeyboardEvent) {
    if (event.key === 'Escape') this.closed.emit();
    if (this.mode() === 'read' && event.key === ' ' && !(event.target as HTMLElement).closest?.('button')) {
      event.preventDefault();
      this.toggle();
    }
  }

  private startScene() {
    clearTimeout(this.countdownTimer);
    this.phase.set('countdown');
    this.countdown.set(COUNTDOWN_SECONDS);
    const tick = () => {
      if (this.countdown() <= 1) {
        void this.beginRecording();
        return;
      }
      this.countdown.update((x) => x - 1);
      this.countdownTimer = setTimeout(tick, 1000);
    };
    this.countdownTimer = setTimeout(tick, 1000);
  }

  private async beginRecording() {
    try {
      await this.recorder.start();
      this.phase.set('recording');
    } catch {
      this.toast.show('Không mở được micro, bạn kiểm tra quyền truy cập nhé');
    }
  }

  protected async stopRecording() {
    this.recordedBlob = await this.recorder.stop();
    if (this.recordedUrl()) URL.revokeObjectURL(this.recordedUrl()!);
    this.recordedUrl.set(URL.createObjectURL(this.recordedBlob));
    this.phase.set('review');
  }

  protected retryScene() {
    if (this.recordedUrl()) URL.revokeObjectURL(this.recordedUrl()!);
    this.recordedUrl.set(null);
    this.recordedBlob = undefined;
    this.startScene();
  }

  protected async nextScene() {
    const scene = this.currentScene();
    const videoId = this.videoId();
    if (scene && videoId && this.recordedBlob) {
      this.sending.set(true);
      const extension = this.recordedBlob.type.includes('mp4') ? 'mp4' : 'webm';
      await this.voiceTakes.upload(videoId, scene.id, this.recordedBlob, `giong.${extension}`, scene.narration, 'recording');
      this.sending.set(false);
    }
    if (this.recordedUrl()) URL.revokeObjectURL(this.recordedUrl()!);
    this.recordedUrl.set(null);
    this.recordedBlob = undefined;

    if (this.sceneIndex() + 1 >= this.toRecord().length) {
      this.toast.show('Đã thu xong mọi cảnh');
      this.closed.emit();
      return;
    }
    this.sceneIndex.update((x) => x + 1);
    this.startScene();
  }

  protected async uploadInstead(input: HTMLInputElement) {
    const file = input.files?.[0];
    const scene = this.currentScene();
    const videoId = this.videoId();
    input.value = '';
    if (!file || !scene || !videoId) return;
    this.sending.set(true);
    await this.voiceTakes.upload(videoId, scene.id, file, file.name, scene.narration, 'upload');
    this.sending.set(false);
    if (this.sceneIndex() + 1 >= this.toRecord().length) {
      this.closed.emit();
      return;
    }
    this.sceneIndex.update((x) => x + 1);
    this.startScene();
  }

  /* ---------- chế độ đọc ---------- */

  protected toggle() {
    this.running.update((x) => !x);
    this.last = 0;
    this.position = this.box()?.nativeElement.scrollTop ?? 0;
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
      this.store.editChannel({ pace }),
    );
  }

  private readonly tick = (now: number) => {
    if (!this.running()) return;
    // Chuyển sang app khác rồi quay lại thì không nhảy một đoạn dài.
    const seconds = this.last ? Math.min(0.2, (now - this.last) / 1000) : 0;
    this.last = now;
    this.elapsed.update((x) => x + seconds);
    this.position += (this.textHeight() / (this.syllables() / this.pace)) * seconds;
    const el = this.box()?.nativeElement;
    if (el) el.scrollTop = this.position;
    this.frame = requestAnimationFrame(this.tick);
  };

  private textHeight() {
    const lines = this.box()?.nativeElement.querySelectorAll('p') ?? [];
    const end = lines[lines.length - 1];
    return end ? end.offsetTop + end.offsetHeight - lines[0].offsetTop : 0;
  }
}

function savedSize(): number {
  try {
    return Number(localStorage.getItem(SIZE_KEY)) || 30;
  } catch {
    return 30;
  }
}
