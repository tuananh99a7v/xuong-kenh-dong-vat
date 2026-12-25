import { effect, inject, Injectable, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { Api } from './api';
import { Auth } from './auth';
import { SystemStatus } from './models';

export const POLL_MS = 20_000;
const LOW_DISK_BYTES = 5 * 1024 * 1024 * 1024;
const BACKUP_STALE_HOURS = 48;

/** Chỉ chủ kênh gọi được /api/system/status; thăm dò định kỳ để thanh trên cảnh báo ổ gần đầy,
 * sao lưu cũ hoặc việc nền bị kẹt (worker không chạy). */
@Injectable({ providedIn: 'root' })
export class SystemHealth {
  private readonly api = inject(Api);
  private readonly auth = inject(Auth);

  readonly status = signal<SystemStatus | null>(null);

  constructor() {
    // Auth.load() chỉ xong sau một lượt gọi mạng; phản ứng ngay khi biết vai trò thay vì chờ hết
    // một chu kỳ POLL_MS mới kiểm tra lại (có thể chậm tới 20 giây lúc mới mở app).
    effect(() => void this.tick());
    setInterval(() => void this.tick(), POLL_MS);
  }

  private async tick() {
    if (this.auth.state()?.user?.role !== 'owner') {
      this.status.set(null);
      return;
    }
    try {
      this.status.set(await firstValueFrom(this.api.systemStatus()));
    } catch {
      // Lần thăm dò sau thử lại, không báo ồn ào.
    }
  }

  readonly warning = () => {
    const s = this.status();
    if (!s) return null;
    if (s.freeBytes >= 0 && s.freeBytes < LOW_DISK_BYTES) return 'Ổ đĩa gần đầy, dọn bớt kho cảnh hoặc bản dựng cũ.';
    if (s.stuckJobs > 0) return 'Có việc chờ quá 2 phút chưa chạy, worker có thể đã tắt.';
    if (!s.lastBackup) return 'Chưa có bản sao lưu nào.';
    const hours = (Date.now() - new Date(s.lastBackup.at).getTime()) / 3_600_000;
    if (hours > BACKUP_STALE_HOURS) return 'Bản sao lưu gần nhất đã quá 48 giờ.';
    return null;
  };
}
