import { inject, Injectable, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { Api } from './api';
import { Assistant } from './assistant';
import { Claim } from './models';
import { Toast } from './toast';

/** Kiểm chứng từng câu khẳng định trong lời đọc với nguồn (prompt 18). */
@Injectable({ providedIn: 'root' })
export class Claims {
  private readonly api = inject(Api);
  private readonly assistant = inject(Assistant);
  private readonly toast = inject(Toast);

  readonly items = signal<Claim[]>([]);
  readonly verifying = signal(false);

  async load(videoId: string) {
    try {
      this.items.set(await firstValueFrom(this.api.claims(videoId)));
    } catch {
      this.toast.show('Không mở được danh sách kiểm chứng');
    }
  }

  forScene(sceneId: string) {
    return this.items().filter((x) => x.sceneId === sceneId);
  }

  async verify(videoId: string) {
    this.verifying.set(true);
    try {
      const result = await this.assistant.ask({ task: 'verify', videoId }, 'Đang kiểm chứng…');
      if (result?.claims) this.items.set(result.claims);
    } finally {
      this.verifying.set(false);
    }
  }

  async accept(id: string) {
    try {
      const updated = await firstValueFrom(this.api.acceptClaim(id));
      this.items.update((l) => l.map((x) => (x.id === id ? updated : x)));
    } catch {
      this.toast.show('Chưa chấp nhận được, bạn thử lại nhé');
    }
  }

  async savePage(videoId: string, url: string, text: string) {
    try {
      await firstValueFrom(this.api.saveSourcePage(url, text));
      await this.verify(videoId);
    } catch {
      this.toast.show('Chưa lưu được, bạn thử lại nhé');
    }
  }
}
