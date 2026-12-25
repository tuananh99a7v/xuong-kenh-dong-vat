import {
  afterRenderEffect,
  Component,
  computed,
  ElementRef,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { Assistant } from './core/assistant';
import { Auth } from './core/auth';
import { Jobs } from './core/jobs';
import { Store } from './core/store';
import { SystemHealth } from './core/system-health';
import { Toast } from './core/toast';
import { CopyDialog, PasteDialog } from './shared/dialogs';

const SAVE_TEXT = {
  loading: 'Đang mở…',
  offline: 'Chưa nối được máy chủ, bấm để thử lại',
  saving: 'Đang lưu…',
  failed: 'Chưa lưu được, bấm để thử lại',
  saved: 'Đã lưu',
};

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, CopyDialog, PasteDialog],
  templateUrl: './app.html',
})
export class App {
  protected readonly store = inject(Store);
  protected readonly toast = inject(Toast);
  protected readonly jobs = inject(Jobs);
  protected readonly auth = inject(Auth);
  protected readonly health = inject(SystemHealth);
  private readonly router = inject(Router);
  protected readonly saveText = computed(() => SAVE_TEXT[this.store.saveState()]);
  protected readonly bad = computed(() => ['offline', 'failed'].includes(this.store.saveState()));
  protected readonly loggedIn = computed(() => !!this.auth.state()?.user);

  protected async logout() {
    await this.auth.logout();
    await this.router.navigateByUrl('/dang-nhap');
  }

  protected readonly tabs = [
    { path: '/ke-hoach', name: 'Kế hoạch', icon: 'M4 6h16v14H4ZM4 10h16M8 3v4M16 3v4' },
    {
      path: '/y-tuong',
      name: 'Ý tưởng',
      icon: 'M9 18h6M10 21h4M12 3a6 6 0 0 0-3.5 11c.6.5.5 1 .5 1.5h6c0-.5-.1-1 .5-1.5A6 6 0 0 0 12 3Z',
    },
    { path: '/kho-canh', name: 'Kho cảnh', icon: 'M3 7h12v10H3ZM15 11l6-3v8l-6-3' },
    { path: '/ket-qua', name: 'Kết quả', icon: 'M5 20v-7M12 20V5M19 20v-10' },
  ];

  private readonly toastBox = viewChild<ElementRef<HTMLElement>>('toastBox');

  /* ---------- đổi kênh (prompt 21) ---------- */

  protected readonly newChannelName = signal('');
  protected readonly creatingChannel = signal(false);
  private readonly switcher = viewChild<ElementRef<HTMLDetailsElement>>('channelSwitcher');

  protected async switchChannel(id: string) {
    await this.store.switchChannel(id);
    this.closeSwitcher();
  }

  protected async addChannel() {
    const name = this.newChannelName().trim();
    if (!name) return;
    this.creatingChannel.set(true);
    try {
      if (await this.store.createChannel(name)) {
        this.newChannelName.set('');
        this.closeSwitcher();
      }
    } finally {
      this.creatingChannel.set(false);
    }
  }

  private closeSwitcher() {
    const el = this.switcher()?.nativeElement;
    if (el) el.open = false;
  }

  constructor() {
    // Mở lại mỗi lần đổi nội dung để thông báo luôn nằm trên hộp thoại đang mở.
    afterRenderEffect(() => {
      const box = this.toastBox()?.nativeElement;
      if (!this.toast.current() || !box?.showPopover) return;
      box.hidePopover();
      box.showPopover();
    });
    void this.auth.load();
    void this.store.load();
    inject(Assistant).load();
  }
}
