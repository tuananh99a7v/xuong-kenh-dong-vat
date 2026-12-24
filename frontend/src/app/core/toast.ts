import { Injectable, signal } from '@angular/core';

export interface ToastMessage {
  text: string;
  action?: string;
  run?: () => void;
}

@Injectable({ providedIn: 'root' })
export class Toast {
  readonly current = signal<ToastMessage | null>(null);
  private timer?: ReturnType<typeof setTimeout>;

  /** Có nút thì hiện 8 giây để kịp bấm, không có nút thì 3,5 giây. */
  show(text: string, action?: string, run?: () => void) {
    this.set({ text, action, run }, action ? 8000 : 3500);
  }

  /** Thông báo ở lại cho tới khi gọi hide hoặc có thông báo khác. */
  hold(text: string, action?: string, run?: () => void) {
    this.set({ text, action, run });
  }

  hide() {
    clearTimeout(this.timer);
    this.current.set(null);
  }

  press() {
    const run = this.current()?.run;
    this.hide();
    run?.();
  }

  private set(message: ToastMessage, ms?: number) {
    clearTimeout(this.timer);
    this.current.set(message);
    if (ms) this.timer = setTimeout(() => this.current.set(null), ms);
  }
}
