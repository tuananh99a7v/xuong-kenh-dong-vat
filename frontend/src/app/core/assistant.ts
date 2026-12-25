import { HttpErrorResponse } from '@angular/common/http';
import { inject, Injectable, signal } from '@angular/core';
import { Observable, Subscription } from 'rxjs';
import { Api } from './api';
import { AiPrompt, AiRequest, AiResult } from './models';
import { Store } from './store';
import { Toast } from './toast';

interface PasteRequest extends AiPrompt {
  finish: (answer: string | null) => void;
}

/**
 * Nhờ Claude. Máy chủ có khóa API thì gọi thẳng; chưa có thì đưa câu lệnh để bạn
 * dán vào ứng dụng Claude rồi dán câu trả lời ngược lại.
 */
@Injectable({ providedIn: 'root' })
export class Assistant {
  private readonly api = inject(Api);
  private readonly store = inject(Store);
  private readonly toast = inject(Toast);

  readonly hasKey = signal(false);
  readonly paste = signal<PasteRequest | null>(null);
  private running: { stop: () => void } | null = null;

  load() {
    this.api.aiStatus().subscribe({ next: (x) => this.hasKey.set(x.enabled), error: () => {} });
  }

  async ask(input: Omit<AiRequest, 'channelId'>, label: string): Promise<AiResult | null> {
    if (this.running) {
      const { stop } = this.running;
      this.toast.show('Claude đang làm việc trước, chờ một chút', 'Dừng', stop);
      return null;
    }
    const request: AiRequest = { ...input, channelId: this.store.channel().id };
    await this.store.flushAll();
    if (this.hasKey()) {
      let budgetExceeded = false;
      const result = await this.send(this.api.aiRun(request), label, (e) => {
        if (e.status === 402) budgetExceeded = true;
      });
      if (!budgetExceeded) return result;
      this.toast.show('Đã gần hết hạn mức tháng này, bạn dán giúp nhé');
    }

    const prompt = await this.send(this.api.aiPrompt(request), 'Đang soạn câu lệnh…');
    if (!prompt) return null;
    // Dán chưa đúng mẫu thì mở lại hộp để dán lần nữa.
    for (;;) {
      const answer = await new Promise<string | null>((finish) =>
        this.paste.set({ ...prompt, finish }),
      );
      if (answer === null) {
        this.paste.set(null);
        return null;
      }
      const result = await this.run({ ...request, answer }, 'Đang đọc câu trả lời…');
      if (result) {
        this.paste.set(null);
        return result;
      }
    }
  }

  private run = (request: AiRequest, label: string) => this.send(this.api.aiRun(request), label);

  /** onBudgetExceeded dùng riêng cho đường gọi thẳng: hạn mức sắp hết thì không hiện lỗi chung, để
   * caller tự chuyển sang hộp chép dán với câu nói đúng lý do. */
  private send<T>(call: Observable<T>, label: string, onBudgetExceeded?: (e: HttpErrorResponse) => void): Promise<T | null> {
    return new Promise<T | null>((resolve) => {
      let subscription: Subscription | undefined = undefined;
      const done = (value: T | null) => {
        this.running = null;
        resolve(value);
      };
      const stop = () => {
        subscription?.unsubscribe();
        done(null);
        this.toast.show('Đã dừng');
      };
      this.running = { stop };
      this.toast.hold(label, 'Dừng', stop);
      subscription = call.subscribe({
        next: (value) => {
          this.toast.hide();
          done(value);
        },
        error: (e: HttpErrorResponse) => {
          done(null);
          if (e.status === 402 && onBudgetExceeded) {
            onBudgetExceeded(e);
            return;
          }
          const title = (e.error as { title?: string } | null)?.title;
          this.toast.show(title ?? 'Không nối được tới máy chủ, bạn thử lại nhé');
        },
      });
    });
  }
}
