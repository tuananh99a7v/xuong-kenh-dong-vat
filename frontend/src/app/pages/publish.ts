import { DatePipe } from '@angular/common';
import { HttpEventType } from '@angular/common/http';
import { Component, computed, effect, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { Api } from '../core/api';
import { CHECKS } from '../core/catalog';
import { Clipboard } from '../core/clipboard';
import { Render } from '../core/models';
import { captionOf } from '../core/script-text';
import { Store } from '../core/store';
import { Toast } from '../core/toast';

type ShareStep = 'idle' | 'downloading' | 'ready' | 'sharing';

@Component({
  selector: 'app-publish',
  imports: [RouterLink, DatePipe],
  templateUrl: './publish.html',
})
export class PublishPage {
  protected readonly store = inject(Store);
  protected readonly clipboard = inject(Clipboard);
  private readonly api = inject(Api);
  private readonly toast = inject(Toast);

  readonly id = input.required<string>();
  protected readonly video = computed(() => this.store.video(this.id()));
  protected readonly captionOf = captionOf;
  protected readonly checks = CHECKS;

  protected readonly renders = signal<Render[]>([]);
  protected readonly finalRender = computed(() =>
    this.renders().find((x) => x.profile === 'final' && x.assetId !== null) ?? null,
  );

  constructor() {
    effect(() => void this.loadRenders(this.id()));
  }

  private async loadRenders(videoId: string) {
    try {
      this.renders.set(await firstValueFrom(this.api.renders(videoId)));
    } catch {
      this.toast.show('Chưa lấy được danh sách bản xuất');
    }
  }

  protected toggleCheck(check: string, on: boolean) {
    const video = this.video();
    if (!video) return;
    const others = video.doneChecks.filter((x) => x !== check);
    this.store.edit(video.id, { doneChecks: on ? [...others, check] : others });
  }

  /* ---------- gửi sang TikTok: bấm lần 1 tải tệp, lần 2 mới mở bảng chia sẻ ---------- */

  protected readonly shareStep = signal<ShareStep>('idle');
  protected readonly downloadPercent = signal(0);
  private file: File | null = null;

  protected get canShareFiles(): boolean {
    return typeof navigator.canShare === 'function' && typeof navigator.share === 'function';
  }

  protected async downloadForShare() {
    const render = this.finalRender();
    if (!render?.assetId) return;
    this.shareStep.set('downloading');
    this.downloadPercent.set(0);
    try {
      const events = this.api.downloadRenderFile(render.assetId);
      let blob: Blob | null = null;
      await new Promise<void>((resolve, reject) => {
        events.subscribe({
          next: (event) => {
            if (event.type === HttpEventType.DownloadProgress && event.total) {
              this.downloadPercent.set(Math.round((event.loaded / event.total) * 100));
            } else if (event.type === HttpEventType.Response) {
              blob = event.body;
            }
          },
          error: reject,
          complete: resolve,
        });
      });
      if (!blob) throw new Error('Không có dữ liệu');
      this.file = new File([blob], `${this.id()}.mp4`, { type: 'video/mp4' });
      this.shareStep.set('ready');
    } catch {
      this.toast.show('Chưa tải được video, bạn thử lại nhé');
      this.shareStep.set('idle');
    }
  }

  /** Phải gọi ngay trong một lần bấm thật của người dùng, không qua await nào trước đó. */
  protected async shareToTikTok() {
    const file = this.file;
    const video = this.video();
    if (!file || !video) return;
    if (!this.canShareFiles || !navigator.canShare({ files: [file] })) {
      this.toast.show('Máy này không mở được bảng chia sẻ, bạn tải tệp về rồi tự mở trong TikTok nhé');
      return;
    }
    this.clipboard.copy(captionOf(video), 'mô tả');
    this.shareStep.set('sharing');
    try {
      await navigator.share({ files: [file] });
    } catch (e) {
      if (!(e instanceof DOMException) || e.name !== 'AbortError') {
        this.toast.show('Chưa chia sẻ được, bạn thử lại nhé');
      }
    } finally {
      this.shareStep.set('ready');
    }
  }

  protected get downloadUrl(): string | null {
    return this.file ? URL.createObjectURL(this.file) : null;
  }

  /* ---------- đã đăng xong chưa ---------- */

  protected readonly tikTokLink = signal('');

  protected saveTikTokLink() {
    const url = this.tikTokLink().trim();
    const video = this.video();
    if (!url || !video) return;
    const others = video.posts.filter((x) => x.platform !== 'tikTok');
    const post = video.posts.find((x) => x.platform === 'tikTok');
    this.store.edit(video.id, {
      posts: [...others, { platform: 'tikTok', url, views: post?.views ?? null, retention: post?.retention ?? null, likes: post?.likes ?? null, newFollowers: post?.newFollowers ?? null }],
      stage: video.stage === 'posted' ? video.stage : 'posted',
    });
    this.tikTokLink.set('');
    this.toast.show('Đã ghi link, video chuyển sang Đã đăng');
  }

  protected readonly calendarUrl = computed(() => this.api.calendarUrl(this.id()));
}
