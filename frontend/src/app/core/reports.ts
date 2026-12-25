import { inject, Injectable, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { Api } from './api';
import { Assistant } from './assistant';
import { WeeklyReport } from './models';
import { Toast } from './toast';

/** Báo cáo tuần (prompt 20): đọc danh sách và xin Claude nhận xét. */
@Injectable({ providedIn: 'root' })
export class Reports {
  private readonly api = inject(Api);
  private readonly assistant = inject(Assistant);
  private readonly toast = inject(Toast);

  readonly weekly = signal<WeeklyReport[]>([]);
  readonly asking = signal<string | null>(null);

  async load(channelId: string) {
    try {
      this.weekly.set(await firstValueFrom(this.api.weeklyReports(channelId)));
    } catch {
      this.toast.show('Không mở được báo cáo tuần');
    }
  }

  /** Gọi Claude qua đường chung (budget, hộp chép dán) rồi lưu nhận xét vào đúng báo cáo đó. */
  async askForLessons(reportId: string) {
    this.asking.set(reportId);
    try {
      const result = await this.assistant.ask({ task: 'report', reportId }, 'Đang nhờ Claude nhận xét…');
      if (!result?.report?.length) return;
      const updated = await firstValueFrom(this.api.saveLessons(reportId, result.report));
      this.weekly.update((list) => list.map((x) => (x.id === reportId ? updated : x)));
    } catch {
      this.toast.show('Chưa lưu được nhận xét, bạn thử lại nhé');
    } finally {
      this.asking.set(null);
    }
  }
}
