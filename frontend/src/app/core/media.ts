import { HttpErrorResponse, HttpEventType } from '@angular/common/http';
import { inject, Injectable, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { Api } from './api';
import { newId } from './id';
import { Media, MediaKind, MediaPatch } from './models';
import { Toast } from './toast';

export interface UploadingFile {
  id: string;
  name: string;
  progress: number;
}

/** Danh sách tệp trong kho, tải lên có tiến độ, tự xem trạng thái xử lý xong chưa. */
@Injectable({ providedIn: 'root' })
export class MediaLibrary {
  private readonly api = inject(Api);
  private readonly toast = inject(Toast);

  readonly items = signal<Media[]>([]);
  readonly uploading = signal<UploadingFile[]>([]);
  readonly loaded = signal(false);

  async load() {
    try {
      this.items.set(await firstValueFrom(this.api.media()));
      this.loaded.set(true);
    } catch {
      this.toast.show('Không mở được kho cảnh, bạn thử lại nhé');
    }
  }

  upload(file: File, kind: MediaKind) {
    const tempId = newId();
    this.uploading.update((l) => [...l, { id: tempId, name: file.name, progress: 0 }]);
    this.api.uploadMedia(file, kind).subscribe({
      next: (event) => {
        if (event.type === HttpEventType.UploadProgress && event.total) {
          const progress = Math.round((event.loaded / event.total) * 100);
          this.uploading.update((l) => l.map((x) => (x.id === tempId ? { ...x, progress } : x)));
        } else if (event.type === HttpEventType.Response && event.body) {
          const media = event.body;
          this.items.update((l) => [media, ...l]);
          void this.pollProcessing(media.id);
        }
      },
      error: (e: HttpErrorResponse) => {
        const title = (e.error as { title?: string } | null)?.title;
        this.toast.show(title ?? `Không tải lên được "${file.name}"`);
      },
      complete: () => {
        this.uploading.update((l) => l.filter((x) => x.id !== tempId));
      },
    });
  }

  async patch(id: string, patch: MediaPatch) {
    try {
      const updated = await firstValueFrom(this.api.patchMedia(id, patch));
      this.items.update((l) => l.map((x) => (x.id === id ? updated : x)));
    } catch {
      this.toast.show('Chưa lưu được, bạn thử lại nhé');
    }
  }

  async remove(id: string) {
    try {
      await firstValueFrom(this.api.deleteMedia(id));
      this.items.update((l) => l.filter((x) => x.id !== id));
      this.toast.show('Đã xóa tệp', 'Hoàn tác', () => this.restore(id));
      return true;
    } catch (e) {
      this.toast.show(
        e instanceof HttpErrorResponse && e.status === 409
          ? 'Tệp đang được một video dùng, không xóa được'
          : 'Chưa xóa được, bạn thử lại nhé',
      );
      return false;
    }
  }

  private async restore(id: string) {
    try {
      const media = await firstValueFrom(this.api.restoreMedia(id));
      this.items.update((l) => [media, ...l]);
    } catch {
      this.toast.show('Chưa hoàn tác được, bạn thử lại nhé');
    }
  }

  private async pollProcessing(id: string, attempt = 0) {
    if (attempt > 60) return;
    await new Promise((r) => setTimeout(r, 1000));
    const media = this.items().find((x) => x.id === id);
    if (!media) return;
    try {
      const fresh = await firstValueFrom(this.api.mediaOne(id));
      this.items.update((l) => l.map((x) => (x.id === id ? fresh : x)));
      if (fresh.status === 'processing') await this.pollProcessing(id, attempt + 1);
    } catch {
      // Tải lại trang sau sẽ thấy trạng thái mới nhất.
    }
  }
}
