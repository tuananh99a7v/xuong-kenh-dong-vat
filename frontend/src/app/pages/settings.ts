import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, effect, OnInit, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { Api } from '../core/api';
import { Auth } from '../core/auth';
import { FORMATS } from '../core/catalog';
import { formatBytes } from '../core/format';
import { Account, AiUsage, MediaKind, Platform, Series, TtsUsage, TtsVoiceInfo, User, UserRole } from '../core/models';
import { Store } from '../core/store';
import { SystemHealth } from '../core/system-health';
import { Toast } from '../core/toast';

const FORMAT_LIST = Object.entries(FORMATS).map(([id, name]) => ({ id, name }));

const KIND_NAMES: Record<MediaKind, string> = { video: 'Video', image: 'Ảnh', audio: 'Âm thanh', render: 'Bản dựng' };
const AI_TASK_NAMES: Record<string, string> = { script: 'Viết kịch bản', hooks: 'Gợi ý câu mở đầu', ideas: 'Tìm ý tưởng', names: 'Đặt tên kênh', verify: 'Kiểm chứng' };

/** Điều khoản đọc ngày 24/12/2026. */
const LIBRARIES = [
  {
    name: 'Pexels',
    url: 'https://www.pexels.com/license/',
    allowed: 'Ảnh và video miễn phí, sửa được, không bắt buộc ghi công.',
    limits: 'Không bán lại bản gốc, không đưa lên kho ảnh khác.',
  },
  {
    name: 'Pixabay',
    url: 'https://pixabay.com/service/license-summary/',
    allowed: 'Miễn phí, sửa được, không bắt buộc ghi công.',
    limits:
      'Không phát lại nguyên cảnh, không dùng gây hiểu lầm. Cảnh có nhãn AI nằm lẫn trong kết quả.',
  },
  {
    name: 'Mixkit',
    url: 'https://mixkit.co/license/modal/videoFree/',
    allowed: 'Ghi rõ cho dùng trên YouTube và mạng xã hội, không bắt buộc ghi công.',
    limits: 'Kiểm tra giấy phép ở trang của từng cảnh.',
  },
  {
    name: 'Coverr',
    url: 'https://coverr.co/license',
    allowed: 'Miễn phí cả khi kiếm tiền, không bắt buộc ghi công.',
    limits: 'Có cảnh gắn nhãn AI. Không đăng ký Content ID cho cảnh này.',
  },
  {
    name: 'Công viên Yosemite (NPS)',
    url: 'https://www.nps.gov/yose/learn/photosmultimedia/b-roll.htm',
    allowed: 'Cảnh trên trang này thuộc phạm vi công cộng, dùng cho mọi mục đích.',
    limits: 'Chỉ có thiên nhiên và thú Bắc Mỹ. Trang khác của NPS thì đọc lại điều khoản.',
  },
  {
    name: 'NOAA Ocean Exploration',
    url: 'https://oceanexplorer.noaa.gov/backmatter/faqs.html',
    allowed: 'Phần lớn thuộc phạm vi công cộng, hợp với biển sâu.',
    limits: 'Ghi công theo dòng đi kèm. Vài ảnh có bản quyền riêng.',
  },
  {
    name: 'Cục Cá và Động vật hoang dã Mỹ',
    url: 'https://www.fws.gov/library/collections/b-roll-videos',
    allowed: 'Mời tải về dùng, xin ghi công USFWS.',
    limits: 'Vài video có nhạc bản quyền, nên bỏ tiếng gốc.',
  },
  {
    name: 'Wikimedia Commons',
    url: 'https://creativecommons.org/licenses/by-sa/4.0/',
    allowed: 'Có nhiều loài hiếm mà kho khác không có.',
    limits:
      'Mỗi tệp một giấy phép. CC BY và CC BY-SA phải ghi tác giả, link, giấy phép và nói rõ bạn đã sửa. CC BY-SA còn buộc bản dựng dùng lại giấy phép đó.',
  },
];

@Component({
  selector: 'app-settings',
  imports: [DecimalPipe, DatePipe],
  templateUrl: './settings.html',
})
export class Settings implements OnInit {
  protected readonly store = inject(Store);
  protected readonly auth = inject(Auth);
  protected readonly health = inject(SystemHealth);
  private readonly api = inject(Api);
  private readonly toast = inject(Toast);
  protected readonly libraries = LIBRARIES;

  protected readonly voices = signal<TtsVoiceInfo[] | null>(null);
  protected readonly usage = signal<TtsUsage | null>(null);
  protected readonly previewText = signal('Xin chào, đây là thử giọng đọc.');
  protected readonly previewing = signal(false);
  private previewUrl: string | null = null;

