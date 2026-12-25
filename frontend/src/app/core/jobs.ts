import { computed, inject, Injectable, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { Api } from './api';
import { Job } from './models';

const RECONNECT_MS = 3000;

/** Nghe tiến độ việc nền qua một EventSource dùng chung cho cả app, tự nối lại khi mất kết nối. */
@Injectable({ providedIn: 'root' })
export class Jobs {
  private readonly api = inject(Api);
  private readonly byId = signal<ReadonlyMap<string, Job>>(new Map());
  private source?: EventSource;

  readonly list = computed(() =>
    [...this.byId().values()].sort((a, b) => b.createdAt.localeCompare(a.createdAt)),
  );
  readonly active = computed(() => this.list().filter((x) => x.status === 'queued' || x.status === 'running'));

  constructor() {
    this.connect();
    // Không đóng thì mỗi lần tải lại trang để nguyên một kết nối SSE cũ treo đó (nginx giữ 1 giờ);
    // trình duyệt chỉ cho tối đa 6 kết nối mỗi địa chỉ, dăm lần tải lại là hết chỗ, trang sau không tải được nữa.
    window.addEventListener('pagehide', () => this.source?.close());
  }

  forVideo(videoId: string) {
    return computed(() => this.list().filter((x) => x.videoId === videoId));
  }

  /** Nạp cả lịch sử gần đây, dùng cho trang /viec. */
  async loadRecent() {
    const jobs = await firstValueFrom(this.api.jobs());
    jobs.forEach((x) => this.put(x));
  }

  async cancel(id: string) {
    await firstValueFrom(this.api.cancelJob(id));
  }

  async retry(id: string) {
    this.put(await firstValueFrom(this.api.retryJob(id)));
  }

  private connect() {
    this.source?.close();
    const source = new EventSource('/api/jobs/events');
    this.source = source;
    source.addEventListener('job', (e) => this.put(JSON.parse((e as MessageEvent).data) as Job));
    source.onopen = () => void this.refreshActive();
    source.onerror = () => {
      source.close();
      setTimeout(() => this.connect(), RECONNECT_MS);
    };
  }

  private async refreshActive() {
    try {
      const jobs = await firstValueFrom(this.api.jobs(true));
      jobs.forEach((x) => this.put(x));
    } catch {
      // Lần nối lại tiếp theo sẽ thử lại.
    }
  }

  private put(job: Job) {
    this.byId.update((m) => new Map(m).set(job.id, job));
  }
}
