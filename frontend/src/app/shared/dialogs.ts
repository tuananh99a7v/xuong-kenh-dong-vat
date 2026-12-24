import {
  afterRenderEffect,
  Component,
  computed,
  ElementRef,
  inject,
  linkedSignal,
  viewChild,
} from '@angular/core';
import { Assistant } from '../core/assistant';
import { Clipboard } from '../core/clipboard';

/** Hộp dán câu trả lời từ ứng dụng Claude, dùng khi máy chủ chưa có khóa API. */
@Component({
  selector: 'app-paste-dialog',
  template: `
    <dialog #box class="box stackv" aria-labelledby="paste-title" (cancel)="close($event)">
      @if (assistant.paste(); as p) {
        <h2 id="paste-title">Nhờ Claude trong hai bước</h2>
        <p>
          <b>1.</b> Chép câu lệnh, dán vào ứng dụng
          <a href="https://claude.ai/new" target="_blank" rel="noopener">Claude</a> của bạn.
          @if (p.needsWeb) {
            Nhớ bật tìm kiếm web để Claude dẫn được nguồn.
          }
        </p>
        <button type="button" class="pri" (click)="clipboard.copy(p.prompt, 'câu lệnh')">
          Chép câu lệnh
        </button>
        <label>
          2. Dán câu trả lời của Claude vào đây
          <textarea
            id="answer"
            rows="6"
            [value]="answer()"
            (input)="answer.set($any($event.target).value)"
          ></textarea>
        </label>
        <div class="row">
          <button
            type="button"
            class="pri"
            [disabled]="!answer().trim()"
            (click)="p.finish(answer())"
          >
            Dùng câu trả lời
          </button>
          <button type="button" class="ghost" (click)="p.finish(null)">Đóng</button>
        </div>
      }
    </dialog>
  `,
})
export class PasteDialog {
  protected readonly assistant = inject(Assistant);
  protected readonly clipboard = inject(Clipboard);
  private readonly box = viewChild.required<ElementRef<HTMLDialogElement>>('box');
  /** Đổi câu lệnh thì xóa ô, dán sai mẫu thì giữ lại để sửa. */
  protected readonly answer = linkedSignal({
    source: computed(() => this.assistant.paste()?.prompt),
    computation: () => '',
  });

  constructor() {
    afterRenderEffect(() => toggle(this.box().nativeElement, !!this.assistant.paste()));
  }

  protected close(event: Event) {
    event.preventDefault();
    this.assistant.paste()?.finish(null);
  }
}

/** Hộp chép tay khi trình duyệt chặn chép tự động. */
@Component({
  selector: 'app-copy-dialog',
  template: `
    <dialog #box class="box stackv" aria-labelledby="copy-title" (cancel)="close($event)">
      @if (clipboard.manualText(); as text) {
        <h2 id="copy-title">Chép bằng tay</h2>
        <p>Trình duyệt không cho chép tự động. Nhấn giữ trong khung rồi chọn Chép.</p>
        <textarea readonly rows="9" [value]="text" aria-label="Nội dung cần chép"></textarea>
        <button type="button" class="pri" (click)="close()">Đóng</button>
      }
    </dialog>
  `,
})
export class CopyDialog {
  protected readonly clipboard = inject(Clipboard);
  private readonly box = viewChild.required<ElementRef<HTMLDialogElement>>('box');

  constructor() {
    afterRenderEffect(() => {
      const open = this.clipboard.manualText() !== null;
      toggle(this.box().nativeElement, open);
      if (open) this.box().nativeElement.querySelector('textarea')?.select();
    });
  }

  protected close(event?: Event) {
    event?.preventDefault();
    this.clipboard.manualText.set(null);
  }
}

function toggle(dialog: HTMLDialogElement, open: boolean) {
  if (open && !dialog.open) dialog.showModal();
  if (!open && dialog.open) dialog.close();
}
