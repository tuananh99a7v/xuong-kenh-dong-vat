import { computed, inject, Injectable, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { Api } from './api';
import { SceneVoice } from './models';
import { Toast } from './toast';

interface PendingUpload {
  videoId: string;
  sceneId: string;
  blob: Blob;
  fileName: string;
  narration: string;
  origin: 'recording' | 'upload';
}

/** Giọng đọc từng cảnh của video đang mở. Mất mạng thì giữ tệp trong bộ nhớ, chặn đóng trang. */
@Injectable({ providedIn: 'root' })
export class VoiceTakes {
  private readonly api = inject(Api);
  private readonly toast = inject(Toast);

  private readonly byVideo = signal<Map<string, SceneVoice[]>>(new Map());
  private readonly pending = signal<PendingUpload[]>([]);
  readonly pendingCount = computed(() => this.pending().length);

  constructor() {
    window.addEventListener('beforeunload', (e) => {
      if (this.pending().length) e.preventDefault();
    });
  }

  forVideo(videoId: string) {
    return computed(() => this.byVideo().get(videoId) ?? []);
  }

  async load(videoId: string) {
    try {
      const scenes = await firstValueFrom(this.api.sceneVoice(videoId));
      this.byVideo.update((m) => new Map(m).set(videoId, scenes));
    } catch {
      // Giữ danh sách cũ, lần mở lại trang sau sẽ thử lại.
    }
  }

  /** true khi gửi lên thành công ngay. false thì tệp đã được giữ lại để gửi lại sau. */
  async upload(
    videoId: string,
    sceneId: string,
    blob: Blob,
    fileName: string,
    narration: string,
    origin: 'recording' | 'upload',
  ): Promise<boolean> {
    try {
      await firstValueFrom(this.api.uploadVoice(videoId, sceneId, blob, fileName, narration, origin));
      void this.pollScene(videoId, sceneId);
      return true;
    } catch {
      this.pending.update((l) => [...l, { videoId, sceneId, blob, fileName, narration, origin }]);
      this.toast.show(`Chưa gửi được ${this.pending().length} cảnh`, 'Gửi lại', () => void this.retryAll());
      return false;
    }
  }

  async retryAll() {
    const items = this.pending();
    this.pending.set([]);
    for (const item of items) await this.upload(item.videoId, item.sceneId, item.blob, item.fileName, item.narration, item.origin);
  }

  async select(videoId: string, takeId: string) {
    try {
      await firstValueFrom(this.api.selectVoice(takeId));
      await this.load(videoId);
    } catch {
      this.toast.show('Chưa chọn được, bạn thử lại nhé');
    }
  }

  async remove(videoId: string, takeId: string) {
    try {
      await firstValueFrom(this.api.deleteVoice(takeId));
      await this.load(videoId);
    } catch {
      this.toast.show('Chưa xóa được, bạn thử lại nhé');
    }
  }

  private async pollScene(videoId: string, sceneId: string, attempt = 0) {
    if (attempt > 40) return;
    await this.load(videoId);
    const take = this.byVideo()
      .get(videoId)
      ?.find((x) => x.sceneId === sceneId)
      ?.takes.find((x) => x.isSelected);
    if (take?.status === 'processing') {
      await new Promise((r) => setTimeout(r, 1000));
      await this.pollScene(videoId, sceneId, attempt + 1);
    }
  }
}