  protected readonly isOwner = () => this.auth.state()?.user?.role === 'owner';
  protected readonly kindNames = KIND_NAMES;
  protected readonly aiTaskNames = AI_TASK_NAMES;
  protected readonly formatBytes = formatBytes;

  /* ---------- sổ chi phí AI (prompt 17) ---------- */
  protected readonly aiUsage = signal<AiUsage | null>(null);
  protected readonly savingBudget = signal(false);
  protected readonly budgetInput = signal('');

  /* ---------- đổi mật khẩu ---------- */
  protected readonly currentPassword = signal('');
  protected readonly newPassword = signal('');
  protected readonly changingPassword = signal(false);
  protected readonly passwordMessage = signal('');

  /* ---------- quản lý người dùng (chỉ chủ) ---------- */
  protected readonly users = signal<User[] | null>(null);
  protected readonly newUsername = signal('');
  protected readonly newDisplayName = signal('');
  protected readonly newUserPassword = signal('');
  protected readonly newUserRole = signal<UserRole>('editor');
  protected readonly addingUser = signal(false);

  /* ---------- tài khoản nền tảng (chỉ chủ) ---------- */
  protected readonly accounts = signal<Account[] | null>(null);
  protected readonly disconnecting = signal<string | null>(null);
  protected readonly isLocalhost = typeof window !== 'undefined' && window.location.hostname === 'localhost';

  constructor() {
    // Đổi kênh (prompt 21) thì tài khoản nền tảng tải lại theo kênh mới.
    effect(() => {
      const channelId = this.store.channel().id;
      if (channelId && this.isOwner()) void this.loadAccounts();
    });
  }

  ngOnInit() {
    void this.loadVoices();
    void this.loadUsage();
    void this.loadAiUsage();
    if (this.isOwner()) void this.loadUsers();
  }

  private async loadAiUsage() {
    try {
      const usage = await firstValueFrom(this.api.aiUsage());
      this.aiUsage.set(usage);
      this.budgetInput.set(String(usage.monthlyBudgetUsd));
    } catch {
      // Không hiện mục Claude thì thôi, không cần báo lỗi ồn ào.
    }
  }

  protected async saveAiBudget() {
    const value = Number(this.budgetInput());
    if (!Number.isFinite(value) || value < 0) {
      this.toast.show('Hạn mức phải là một số không âm');
      return;
    }
    this.savingBudget.set(true);
    try {
      await firstValueFrom(this.api.setAiBudget(value));
      await this.loadAiUsage();
      this.toast.show('Đã lưu hạn mức');
    } catch {
      this.toast.show('Chưa lưu được, bạn thử lại nhé');
    } finally {
      this.savingBudget.set(false);
    }
  }

  protected connectUrl(platform: Platform) {
    return this.api.connectUrl(platform, this.store.channel().id);
  }

  protected accountFor(platform: Platform): Account | undefined {
    return this.accounts()?.find((x) => x.platform === platform);
  }

  private async loadAccounts() {
    try {
      this.accounts.set(await firstValueFrom(this.api.accounts(this.store.channel().id)));
    } catch {
      this.toast.show('Chưa lấy được danh sách tài khoản đã nối');
    }
  }

  protected async disconnect(account: Account) {
    this.disconnecting.set(account.id);
    try {
      await firstValueFrom(this.api.disconnectAccount(account.id));
      this.accounts.update((list) => list?.filter((x) => x.id !== account.id) ?? null);
      this.toast.show('Đã ngắt nối');
    } catch {
      this.toast.show('Chưa ngắt được, bạn thử lại nhé');
    } finally {
      this.disconnecting.set(null);
    }
  }

  protected async changePassword() {
    this.passwordMessage.set('');
    this.changingPassword.set(true);
    try {
      await firstValueFrom(this.api.changePassword(this.currentPassword(), this.newPassword()));
      this.currentPassword.set('');
      this.newPassword.set('');
      this.toast.show('Đã đổi mật khẩu');
    } catch {
      this.passwordMessage.set('Mật khẩu hiện tại không đúng, hoặc mật khẩu mới chưa đủ 10 ký tự');
    } finally {
      this.changingPassword.set(false);
    }
  }

  private async loadUsers() {
    try {
      this.users.set(await firstValueFrom(this.api.users()));
    } catch {
      this.toast.show('Chưa lấy được danh sách người dùng');
    }
  }

  protected async addUser() {
    this.addingUser.set(true);
    try {
      await firstValueFrom(this.api.addUser(this.newUsername().trim(), this.newDisplayName().trim(), this.newUserPassword(), this.newUserRole()));
      this.newUsername.set('');
      this.newDisplayName.set('');
      this.newUserPassword.set('');
      await this.loadUsers();
      this.toast.show('Đã thêm người dùng');
    } catch {
      this.toast.show('Chưa thêm được, tên đăng nhập có thể đã có người dùng');
    } finally {
      this.addingUser.set(false);
    }
  }

