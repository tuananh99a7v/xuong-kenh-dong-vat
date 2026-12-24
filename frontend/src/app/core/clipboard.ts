import { inject, Injectable, signal } from '@angular/core';
import { Toast } from './toast';

@Injectable({ providedIn: 'root' })
export class Clipboard {
  private readonly toast = inject(Toast);
  /** Nội dung cần chép tay khi trình duyệt chặn chép tự động. */
  readonly manualText = signal<string | null>(null);

  async copy(text: string, what: string) {
    if (!text.trim()) return this.toast.show('Chưa có gì để chép');
    if ((await this.modern(text)) || this.legacy(text)) this.toast.show(`Đã chép ${what}`);
    else this.manualText.set(text);
  }

  private async modern(text: string): Promise<boolean> {
    try {
      await navigator.clipboard.writeText(text);
      return true;
    } catch {
      return false;
    }
  }

  /** navigator.clipboard không có khi mở bằng http://192.168..., nên dùng cách cũ. */
  private legacy(text: string): boolean {
    const box = document.createElement('textarea');
    box.value = text;
    box.style.cssText = 'position:fixed;top:0;opacity:0';
    (document.querySelector('dialog[open]') ?? document.body).append(box);
    box.select();
    try {
      return document.execCommand('copy');
    } catch {
      return false;
    } finally {
      box.remove();
    }
  }
}