  protected async toggleDisabled(user: User) {
    try {
      const updated = await firstValueFrom(this.api.updateUser(user.id, { isDisabled: !user.isDisabled }));
      this.users.update((list) => list?.map((x) => (x.id === user.id ? updated : x)) ?? null);
    } catch {
      this.toast.show('Chưa lưu được, bạn thử lại nhé');
    }
  }

  private async loadVoices() {
    try {
      this.voices.set(await firstValueFrom(this.api.ttsVoices()));
    } catch {
      this.toast.show('Chưa lấy được danh sách giọng, bạn thử lại nhé');
    }
  }

  private async loadUsage() {
    try {
      this.usage.set(await firstValueFrom(this.api.ttsUsage()));
    } catch {
      // Không hiện số ký tự thì thôi, không cần báo lỗi ồn ào.
    }
  }

  protected setVoice(voice: string) {
    this.store.editChannel({ ttsVoice: voice });
  }

  protected setRate(rate: number) {
    this.store.editChannel({ ttsRate: rate });
  }

  protected async preview() {
    const voice = this.store.channel().ttsVoice;
    if (!voice) {
      this.toast.show('Chọn giọng trước đã nhé');
      return;
    }
    this.previewing.set(true);
    try {
      const blob = await firstValueFrom(this.api.ttsPreview(this.previewText(), voice, this.store.channel().ttsRate));
      if (this.previewUrl) URL.revokeObjectURL(this.previewUrl);
      this.previewUrl = URL.createObjectURL(blob);
      await new Audio(this.previewUrl).play();
      void this.loadUsage();
    } catch {
      this.toast.show('Chưa nghe thử được, kiểm tra khóa Azure trong .env nhé');
    } finally {
      this.previewing.set(false);
    }
  }

  /* ---------- kênh và loạt video (prompt 21) ---------- */

  protected readonly formats = FORMAT_LIST;
  protected readonly archivingChannel = signal(false);

  protected async archiveCurrentChannel() {
    this.archivingChannel.set(true);
    try {
      const ok = await this.store.archiveChannel(this.store.channel().id);
      this.toast.show(ok ? 'Đã lưu trữ kênh' : 'Chưa lưu trữ được, bạn thử lại nhé');
    } finally {
      this.archivingChannel.set(false);
    }
  }

  protected readonly editingSeriesId = signal<string | null>(null);
  protected readonly seriesName = signal('');
  protected readonly seriesDescription = signal('');
  protected readonly seriesFormat = signal('su-that');
  protected readonly seriesOpening = signal('');
  protected readonly seriesClosing = signal('');
  protected readonly savingSeries = signal(false);

  protected readonly addingSeries = signal(false);
  protected readonly newSeriesName = signal('');
  protected readonly newSeriesDescription = signal('');
  protected readonly newSeriesFormat = signal('su-that');
  protected readonly newSeriesOpening = signal('');
  protected readonly newSeriesClosing = signal('');

  protected startEditSeries(s: Series) {
    this.editingSeriesId.set(s.id);
    this.seriesName.set(s.name);
    this.seriesDescription.set(s.description);
    this.seriesFormat.set(s.format);
    this.seriesOpening.set(s.opening);
    this.seriesClosing.set(s.closing);
  }

  protected cancelEditSeries() {
    this.editingSeriesId.set(null);
  }

  protected async saveSeries(id: string) {
    this.savingSeries.set(true);
    try {
      const saved = await this.store.saveSeriesItem(id, {
        channelId: this.store.channel().id,
        name: this.seriesName().trim(),
        description: this.seriesDescription(),
        format: this.seriesFormat(),
        opening: this.seriesOpening(),
        closing: this.seriesClosing(),
      });
      if (saved) this.editingSeriesId.set(null);
    } finally {
      this.savingSeries.set(false);
    }
  }

  protected async archiveSeries(id: string) {
    await this.store.archiveSeriesItem(id);
  }

  protected async addSeries() {
    const name = this.newSeriesName().trim();
    if (!name) return;
    this.addingSeries.set(true);
    try {
      const saved = await this.store.addSeriesItem({
        channelId: this.store.channel().id,
        name,
        description: this.newSeriesDescription(),
        format: this.newSeriesFormat(),
        opening: this.newSeriesOpening(),
        closing: this.newSeriesClosing(),
      });
      if (saved) {
        this.newSeriesName.set('');
        this.newSeriesDescription.set('');
        this.newSeriesOpening.set('');
        this.newSeriesClosing.set('');
      }
    } finally {
      this.addingSeries.set(false);
    }
  }
}
